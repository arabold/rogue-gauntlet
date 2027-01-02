using Godot;

/// <summary>
/// Coordinates player input with movement, action slots, dedicated weapon actions, and interactions.
/// </summary>
public partial class PlayerInputController : Node
{
	/// <summary>Another quick slot waits for the hero to be free, or none does any more (-1).</summary>
	[Signal] public delegate void QueuedQuickSlotChangedEventHandler(int slotIndex);

	[Export] public Player Player { get; set; }
	[Export] public InputComponent InputComponent { get; set; }
	[Export] public MovementComponent MovementComponent { get; set; }
	[Export] public ActionManager ActionManager { get; set; }
	[Export] public PlayerInteractionController InteractionController { get; set; }
	[Export] public PlayerPointerController PointerController { get; set; }
	/// <summary>Seconds a fresh primary, secondary, class move or dodge press waits for an action that can accept it.</summary>
	[Export(PropertyHint.Range, "0,0.5,0.01")] public float InputBufferWindow { get; set; } = 0.2f;
	/// <summary>
	/// Seconds the latest quick item press waits for the hero to be free. Longer than <see cref="InputBufferWindow"/>, so a
	/// potion pressed early in a slow swing or a stagger is still drunk.
	/// </summary>
	[Export(PropertyHint.Range, "0,2,0.05,suffix:s")] public float QuickItemQueueWindow { get; set; } = 1f;
	private float _dodgeSteeringWindow = 0.04f;
	/// <summary>Seconds after an input-driven dodge starts that fresh steering can correct its travel direction.</summary>
	[Export(PropertyHint.Range, "0,0.15,0.005,suffix:s")]
	public float DodgeSteeringWindow
	{
		get => _dodgeSteeringWindow;
		set => _dodgeSteeringWindow = float.IsFinite(value) ? Mathf.Clamp(value, 0f, 0.15f) : 0f;
	}
	private float _dodgeDirectionMemoryDuration = 0.08f;
	/// <summary>How long a released steering direction remains available to a new dodge.</summary>
	[Export(PropertyHint.Range, "0,0.2,0.005,suffix:s")]
	public float DodgeDirectionMemoryDuration
	{
		get => _dodgeDirectionMemoryDuration;
		set => _dodgeDirectionMemoryDuration = float.IsFinite(value) ? Mathf.Clamp(value, 0f, 0.2f) : 0f;
	}

	private InputIntentBuffer _intents;
	private readonly DodgeDirectionMemory _dodgeDirectionMemory = new();
	// Gameplay clock for the intent buffer; it stops while the tree is paused.
	private double _clock;
	private bool _isFocused = true;
	/// <summary>The quick slot waiting for the hero to be free, until <see cref="_queuedQuickSlotExpiry"/>, or -1; only the latest press waits.</summary>
	public int QueuedQuickSlot
	{
		get;
		private set
		{
			if (field == value) return;
			field = value;
			EmitSignalQueuedQuickSlotChanged(value);
		}
	} = -1;
	private double _queuedQuickSlotExpiry;
	private bool IsQuickItemQueued => QueuedQuickSlot >= 0;
	/// <summary>The cursor aim the running action was accepted with; zero for one aimed by facing.</summary>
	private Vector3 _acceptedAim;
	private bool IsPrimaryHeld => InputComponent.IsPrimaryActionPressed() || PointerController?.IsPrimaryHeld == true;
	/// <summary>Drops buffered presses, a queued quick item, dodge steering and pointer orders, so nothing pressed before a pause or a load acts after it.</summary>
	public void RequireFreshInput()
	{
		_intents?.Clear();
		QueuedQuickSlot = -1;
		ClearDodgeDirectionState();
		PointerController?.CancelOrder(clearHolds: true);
	}

	/// <summary>Buffer a fresh press as if it came from the input device; used by the combat harness and tests.</summary>
	public void PushIntent(PlayerIntent intent) => _intents.Push(intent, _clock);

