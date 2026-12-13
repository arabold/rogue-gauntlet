using System;
using System.Collections.Generic;
using Godot;

/// <summary>
/// Coordinates click-to-move, click-to-attack, click-to-interact, and cursor aiming for the player.
/// Runs immediately after <see cref="InputComponent"/> and before <see cref="ConfusionComponent"/> and
/// <see cref="PlayerInputController"/> so pointer steering respects status confusion and WASD overrides cleanly.
/// </summary>
[GlobalClass]
public partial class PlayerPointerController : Node
{
	private enum PointerOrderKind { None, MoveTo, AttackEnemy, Interact, UseStairs }

	[Signal] public delegate void MoveDestinationIssuedEventHandler(Vector3 worldPosition);
	[Signal] public delegate void HoverTargetChangedEventHandler(Node3D enemy, Node3D interactive, Node3D stairs);

	[Export] public Player Player { get; set; }
	[Export] public InputComponent InputComponent { get; set; }
	[Export] public MovementComponent MovementComponent { get; set; }
	[Export] public PlayerInputController InputController { get; set; }

	[Export(PropertyHint.Range, "0.1,1.5,0.05")] public float ArrivalRadius { get; set; } = 0.25f;
	[Export(PropertyHint.Range, "0.1,2.0,0.05")] public float EnemyPickMargin { get; set; } = 0.45f;
	[Export(PropertyHint.Range, "0.1,2.0,0.05")] public float InteractivePickMargin { get; set; } = 0.65f;
	[Export(PropertyHint.Range, "0.1,2.0,0.05")] public float StuckTimeout { get; set; } = 0.4f;
	[Export(PropertyHint.Range, "0.05,0.5,0.01")] public float RepathInterval { get; set; } = 0.12f;

	public bool HasCursorAim { get; private set; }
	public Vector3 CursorAimDirection { get; private set; }
	public Vector3 CursorGroundPoint { get; private set; }
	public bool PointerActiveRecently { get; private set; }
	public bool IsPrimaryHeld => _lmbStandStillHeld || (_lmbAttackHeld && _isInAttackRange);
	public bool IsOffhandHeld => _mouseOffhandHeld;
	public bool IsAutoChanneling { get; private set; }
	public Node3D HoveredEnemy { get; private set; }
	public IInteractionTarget HoveredInteractive { get; private set; }
	public LevelTransitionTrigger HoveredStairs { get; private set; }
	public bool HasActiveOrder => _orderKind != PointerOrderKind.None;

	private INavigableWorld _navWorld;
	private Level _level;
	private FloorNavigation _navigation;
	private PointerTargetPicker _picker;

	private readonly List<Vector2> _waypoints = [];

	private PointerOrderKind _orderKind = PointerOrderKind.None;
	private Node3D _targetEnemy;
	private IInteractionTarget _targetInteractive;
	private LevelTransitionTrigger _targetStairs;
	private Node3D _targetStairRoot;
	private Vector3 _targetStairLanding;
	private bool _stairsEnteringTrigger;
	private int _waypointIndex;
	private Cooldown _repathCooldown;
	private int _interactGateVersion;
	private Vector3 _interactLastTargetPos;
	private float _stuckElapsed;
	private float _lastProgressDist = float.MaxValue;
	private bool _attackIntentPushed;
	private bool _isInAttackRange;
	private bool _attackSecondary;

	private bool _isFocused = true;
	private bool _lmbButtonDown;
	private bool _lmbMoveHeld;
	private bool _lmbAttackHeld;
	private bool _lmbStandStillHeld;
	private bool _mouseOffhandHeld;

	private bool _pendingLeftClick;
	private bool _pendingLeftShift;
	private bool _pendingRightClick;
	private bool _pendingRightShift;
	private bool _pendingOffhandPress;
	private bool _hasTestCursorOverride;
	private Vector3 _pendingAimDirection;

	public override void _EnterTree()
	{
		_navWorld = this.GetAncestorOrNull<INavigableWorld>();
		_level = this.GetAncestorOrNull<Level>();
		RefreshNavigation();
	}

