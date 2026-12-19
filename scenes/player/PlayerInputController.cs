using Godot;

/// <summary>
/// Coordinates player input with movement, action slots, dedicated weapon actions, and interactions.
/// </summary>
public partial class PlayerInputController : Node
{
	[Export] public Player Player { get; set; }
	[Export] public InputComponent InputComponent { get; set; }
	[Export] public MovementComponent MovementComponent { get; set; }
	[Export] public ActionManager ActionManager { get; set; }
	[Export] public PlayerInteractionController InteractionController { get; set; }
	[Export] public PlayerPointerController PointerController { get; set; }
	/// <summary>Seconds a fresh primary, secondary, dodge or guard press waits for an action that can accept it.</summary>
	[Export(PropertyHint.Range, "0,0.5,0.01")] public float InputBufferWindow { get; set; } = 0.2f;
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
	private bool _requireDefenseRelease;
	private bool _guardIntent;
	private bool _isFocused = true;
	public void SetGuardIntent(bool held) => _guardIntent = held;
	private bool IsGuardHeld => _guardIntent || InputComponent.IsOffhandPressed() || PointerController?.IsOffhandHeld == true;
	private bool IsPrimaryHeld => InputComponent.IsPrimaryActionPressed() || PointerController?.IsPrimaryHeld == true;
	/// <summary>An off hand with a guard acts only from its guard (a shield's bash); any other performs its action itself.</summary>
	private bool OffhandActsAlone => Player.GuardComponent?.HasGuard != true;
	public void RequireFreshDefenseInput()
	{
		_requireDefenseRelease = true;
		_guardIntent = false;
		_intents?.Clear();
		ClearDodgeDirectionState();
		PointerController?.CancelOrder(clearHolds: true);
		Player?.GuardComponent?.EndGuard();
	}

	/// <summary>Buffer a fresh press as if it came from the input device; used by the combat harness and tests.</summary>
	public void PushIntent(PlayerIntent intent)
	{
		_intents.Push(intent, _clock);
		if (intent == PlayerIntent.Offhand) _offhandPressReady = OffhandReady;
	}

	/// <summary>
	/// Whether the buffered off-hand press came while the off hand's action was ready. A press during the recharge still
	/// raises a shield's guard once it can rise, but never bashes, even when the recharge runs out before the guard rises.
	/// </summary>
	private bool _offhandPressReady;

	private bool OffhandReady => ActionManager?.OffhandActionSlot is { IsOnCooldown: false, AssignedAction: var action }
		&& action is not ICombatAttackAction { RechargeRemaining: > 0 };

	public override void _Notification(int what)
	{
		if (what == NotificationPaused)
		{
			RequireFreshDefenseInput();
			MovementComponent?.SetInputDirection(Vector3.Zero);
		}
		else if (what == NotificationWMWindowFocusOut)
		{
			_isFocused = false;
			RequireFreshDefenseInput();
			MovementComponent?.SetInputDirection(Vector3.Zero);
		}
		else if (what == NotificationWMWindowFocusIn)
		{
			_isFocused = true;
			RequireFreshDefenseInput();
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
			_intents.Clear();
			ClearDodgeDirectionState();
			PointerController?.CancelOrder(clearHolds: true);
			return;
		}
		if (!_isFocused)
		{
			MovementComponent?.SetInputDirection(Vector3.Zero);
			return;
		}
		_clock += delta;
		_dodgeDirectionMemory.Observe(InputComponent.InputDirection, _clock);
		BufferFreshPresses();
		if (_requireDefenseRelease && !IsGuardHeld) _requireDefenseRelease = false;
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

			if (IsAnyCombatOrQuickIntentPressed())
			{
				Player.InteractionComponent.Cancel(InteractionCancelReason.CombatIntent);
				return;
			}

			return;
		}

		// 1. Dodge: evaluated before other voluntary actions; can cancel attack startup, recovery or held guard
		if (TryBufferedDodge()) return;

		// 2. Guard: raise while the press is fresh and still held (it may cancel attack recovery), hold, release. A shield
		// bashes from inside its guard as it rises, only on a fresh press made after the recharge, so neither holding through
		// the recharge nor a press during it ever bashes.
		if (!_requireDefenseRelease && IsGuardHeld && Player.GuardComponent?.HasGuard == true && Player.GuardComponent?.IsGuarding == false
			&& _intents.IsPending(PlayerIntent.Offhand, _clock))
		{
			bool allowCursorFallback = PointerController?.IsOffhandHeld == true
				|| (InputComponent.IsOffhandPressed() && InputComponent.IsOffhandFromCursorKey);
			Vector3 guardAim = ResolvePointerAim(allowCursorFallback);
			Vector3 prevLook = MovementComponent.LookAtDirection;
			Basis prevBasis = Player.GlobalBasis;
			if (guardAim != Vector3.Zero) MovementComponent.SnapLookAtDirection(guardAim);
			Vector3 guardFacing = guardAim != Vector3.Zero ? guardAim : MovementComponent.LookAtDirection;
			if (Player.GuardComponent.TryBeginGuard(guardFacing) == DefenseRequestResult.Success)
			{
				PointerController?.ConsumePendingAimDirection();
				PointerController?.CancelOrder();
				_intents.Clear();
				if (_offhandPressReady && ActionManager.GetAction(ActionManager.OffhandSlotIndex) != null)
					Player.GuardComponent.TryHost(ActionManager.TryPerformOffhand);
			}
			else if (guardAim != Vector3.Zero)
			{
				RestoreFacing(prevLook, prevBasis);
			}
		}