	public override void _Notification(int what)
	{
		if (what == NotificationPaused)
		{
			RequireFreshInput();
			MovementComponent?.SetInputDirection(Vector3.Zero);
		}
		else if (what == NotificationWMWindowFocusOut)
		{
			_isFocused = false;
			RequireFreshInput();
			MovementComponent?.SetInputDirection(Vector3.Zero);
		}
		else if (what == NotificationWMWindowFocusIn)
		{
			_isFocused = true;
			RequireFreshInput();
		}
	}

	public override void _Ready()
	{
		ProcessPhysicsPriority = CombatPhysics.Intent;
		Player ??= GetOwner<Player>();
		InputComponent ??= Player.InputComponent;
		MovementComponent ??= Player.MovementComponent;
		ActionManager ??= Player.ActionManager;
		InteractionController ??= Player.InteractionController;
		_intents = new InputIntentBuffer(InputBufferWindow);
	}

	public override void _PhysicsProcess(double delta)
	{
		if (Player.IsDead)
		{
			MovementComponent.Stop();
			RequireFreshInput();
			return;
		}
		if (!_isFocused)
		{
			MovementComponent?.SetInputDirection(Vector3.Zero);
			return;
		}
		_clock += delta;
		if (_clock > _queuedQuickSlotExpiry) QueuedQuickSlot = -1;
		_dodgeDirectionMemory.Observe(InputComponent.InputDirection, _clock);
		BufferFreshPresses();
		// Active world interaction channel: check for input cancellation
		if (Player.InteractionComponent?.IsActive == true)
		{
			MovementComponent.SetInputDirection(Vector3.Zero);

			if (TryBufferedDodge()) return;

			if (PointerController?.IsAutoChanneling != true && !InputComponent.IsInteractPressed())
			{
				Player.InteractionComponent.Cancel(InteractionCancelReason.InputReleased);
				return;
			}

			if (InputComponent.IsMoving())
			{
				Player.InteractionComponent.Cancel(InteractionCancelReason.Movement);
				return;
			}

			if (IsAnyCombatIntentPressed())
			{
				Player.InteractionComponent.Cancel(InteractionCancelReason.CombatIntent);
				return;
			}

			return;
		}

		// Dodge: evaluated before other voluntary actions; can cancel attack startup or recovery
		if (TryBufferedDodge()) return;

		if (Player.DodgeComponent?.IsDodging == true)
		{
			Player.DodgeComponent.TryRedirect(InputComponent.InputDirection);
			// The dodge override owns travel; keep fresh intent ready for the moment it releases.
			MovementComponent.SetInputDirection(InputComponent.InputDirection);
			return;
		}

		if (Player.IsPerformingAction)
		{
			MovementComponent.SetInputDirection(Vector3.Zero);
			// During recovery, a press on L starts the class's own move and K a crossbow's heavy shot or the other hand's wand.
			// They go before J as they do at rest, or a held J would always fire first and let the press run out.
			bool cut = Player.AttackController?.Phase == ActorActionPhase.Recovery
				&& (TryBufferedClassAction() || TryBufferedSecondary());

			// A fresh primary press cancels a combo step's recovery into the next step. A crossbow keeps its aim between
			// shots: a press, or held J/LMB, cuts a shot's recovery into the next plain shot. A queued quick item goes first,
			// or mashing J through a combo would keep it waiting.
			if (!cut && !IsQuickItemQueued && (_intents.IsPending(PlayerIntent.Primary, _clock)
				|| (Player.AttackController?.CanRefire == true && IsPrimaryHeld)))
			{
				TryPerformAimedAction(
					PlayerIntent.Primary,
					ActionManager.TryChainPrimary,
					allowCursorFallback: PointerController?.IsPrimaryHeld == true,
					cancelOrder: false);
			}

			// Aim-assist: while attacking, turn toward the locked target so the player does not have to
			// face the enemy exactly. With no target, keep facing the movement/aim input as before.
			Vector3 assistFacing = Player.AttackController?.GetAimAssistFacing() ?? Vector3.Zero;
			if (assistFacing != Vector3.Zero)
			{
				MovementComponent.FaceDirection(assistFacing);
			}
			else if (_acceptedAim != Vector3.Zero && Player.AttackController?.CurrentAttack?.Travels == true)
			{
				// A charge aimed at the cursor goes there, whatever movement keys are held through its wind-up.
				MovementComponent.FaceDirection(_acceptedAim);
			}
			else if (InputComponent.IsMoving())
			{
				// No aim-assist target: face where the player is aiming. Leave the current facing
				// untouched when there is no input so we never zero out the stored look direction.
				MovementComponent.SetLookAtDirection(InputComponent.InputDirection);
			}
			return;
		}

		_acceptedAim = Vector3.Zero;
		// A queued quick item goes first, or a held J would start the next attack before it every time.
		// Then the class's own move and the secondary technique: one request per buffered press
		bool started = TryQueuedQuickItem() || TryBufferedClassAction() || TryBufferedSecondary();
		// Primary action: press, or hold to repeat complete attacks (and combo steps) at normal cadence
		if (!started && (_intents.IsPending(PlayerIntent.Primary, _clock) || IsPrimaryHeld))
		{
			TryPerformAimedAction(
				PlayerIntent.Primary,
				ActionManager.TryPerformPrimary,
				allowCursorFallback: PointerController?.IsPrimaryHeld == true,
				cancelOrder: false);
		}

		if (InputComponent.IsInteractPressed())
		{
			PointerController?.CancelOrder();
		}
		InteractionController.HandleInteractInput(InputComponent.IsInteractPressed());

		MovementComponent.SetInputDirection(InputComponent.InputDirection);
	}