	public override void _Ready()
	{
		ProcessPhysicsPriority = CombatPhysics.PointerInput;
		Player ??= GetOwner<Player>();
		InputComponent ??= Player?.InputComponent;
		MovementComponent ??= Player?.MovementComponent;
		InputController ??= Player?.InputController;
		_picker = new PointerTargetPicker(this, Player, _level, InteractivePickMargin);

		if (_navWorld != null)
		{
			this.SubscribeUntilExit(
				_navWorld,
				world => world.NavigationRebuilt += RefreshNavigation,
				world => world.NavigationRebuilt -= RefreshNavigation);
		}

		if (Player?.InteractionComponent != null)
		{
			this.SubscribeUntilExit(
				Player.InteractionComponent,
				interaction =>
				{
					interaction.InteractionCompleted += OnInteractionEnded;
					interaction.InteractionCancelled += OnInteractionCancelled;
				},
				interaction =>
				{
					interaction.InteractionCompleted -= OnInteractionEnded;
					interaction.InteractionCancelled -= OnInteractionCancelled;
				});
		}
	}

	private void OnInteractionEnded(string _, int __) => IsAutoChanneling = false;
	private void OnInteractionCancelled(int _) => IsAutoChanneling = false;

	private void RefreshNavigation() => _navigation = _navWorld?.NavigationFor(NavigationLayer.Ground);

	public override void _Notification(int what)
	{
		if (what == NotificationPaused || what == NotificationWMWindowFocusOut)
		{
			if (what == NotificationWMWindowFocusOut) _isFocused = false;
			CancelOrder(clearHolds: true);
			ClearHover();
		}
		else if (what == NotificationWMWindowFocusIn)
		{
			_isFocused = true;
		}
	}

	public void ClearPointerActive() => PointerActiveRecently = false;

	public bool TryPeekPendingAimDirection(out Vector3 direction)
	{
		direction = _pendingAimDirection;
		return direction != Vector3.Zero;
	}

	public void ConsumePendingAimDirection() => _pendingAimDirection = Vector3.Zero;

	public void CancelOrder(bool clearHolds = false)
	{
		_orderKind = PointerOrderKind.None;
		_targetEnemy = null;
		_targetInteractive = null;
		_targetStairs = null;
		_targetStairRoot = null;
		_targetStairLanding = Vector3.Zero;
		_stairsEnteringTrigger = false;
		_waypoints.Clear();
		_waypointIndex = 0;
		_repathCooldown.Start(0f);
		_interactGateVersion = 0;
		_interactLastTargetPos = Vector3.Zero;
		_stuckElapsed = 0f;
		_lastProgressDist = float.MaxValue;
		_attackIntentPushed = false;
		_isInAttackRange = false;
		_attackSecondary = false;
		IsAutoChanneling = false;
		InputComponent?.ClearPointerDirection();
		if (clearHolds)
		{
			_lmbButtonDown = false;
			_lmbMoveHeld = false;
			_lmbAttackHeld = false;
			_lmbStandStillHeld = false;
			_mouseOffhandHeld = false;
			_pendingLeftClick = false;
			_pendingLeftShift = false;
			_pendingRightClick = false;
			_pendingRightShift = false;
			_pendingOffhandPress = false;
		}
	}

	public void SetCursorAimForTest(Vector3 worldPoint)
	{
		_hasTestCursorOverride = true;
		CursorGroundPoint = worldPoint;
		if (Player != null && (worldPoint - Player.GlobalPosition).TryNormalizeHorizontal(out Vector3 dir))
		{
			CursorAimDirection = dir;
			HasCursorAim = true;
		}
		PointerActiveRecently = true;
	}

	/// <summary>Overrides hovered target state directly for headless tests.</summary>
	public void SetHoverForTest(Node3D enemy = null, IInteractionTarget interactive = null, LevelTransitionTrigger stairs = null)
	{
		_hasTestCursorOverride = true;
		SetHover(enemy, interactive, stairs);
	}

	public void IssueGroundMove(Vector3 worldPoint, bool hold = false)
	{
		if (Player == null || Player.IsDead) return;
		BeginOrder(PointerOrderKind.MoveTo);
		_pendingAimDirection = Vector3.Zero;
		if (!BuildPathTo(worldPoint))
		{
			CancelOrder();
			return;
		}
		_lmbMoveHeld = hold;
		PointerActiveRecently = true;
		EmitSignalMoveDestinationIssued(worldPoint);
	}