		// A bash keeps its guard up until it ends.
		if (Player.GuardComponent?.IsGuarding == true && !IsGuardHeld && Player.AttackController?.IsAttacking != true)
		{
			Player.GuardComponent.EndGuard();
		}

		if (Player.GuardComponent?.IsGuarding == true || Player.GuardComponent?.IsGuardRecovering == true)
		{
			MovementComponent.SetInputDirection(Player.GuardComponent.IsGuarding ? InputComponent.InputDirection : Vector3.Zero);
			return;
		}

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
			// A fresh primary press cancels a combo step's recovery into the next step. A crossbow keeps its aim between
			// shots: a press, or held J/LMB, cuts a shot's recovery into the next plain shot, and K/RMB into the heavy shot.
			if (_intents.IsPending(PlayerIntent.Primary, _clock)
				|| (Player.AttackController?.CanRefire == true && IsPrimaryHeld))
			{
				TryPerformAimedAction(
					PlayerIntent.Primary,
					ActionManager.TryChainPrimary,
					allowCursorFallback: PointerController?.IsPrimaryHeld == true,
					cancelOrder: false);
			}

			// Opposite wand handoff, or a crossbow's heavy shot, during recovery:
			if (Player.AttackController?.Phase == ActorActionPhase.Recovery)
			{
				if (_intents.IsPending(PlayerIntent.Secondary, _clock))
				{
					TryPerformAimedAction(PlayerIntent.Secondary, ActionManager.TryPerformSecondary, allowCursorFallback: false);
				}
				else if (OffhandActsAlone && _intents.IsPending(PlayerIntent.Offhand, _clock))
				{
					TryPerformAimedAction(PlayerIntent.Offhand, () => ActionManager.TryPerformOffhand(), allowCursorFallback: InputComponent.IsOffhandFromCursorKey);
				}
			}

			// Aim-assist: while attacking, turn toward the locked target so the player does not have to
			// face the enemy exactly. With no target, keep facing the movement/aim input as before.
			Vector3 assistFacing = Player.AttackController?.GetAimAssistFacing() ?? Vector3.Zero;
			if (assistFacing != Vector3.Zero)
			{
				MovementComponent.FaceDirection(assistFacing);
			}
			else if (InputComponent.IsMoving())
			{
				// No aim-assist target: face where the player is aiming. Leave the current facing
				// untouched when there is no input so we never zero out the stored look direction.
				MovementComponent.SetLookAtDirection(InputComponent.InputDirection);
			}
			return;
		}

		// Offhand action (wand cast, shove): one request per buffered press
		bool started = OffhandActsAlone && _intents.IsPending(PlayerIntent.Offhand, _clock)
			&& TryPerformAimedAction(PlayerIntent.Offhand, () => ActionManager.TryPerformOffhand(), allowCursorFallback: InputComponent.IsOffhandFromCursorKey);

		// Secondary technique: one request per buffered press
		if (!started && _intents.IsPending(PlayerIntent.Secondary, _clock))
		{
			started = TryPerformAimedAction(PlayerIntent.Secondary, ActionManager.TryPerformSecondary, allowCursorFallback: false);
		}
		// Primary action: press, or hold to repeat complete attacks (and combo steps) at normal cadence
		if (!started && (_intents.IsPending(PlayerIntent.Primary, _clock) || IsPrimaryHeld))
		{
			started = TryPerformAimedAction(
				PlayerIntent.Primary,
				ActionManager.TryPerformPrimary,
				allowCursorFallback: PointerController?.IsPrimaryHeld == true,
				cancelOrder: false);
		}
		if (!started)
		{
			// Quick items 1..4: one request per new press; never repeat while held
			for (int i = 0; i < ActionManager.ActionSlotCount; i++)
			{
				if (InputComponent.IsQuickItemJustPressed(i))
				{
					TryUseQuickSlot(i);
					break;
				}
			}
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
		if (InputComponent.IsOffhandJustPressed())
		{
			PushIntent(PlayerIntent.Offhand);
			PointerController?.CancelOrder();
			if (!InputComponent.IsOffhandFromCursorKey)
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

	private bool IsAnyCombatOrQuickIntentPressed()
	{
		if (InputComponent.IsPrimaryActionPressed()
			|| InputComponent.IsSecondaryActionJustPressed()
			|| InputComponent.IsOffhandJustPressed()
			|| _intents.IsPending(PlayerIntent.Primary, _clock)
			|| _intents.IsPending(PlayerIntent.Secondary, _clock)
			|| _intents.IsPending(PlayerIntent.Offhand, _clock))
		{
			return true;
		}

		for (int i = 0; i < ActionManager.ActionSlotCount; i++)
		{
			if (InputComponent.IsQuickItemJustPressed(i)) return true;
		}
		return false;
	}

	/// <summary>Uses quick slot <paramref name="slotIndex"/> if the player can accept input, cancelling active walk/channel orders.</summary>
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
		PointerController?.CancelOrder();
		if (Player.QuickItemController != null)
		{
			Player.QuickItemController.TryUseSlot(slotIndex);
		}
		else
		{
			ActionManager?.TryPerformAction(slotIndex);
		}
		return true;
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