	private void BufferFreshPresses()
	{
		if (InputComponent.IsDodgeJustPressed()) _intents.Push(PlayerIntent.Dodge, _clock);
		// Quick items 1..4: one request per new press; never repeat while held
		for (int i = 0; i < ActionManager.ActionSlotCount; i++)
		{
			if (InputComponent.IsQuickItemJustPressed(i)) TryUseQuickSlot(i);
		}
		if (InputComponent.IsClassActionJustPressed())
		{
			_intents.Push(PlayerIntent.ClassAction, _clock);
			PointerController?.CancelOrder();
			if (!InputComponent.IsClassActionFromCursorKey)
			{
				PointerController?.ClearPointerActive();
			}
		}
		if (InputComponent.IsPrimaryActionJustPressed())
		{
			_intents.Push(PlayerIntent.Primary, _clock);
			PointerController?.CancelOrder();
			PointerController?.ClearPointerActive();
		}
		if (InputComponent.IsSecondaryActionJustPressed())
		{
			_intents.Push(PlayerIntent.Secondary, _clock);
			PointerController?.CancelOrder();
			PointerController?.ClearPointerActive();
		}
	}

	private bool IsAnyCombatIntentPressed() => InputComponent.IsPrimaryActionPressed()
			|| InputComponent.IsSecondaryActionJustPressed()
			|| InputComponent.IsClassActionJustPressed()
			|| _intents.IsPending(PlayerIntent.Primary, _clock)
			|| _intents.IsPending(PlayerIntent.Secondary, _clock)
			|| _intents.IsPending(PlayerIntent.ClassAction, _clock);

	/// <summary>
	/// Queues quick slot <paramref name="slotIndex"/> if the player can accept input, cancelling active walk/channel orders.
	/// Its item is used as soon as the hero is free, and a later press of another slot replaces it. Pressing the slot whose
	/// item is being used does nothing, so a hurried double press never drinks two potions;
	/// an empty slot does not replace the queued one.
	/// </summary>
	public bool TryUseQuickSlot(int slotIndex)
	{
		if (Player == null || Player.IsDead || !_isFocused || GetTree()?.Paused == true || InputComponent?.DeviceEnabled == false)
		{
			return false;
		}
		if (Player.InteractionComponent?.IsActive == true)
		{
			Player.InteractionComponent.Cancel(InteractionCancelReason.CombatIntent);
		}
		// A click still held on an enemy in reach keeps its target, so the attacks go on after the item.
		if (PointerController?.IsPrimaryHeld != true) PointerController?.CancelOrder();
		if (Player.QuickItemController?.GetSlotCount(slotIndex) > 0
			&& Player.InventoryController?.IsUsing(Player.QuickItemController.EntryIn(slotIndex)) != true)
		{
			QueuedQuickSlot = slotIndex;
			_queuedQuickSlotExpiry = _clock + QuickItemQueueWindow;
		}
		return true;
	}