	public void IssueEnemyAttack(Node3D target, bool hold = false)
	{
		if (Player == null || Player.IsDead || !IsPickableEnemy(target)) return;
		if (IsMainHandRangedOrSpell(forSecondary: false))
		{
			BeginOrder(hold ? PointerOrderKind.AttackEnemy : PointerOrderKind.None);
			_targetEnemy = hold ? target : null;
			_lmbAttackHeld = hold;
			_isInAttackRange = true;
			_attackIntentPushed = true;
			AimAtPoint(target.GlobalPosition);
			InputController?.PushIntent(PlayerIntent.Primary);
			PointerActiveRecently = true;
			return;
		}

		BeginOrder(PointerOrderKind.AttackEnemy);
		_targetEnemy = target;
		_lmbAttackHeld = hold;
		PointerActiveRecently = true;
	}

	public void IssueEnemySecondary(Node3D target)
	{
		if (Player == null || Player.IsDead || !IsPickableEnemy(target)) return;
		if (IsMainHandRangedOrSpell(forSecondary: true))
		{
			IssueSecondaryAt(target.GlobalPosition);
			return;
		}

		BeginOrder(PointerOrderKind.AttackEnemy);
		_targetEnemy = target;
		_attackSecondary = true;
		PointerActiveRecently = true;
	}

	public void IssueInteract(IInteractionTarget target)
	{
		if (Player == null || Player.IsDead || !IsPickableInteractive(target)) return;
		BeginOrder(PointerOrderKind.Interact);
		_targetInteractive = target;
		PointerActiveRecently = true;
	}

	/// <summary>Walks to a staircase landing (if not already on it) and into <paramref name="trigger"/> to ascend or descend.</summary>
	public void IssueUseStairs(LevelTransitionTrigger trigger)
	{
		if (Player == null || Player.IsDead || !IsPickableStairs(trigger)) return;
		BeginOrder(PointerOrderKind.UseStairs);
		_targetStairs = trigger;
		_targetStairRoot = StairsTrigger.FindStairRoot(trigger);
		_targetStairLanding = StairsTrigger.GetLandingPosition(_targetStairRoot) ?? trigger.GlobalPosition;
		_stairsEnteringTrigger = MovementComponent?.StairsTrigger?.GetCurrentStairRoot() is { } currentRoot
			&& currentRoot == _targetStairRoot;
		if (_stairsEnteringTrigger)
		{
			_waypoints.Add(trigger.GlobalPosition.Xz());
		}
		PointerActiveRecently = true;
	}

	public void IssueStandStillPrimaryAt(Vector3 worldPoint, bool hold = false) =>
		IssueAimedIntentAt(worldPoint, PlayerIntent.Primary, standStillHold: hold);

	public void IssueSecondaryAt(Vector3 worldPoint) =>
		IssueAimedIntentAt(worldPoint, PlayerIntent.Secondary);

	public void IssueOffhandAt(Vector3 worldPoint, bool held = true) =>
		IssueAimedIntentAt(worldPoint, PlayerIntent.Offhand, offhandHold: held);

	public void ReleaseOffhand() => _mouseOffhandHeld = false;

	public IInteractionTarget PickInteractiveRayForTest(Vector3 rayOrigin, Vector3 rayDir)
	{
		World3D world = Player?.GetWorld3D();
		return world == null ? null : EnsurePicker().PickInteractive(world.DirectSpaceState, rayOrigin, rayDir, HasCursorAim, CursorGroundPoint, InteractivePickMargin);
	}