	/// <summary>Use the queued quick item. It keeps waiting while a status such as freezing holds the hero.</summary>
	private bool TryQueuedQuickItem()
	{
		if (!IsQuickItemQueued || Player.ActionGate?.IsStatusLocked == true) return false;
		int slotIndex = QueuedQuickSlot;
		QueuedQuickSlot = -1;
		return Player.QuickItemController.TryUseSlot(slotIndex).Success;
	}

	private bool TryPerformAimedAction(PlayerIntent intent, System.Func<bool> perform, bool allowCursorFallback, bool cancelOrder = true)
	{
		Vector3 aim = ResolvePointerAim(allowCursorFallback);
		Vector3 prevLook = MovementComponent.LookAtDirection;
		Basis prevBasis = Player.GlobalBasis;
		if (aim != Vector3.Zero) MovementComponent.SnapLookAtDirection(aim);
		if (!perform())
		{
			if (aim != Vector3.Zero) RestoreFacing(prevLook, prevBasis);
			return false;
		}
		_acceptedAim = aim;
		PointerController?.ConsumePendingAimDirection();
		if (cancelOrder) PointerController?.CancelOrder();
		_intents.TryConsume(intent, _clock);
		return true;
	}

	private void RestoreFacing(Vector3 prevLook, Basis prevBasis)
	{
		if (prevLook != Vector3.Zero)
		{
			MovementComponent.SnapLookAtDirection(prevLook);
		}
		else if (Player.IsInsideTree())
		{
			Player.GlobalBasis = prevBasis;
		}
	}

	private Vector3 ResolvePointerAim(bool allowCursorFallback)
	{
		if (PointerController == null) return Vector3.Zero;
		if (PointerController.TryPeekPendingAimDirection(out Vector3 pending)) return pending;
		if (allowCursorFallback && PointerController is { PointerActiveRecently: true, HasCursorAim: true })
		{
			return PointerController.CursorAimDirection;
		}
		return Vector3.Zero;
	}

	/// <summary>Start the class's move while a press on L is buffered.</summary>
	private bool TryBufferedClassAction() => _intents.IsPending(PlayerIntent.ClassAction, _clock)
		&& TryPerformAimedAction(PlayerIntent.ClassAction, ActionManager.TryPerformClassAction, allowCursorFallback: InputComponent.IsClassActionFromCursorKey);

	/// <summary>Start the weapon's secondary technique while a press on K is buffered.</summary>
	private bool TryBufferedSecondary() => _intents.IsPending(PlayerIntent.Secondary, _clock)
		&& TryPerformAimedAction(PlayerIntent.Secondary, ActionManager.TryPerformSecondary, allowCursorFallback: false);

	/// <summary>Dodge while a press is buffered; an accepted dodge drops every older press.</summary>
	private bool TryBufferedDodge()
	{
		if (!_intents.IsPending(PlayerIntent.Dodge, _clock)
			|| Player.DodgeComponent?.TryDodge(GetDodgeDirection(), DodgeSteeringWindow) != DefenseRequestResult.Success) return false;
		_intents.Clear();
		PointerController?.CancelOrder();
		return true;
	}

	/// <summary>Use current steering, recent steering, cursor aim (if pointer active), or facing for a neutral dash; never derive direction from velocity.</summary>
	public Vector3 GetDodgeDirection()
	{
		Vector3 fallbackFacing = PointerController is { PointerActiveRecently: true, HasCursorAim: true }
			? PointerController.CursorAimDirection
			: (MovementComponent != null && MovementComponent.LookAtDirection != Vector3.Zero
				? MovementComponent.LookAtDirection
				: (Player != null ? -Player.GlobalTransform.Basis.Z : Vector3.Forward));
		Vector3 input = _isFocused && InputComponent != null ? InputComponent.InputDirection : Vector3.Zero;
		return _dodgeDirectionMemory.Resolve(input, fallbackFacing, _clock, DodgeDirectionMemoryDuration);
	}

	private void ClearDodgeDirectionState()
	{
		_dodgeDirectionMemory.Clear();
		Player?.DodgeComponent?.LockDirection();
	}

	public override void _ExitTree() => ClearDodgeDirectionState();
}