	public bool IsPickableStairs(LevelTransitionTrigger trigger) => EnsurePicker().IsPickableStairs(trigger);
	public bool IsPickableEnemy(Node3D candidate) => EnsurePicker().IsPickableEnemy(candidate);
	public bool IsPickableInteractive(IInteractionTarget target) => EnsurePicker().IsPickableInteractive(target);

	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventMouseButton mbRelease && !mbRelease.Pressed)
		{
			if (mbRelease.ButtonIndex == MouseButton.Left)
			{
				_lmbButtonDown = false;
				_lmbMoveHeld = false;
				_lmbAttackHeld = false;
				_lmbStandStillHeld = false;
			}
			else if (mbRelease.ButtonIndex is MouseButton.Middle or MouseButton.Xbutton1)
			{
				_mouseOffhandHeld = false;
			}
		}
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (!CanHandleWorldInput()) return;

		if (@event is InputEventMouseButton { Pressed: true } mb && mb.Device != -1)
		{
			if (mb.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
			{
				return;
			}

			if (mb.ButtonIndex is MouseButton.Left or MouseButton.Middle && mb.AltPressed)
			{
				return;
			}

			if (mb.ButtonIndex == MouseButton.Left)
			{
				_lmbButtonDown = true;
				_pendingLeftClick = true;
				_pendingLeftShift = mb.ShiftPressed || Input.IsKeyPressed(Key.Shift);
				PointerActiveRecently = true;
				GetViewport()?.SetInputAsHandled();
			}
			else if (mb.ButtonIndex == MouseButton.Right)
			{
				_pendingRightClick = true;
				_pendingRightShift = mb.ShiftPressed || Input.IsKeyPressed(Key.Shift);
				PointerActiveRecently = true;
				GetViewport()?.SetInputAsHandled();
			}
			else if (mb.ButtonIndex is MouseButton.Middle or MouseButton.Xbutton1)
			{
				_mouseOffhandHeld = true;
				_pendingOffhandPress = true;
				PointerActiveRecently = true;
				GetViewport()?.SetInputAsHandled();
			}
		}
	}

	public override void _PhysicsProcess(double delta)
	{
		if (Player == null || Player.IsDead)
		{
			CancelOrder(clearHolds: true);
			ClearHover();
			return;
		}

		if (InputComponent == null) return;

		if (!UiScale.TouchEnabled && MouseCursor.IsShown && InputComponent.DeviceEnabled && _isFocused && GetTree()?.Paused != true)
		{
			UpdateCursorPick();
		}
		else if (UiScale.TouchEnabled || ((!InputComponent.DeviceEnabled || !MouseCursor.IsShown) && !_hasTestCursorOverride))
		{
			ClearHover();
		}

		// Manual directional input (WASD / stick / test script) immediately overrides click-to-move.
		if (!InputComponent.IsPointerDriven && InputComponent.InputDirection != Vector3.Zero)
		{
			CancelOrder(clearHolds: true);
			PointerActiveRecently = false;
			return;
		}

		InputComponent.ClearPointerDirection();

		if (Player.IsHit || Player.ActionGate?.IsStatusLocked == true)
		{
			CancelOrder();
			return;
		}

		ProcessPendingClicks();

		if (Player.InteractionComponent?.IsActive == true)
		{
			return;
		}

		if (_lmbStandStillHeld && HasCursorAim)
		{
			SetPendingAim(CursorAimDirection);
		}

		switch (_orderKind)
		{
			case PointerOrderKind.MoveTo:
				TickMoveOrder(delta);
				break;
			case PointerOrderKind.AttackEnemy:
				TickAttackOrder(delta);
				break;
			case PointerOrderKind.Interact:
				TickInteractOrder(delta);
				break;
			case PointerOrderKind.UseStairs:
				TickStairsOrder(delta);
				break;
		}
	}

	private PointerTargetPicker EnsurePicker() => _picker ??= new PointerTargetPicker(this, Player, _level, InteractivePickMargin);

	private void BeginOrder(PointerOrderKind kind)
	{
		CancelOrder();
		_lmbMoveHeld = false;
		_lmbAttackHeld = false;
		_lmbStandStillHeld = false;
		_orderKind = kind;
	}

	private void AimAtPoint(Vector3 worldPoint)
	{
		if (Player == null || !(worldPoint - Player.GlobalPosition).TryNormalizeHorizontal(out Vector3 dir)) return;
		CursorGroundPoint = worldPoint;
		CursorAimDirection = dir;
		HasCursorAim = true;
		SetPendingAim(dir);
	}

	private void IssueAimedIntentAt(Vector3 worldPoint, PlayerIntent intent, bool standStillHold = false, bool? offhandHold = null)
	{
		if (Player == null || Player.IsDead) return;
		BeginOrder(PointerOrderKind.None);
		_lmbStandStillHeld = standStillHold;
		if (offhandHold.HasValue) _mouseOffhandHeld = offhandHold.Value;
		AimAtPoint(worldPoint);
		PointerActiveRecently = true;
		InputController?.PushIntent(intent);
	}

	private void ProcessPendingClicks()
	{
		if (_pendingLeftClick)
		{
			_pendingLeftClick = false;
			bool shiftHeld = _pendingLeftShift;
			_pendingLeftShift = false;
			IsAutoChanneling = false;

			if (shiftHeld)
			{
				BeginOrder(PointerOrderKind.None);
				_lmbStandStillHeld = _lmbButtonDown;
				if (HasCursorAim) SetPendingAim(CursorAimDirection);
				PointerActiveRecently = true;
				InputController?.PushIntent(PlayerIntent.Primary);
			}
			else if (HoveredEnemy != null)
			{
				IssueEnemyAttack(HoveredEnemy, hold: _lmbButtonDown);
			}
			else if (HoveredInteractive != null)
			{
				IssueInteract(HoveredInteractive);
			}
			else if (HoveredStairs != null)
			{
				IssueUseStairs(HoveredStairs);
			}
			else if (HasCursorAim)
			{
				IssueGroundMove(CursorGroundPoint, hold: _lmbButtonDown);
			}
		}

		if (_pendingRightClick)
		{
			_pendingRightClick = false;
			bool rightShift = _pendingRightShift;
			_pendingRightShift = false;
			if (!rightShift && HoveredEnemy != null && !IsMainHandRangedOrSpell(forSecondary: true))
			{
				IssueEnemySecondary(HoveredEnemy);
			}
			else
			{
				IssueSecondaryAt(ResolveClickAimTarget());
			}
		}

		if (_pendingOffhandPress)
		{
			_pendingOffhandPress = false;
			IssueOffhandAt(ResolveClickAimTarget(), held: _mouseOffhandHeld);
		}
	}

	private Vector3 ResolveClickAimTarget() => HoveredEnemy != null
		? HoveredEnemy.GlobalPosition
		: (HasCursorAim ? CursorGroundPoint : Player.GlobalPosition + (MovementComponent?.LookAtDirection ?? Vector3.Forward));

	private void TickMoveOrder(double delta)
	{
		if (_lmbMoveHeld && HasCursorAim)
		{
			Vector3 moveGoal = CursorGroundPoint;
			if (_navigation == null || _navigation.HasClearLine(Player.GlobalPosition, moveGoal, EnemyBase.DefaultBodyRadius))
			{
				_waypoints.Clear();
				_waypoints.Add(moveGoal.Xz());
				_waypointIndex = 0;
			}
			else if (_repathCooldown.Tick(delta))
			{
				_repathCooldown.Start(RepathInterval);
				BuildPathTo(moveGoal);
			}
		}

		if (!SteerAlongWaypoints(delta))
		{
			CancelOrder();
		}
	}

	private void TickAttackOrder(double delta)
	{
		if (!IsPickableEnemy(_targetEnemy))
		{
			CancelOrder();
			return;
		}

		if (IsMainHandRangedOrSpell(_attackSecondary))
		{
			CommitAttackInPlace();
			return;
		}

		Weapon weapon = Player.Inventory?.EquippedWeapon;
		MeleeAttackProfile contact = Player.AttackController?.ResolveMeleeContact(weapon, _attackSecondary)
			?? Player.AttackController?.DefaultMeleeContact;
		float reach = contact?.EngagementDistance ?? 2.0f;

		float edgeDist = AreaSpellTargets.EdgeDistance(_targetEnemy, Player.GlobalPosition);
		if (edgeDist <= reach)
		{
			World3D world = Player.GetWorld3D();
			if (world == null || WorldSight.IsClear(
				world,
				Player.GlobalPosition + Vector3.Up,
				_targetEnemy.GlobalPosition + Vector3.Up,
				mask: WorldSight.Structure))
			{
				CommitAttackInPlace();
				return;
			}
		}

		_isInAttackRange = false;
		_attackIntentPushed = false;
		bool shouldRepath = _repathCooldown.Tick(delta);
		if (_waypoints.Count == 0 || _waypointIndex >= _waypoints.Count || shouldRepath)
		{
			_repathCooldown.Start(RepathInterval);
			if (!BuildPathTo(_targetEnemy.GlobalPosition))
			{
				CancelOrder();
				return;
			}
		}

		if (!SteerAlongWaypoints(delta))
		{
			CancelOrder();
		}
	}

	private void CommitAttackInPlace()
	{
		_isInAttackRange = true;
		InputComponent.ClearPointerDirection();
		if ((_targetEnemy.GlobalPosition - Player.GlobalPosition).TryNormalizeHorizontal(out Vector3 toTarget))
		{
			SetPendingAim(toTarget);
		}
		if (!_attackIntentPushed)
		{
			InputController?.PushIntent(_attackSecondary ? PlayerIntent.Secondary : PlayerIntent.Primary);
			_attackIntentPushed = true;
		}
		if (_attackSecondary || !_lmbAttackHeld)
		{
			CancelOrder();
		}
	}

	private bool IsMainHandRangedOrSpell(bool forSecondary)
	{
		Weapon weapon = Player?.Inventory?.EquippedWeapon;
		if (weapon is RangedWeapon) return true;
		return forSecondary && Player?.ActionManager?.GetAction(ActionManager.SecondarySlotIndex) is SpellCastAction;
	}

	private void TickInteractOrder(double delta)
	{
		if (_targetInteractive == null || !_targetInteractive.IsInteractive || !GodotObject.IsInstanceValid(_targetInteractive.TargetNode))
		{
			CancelOrder();
			return;
		}

		var context = Player.InteractionContext;
		InteractionOffer offer = _targetInteractive.GetOffer(context);
		if (!offer.IsValid)
		{
			CancelOrder();
			return;
		}

		Vector3 targetPos = _targetInteractive.TargetNode.GlobalPosition;
		float vertDist = Mathf.Abs(targetPos.Y - Player.GlobalPosition.Y);
		float horizDist = targetPos.HorizontalDistanceTo(Player.GlobalPosition);
		float stopRange = Mathf.Max(0.5f, offer.Range - 0.15f);

		if (horizDist <= stopRange && vertDist <= 2.5f
			&& Player.InteractionComponent?.HasLineOfSight(_targetInteractive) != false)
		{
			TryExecuteInteractArrival(offer, context, targetPos);
			return;
		}

		int gateVersion = _navigation?.GateVersion ?? 0;
		if (_waypoints.Count == 0
			|| gateVersion != _interactGateVersion
			|| targetPos.HorizontalDistanceTo(_interactLastTargetPos) > 0.25f)
		{
			_interactGateVersion = gateVersion;
			_interactLastTargetPos = targetPos;
			if (!BuildPathToInteractive(_targetInteractive, targetPos))
			{
				TryArriveOrCancelInteract(offer, context, targetPos, horizDist, vertDist);
				return;
			}
		}

		if (!SteerAlongWaypoints(delta))
		{
			TryArriveOrCancelInteract(offer, context, targetPos, horizDist, vertDist);
		}
	}

	private void TryArriveOrCancelInteract(
		in InteractionOffer offer,
		in ActorInteractionContext context,
		Vector3 targetPos,
		float horizDist,
		float vertDist)
	{
		// If already within full offer.Range with LOS, still commit/show prompt before cancelling.
		if (horizDist <= offer.Range && vertDist <= 2.5f
			&& Player.InteractionComponent?.HasLineOfSight(_targetInteractive) != false)
		{
			TryExecuteInteractArrival(offer, context, targetPos);
		}
		else
		{
			CancelOrder();
		}
	}

	private void TryExecuteInteractArrival(in InteractionOffer offer, in ActorInteractionContext context, Vector3 targetPos)
	{
		InputComponent.ClearPointerDirection();
		if ((targetPos - Player.GlobalPosition).TryNormalizeHorizontal(out Vector3 toTarget))
		{
			MovementComponent?.SetLookAtDirection(toTarget);
		}

		if (offer.IsActionable)
		{
			InteractionRequestResult result = Player.InteractionComponent?.TryBegin(offer, context) ?? InteractionRequestResult.NoOffer;
			if (result == InteractionRequestResult.Success)
			{
				bool channeling = Player.InteractionComponent?.IsActive == true;
				CancelOrder();
				IsAutoChanneling = channeling;
			}
			else if (result != InteractionRequestResult.Busy)
			{
				CancelOrder();
			}
		}
		else
		{
			Player.InteractionController?.ShowOfferPrompt(_targetInteractive, offer);
			CancelOrder();
		}
	}

	private void TickStairsOrder(double delta)
	{
		if (!GodotObject.IsInstanceValid(_targetStairs) || !_targetStairs.IsInsideTree())
		{
			CancelOrder();
			return;
		}

		if (!_stairsEnteringTrigger)
		{
			bool onTargetStairs = _targetStairRoot != null && MovementComponent?.StairsTrigger?.GetCurrentStairRoot() == _targetStairRoot;
			if (onTargetStairs || Player.GlobalPosition.HorizontalDistanceTo(_targetStairLanding) <= ArrivalRadius * 2f)
			{
				EnterStairsTrigger(_targetStairs);
			}
			else
			{
				if (_waypoints.Count == 0 && !BuildPathTo(_targetStairLanding))
				{
					CancelOrder();
					return;
				}

				if (!SteerAlongWaypoints(delta))
				{
					if (Player.GlobalPosition.HorizontalDistanceTo(_targetStairLanding) <= ArrivalRadius * 3f)
					{
						EnterStairsTrigger(_targetStairs);
					}
					else
					{
						CancelOrder();
					}
				}
				return;
			}
		}

		if (_waypoints.Count == 0)
		{
			_waypoints.Add(_targetStairs.GlobalPosition.Xz());
			_waypointIndex = 0;
		}

		if (!SteerAlongWaypoints(delta))
		{
			CancelOrder();
		}
	}

	private void EnterStairsTrigger(LevelTransitionTrigger trigger)
	{
		_stairsEnteringTrigger = true;
		_waypoints.Clear();
		_waypoints.Add(trigger.GlobalPosition.Xz());
		_waypointIndex = 0;
		ResetProgressTracking();
	}

	private bool BuildPathToInteractive(IInteractionTarget target, Vector3 targetPos)
	{
		if (BuildPathTo(targetPos))
		{
			return true;
		}

		Door door = PointerTargetPicker.ResolveDoor(target);
		if (door == null || !GodotObject.IsInstanceValid(door))
		{
			return false;
		}

		if (!door.GlobalTransform.Basis.Z.TryNormalizeHorizontal(out Vector3 doorNormal)
			&& !(Player.GlobalPosition - door.GlobalPosition).TryNormalizeHorizontal(out doorNormal))
		{
			return false;
		}

		Vector3 doorFloor = door.GlobalPosition with { Y = Player.GlobalPosition.Y };
		float firstSign = (Player.GlobalPosition - door.GlobalPosition).Dot(doorNormal) >= 0f ? 1f : -1f;
		ReadOnlySpan<float> offsets = [1.35f, 1.75f];
		for (int side = 0; side < 2; side++)
		{
			float sign = side == 0 ? firstSign : -firstSign;
			foreach (float dist in offsets)
			{
				if (BuildPathTo(doorFloor + doorNormal * (sign * dist)))
				{
					return true;
				}
			}
		}

		return false;
	}

	private bool BuildPathTo(Vector3 goal)
	{
		_waypoints.Clear();
		_waypointIndex = 0;
		_stuckElapsed = 0f;
		_lastProgressDist = float.MaxValue;

		if (_navigation == null)
		{
			_waypoints.Add(goal.Xz());
			return true;
		}

		Node3D currentStairs = MovementComponent?.StairsTrigger?.GetCurrentStairRoot();
		Vector3? stairLanding = currentStairs != null ? StairsTrigger.GetLandingPosition(currentStairs) : null;
		if (stairLanding.HasValue && !_navigation.IsTraversable(Player.GlobalPosition, EnemyBase.DefaultBodyRadius))
		{
			return TryFindPathViaAnchor(stairLanding.Value, goal);
		}

		if (_navigation.TryFindPath(Player.GlobalPosition, goal, EnemyBase.DefaultBodyRadius, _waypoints))
		{
			if (_waypoints.Count == 0)
			{
				_waypoints.Add(goal.Xz());
			}
			return true;
		}

		if (stairLanding.HasValue && TryFindPathViaAnchor(stairLanding.Value, goal))
		{
			return true;
		}

		return _navigation.TryFindTraversable(Player.GlobalPosition, EnemyBase.DefaultBodyRadius, 4.0f, out Vector3 snapped)
			&& TryFindPathViaAnchor(snapped, goal);
	}

	private bool TryFindPathViaAnchor(Vector3 anchor, Vector3 goal)
	{
		if (!_navigation.TryFindPath(anchor, goal, EnemyBase.DefaultBodyRadius, _waypoints))
		{
			return false;
		}
		Vector2 anchorXz = anchor.Xz();
		if (_waypoints.Count == 0 || _waypoints[0].DistanceTo(anchorXz) > ArrivalRadius)
		{
			_waypoints.Insert(0, anchorXz);
		}
		return true;
	}

	private bool SteerAlongWaypoints(double delta)
	{
		Vector2 pos2 = Player.GlobalPosition.Xz();
		while (_waypointIndex < _waypoints.Count && pos2.DistanceTo(_waypoints[_waypointIndex]) <= ArrivalRadius)
		{
			_waypointIndex++;
			_stuckElapsed = 0f;
			_lastProgressDist = float.MaxValue;
		}

		if (_waypointIndex >= _waypoints.Count)
		{
			InputComponent.ClearPointerDirection();
			return false;
		}

		Vector2 next = _waypoints[_waypointIndex];
		Vector2 toNext = next - pos2;
		float dist = toNext.Length();
		if (dist <= 0.001f)
		{
			InputComponent.ClearPointerDirection();
			return false;
		}

		InputComponent.SetPointerDirection(new Vector3(toNext.X / dist, 0f, toNext.Y / dist));

		if (CanAdvanceLocomotion())
		{
			if (dist < _lastProgressDist - 0.03f)
			{
				_lastProgressDist = dist;
				_stuckElapsed = 0f;
			}
			else
			{
				_stuckElapsed += (float)delta;
				if (_stuckElapsed >= StuckTimeout)
				{
					InputComponent.ClearPointerDirection();
					return false;
				}
			}
		}
		else
		{
			_stuckElapsed = 0f;
		}

		return true;
	}

	private bool CanAdvanceLocomotion() =>
		!Player.IsPerformingAction
		&& Player.GuardComponent?.IsGuarding != true
		&& Player.GuardComponent?.IsGuardRecovering != true
		&& Player.DodgeComponent?.IsDodging != true
		&& Player.InteractionComponent?.IsActive != true;

	private void ResetProgressTracking()
	{
		_repathCooldown.Start(RepathInterval);
		_stuckElapsed = 0f;
		_lastProgressDist = float.MaxValue;
	}

	private void UpdateCursorPick()
	{
		Viewport viewport = GetViewport();
		Camera3D camera = viewport?.GetCamera3D();
		if (camera == null || !camera.IsInsideTree())
		{
			ClearHover();
			return;
		}

		Vector2 mousePos = viewport.GetMousePosition();
		if (!viewport.GetVisibleRect().HasPoint(mousePos))
		{
			ClearHover();
			return;
		}

		Vector3 rayOrigin = camera.ProjectRayOrigin(mousePos);
		Vector3 rayDir = camera.ProjectRayNormal(mousePos);
		float groundY = Player.GlobalPosition.Y;
		if (MovementComponent?.StairsTrigger?.GetCurrentStairRoot() is { } currentStairRoot
			&& StairsTrigger.GetLandingPosition(currentStairRoot) is Vector3 currentLanding)
		{
			groundY = currentLanding.Y;
		}
		Plane groundPlane = new(Vector3.Up, groundY);
		Vector3? hit = groundPlane.IntersectsRay(rayOrigin, rayDir);
		if (hit.HasValue)
		{
			CursorGroundPoint = hit.Value;
			if ((hit.Value - Player.GlobalPosition).TryNormalizeHorizontal(out Vector3 aim))
			{
				CursorAimDirection = aim;
				HasCursorAim = true;
			}
		}

		World3D world = Player.GetWorld3D();
		if (world == null)
		{
			SetHover(null, null, null);
			return;
		}

		PhysicsDirectSpaceState3D space = world.DirectSpaceState;
		PointerTargetPicker picker = EnsurePicker();
		Node3D enemy = picker.PickEnemy(space, rayOrigin, rayDir, HasCursorAim, CursorGroundPoint, EnemyPickMargin);
		IInteractionTarget interactive = enemy == null
			? picker.PickInteractive(space, rayOrigin, rayDir, HasCursorAim, CursorGroundPoint, InteractivePickMargin)
			: null;
		LevelTransitionTrigger stairs = enemy == null && interactive == null
			? picker.PickStairs(space, rayOrigin, rayDir)
			: null;
		SetHover(enemy, interactive, stairs);
	}

	private void SetHover(Node3D enemy, IInteractionTarget interactive, LevelTransitionTrigger stairs)
	{
		Node3D prevEnemy = HoveredEnemy;
		Node3D prevInteractive = HoveredInteractive?.TargetNode;
		Node3D prevStairs = HoveredStairs;

		HoveredEnemy = enemy;
		HoveredInteractive = interactive;
		HoveredStairs = stairs;

		Node3D interactiveNode = interactive?.TargetNode;
		if (!ReferenceEquals(prevEnemy, enemy)
			|| !ReferenceEquals(prevInteractive, interactiveNode)
			|| !ReferenceEquals(prevStairs, stairs))
		{
			EmitSignalHoverTargetChanged(enemy, interactiveNode, stairs);
		}
	}

	private void ClearHover() => SetHover(null, null, null);

	private void SetPendingAim(Vector3 direction)
	{
		if (direction.TryNormalizeHorizontal(out Vector3 normalized))
		{
			_pendingAimDirection = normalized;
		}
	}

	private bool CanHandleWorldInput() =>
		Player != null && !Player.IsDead && _isFocused
		&& !UiScale.TouchEnabled
		&& InputComponent?.DeviceEnabled != false
		&& GetTree()?.Paused != true;
}