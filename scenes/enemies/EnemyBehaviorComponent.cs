using Godot;

/// <summary>
/// High-level behavior states available to enemy AI controllers.
/// </summary>
public enum EnemyBehaviorState
{
	Sleeping,
	Idle,
	Guarding,
	Patrolling,
	Searching,
	Chasing,
	Fleeing,
	Dead
}

/// <summary>
/// Timed enemy activities that temporarily interrupt normal behavior decisions. <see cref="Acting"/> covers every
/// authored <see cref="MonsterAction"/>; the running action itself says what it is.
/// </summary>
public enum EnemyAction
{
	None,
	Spawning,
	StandingUp,
	Hit,
	Acting,
	Dying,
}

/// <summary>
/// Thin host that wires up an enemy's AI: it owns the perception and navigation components, the
/// behavior <see cref="EnemyStateMachine"/>, and the timed-action layer (spawn, hit, acting, death)
/// that gates the machine. Per-state behavior lives in the <see cref="IEnemyState"/> classes, shared
/// data in <see cref="EnemyContext"/> and action choice in <see cref="MonsterActionRuntime"/>; this
/// component ties them together, holds the one running <see cref="MonsterActionRun"/>, and surfaces
/// the animation <c>Is*</c> flags.
/// </summary>
/// <remarks>
/// Monster-specific tuning lives in <see cref="EnemyBehaviorProfile"/> resources and its actions, so new
/// monsters and new kinds of action never change this controller.
/// </remarks>
public partial class EnemyBehaviorComponent : Node, ICombatAwareness
{
	/// <summary>
	/// Character body moved and rotated by this behavior controller.
	/// </summary>
	[Export] public EnemyBase Actor { get; set; }

	/// <summary>
	/// Movement component used to apply navigation directions.
	/// </summary>
	[Export] public MovementComponent MovementComponent { get; set; }

	/// <summary>
	/// Health component observed for death transitions.
	/// </summary>
	[Export] public HealthComponent HealthComponent { get; set; }

	/// <summary>
	/// Authored behavior tuning for this enemy type.
	/// </summary>
	[Export] public EnemyBehaviorProfile Profile { get; set; }
	/// <summary>
	/// Optional visual entrance that signals readiness in place of the fixed spawning timer. A gatekeeper's also holds it
	/// in the opening pose until its room is sealed (<see cref="AwaitEntrance"/>).
	/// </summary>
	[Export] public SpawnAnimationComponent SpawnAnimation { get; set; }
	/// <summary>The rig's locomotion tree. A ground arrival follows its spawn clip when it has one.</summary>
	[Export] public AnimationTree Locomotion { get; set; }
	/// <summary>The clip the rig dies through, from its locomotion tree; empty without one.</summary>
	public StringName DeathClip => Locomotion?.TreeRoot is AnimationNodeStateMachine states && states.HasNode(DyingState)
		&& states.GetNode(DyingState) is AnimationNodeAnimation dying ? dying.Animation : "";
	private static readonly StringName DyingState = "Dying";
	[Export] public PackedScene GroundEntrance { get; set; }
	[Export] public SurfaceAppearanceController SpawnSurface { get; set; }
	[Export] public SurfaceAppearanceProfile SpawnFade { get; set; }
	private bool _aiEnabled = true;
	[Export]
	public bool AIEnabled
	{
		get => _aiEnabled;
		set
		{
			if (_aiEnabled == value) return;
			_aiEnabled = value;
			if (!IsNodeReady() || _context == null) return;
			if (!value) MovementComponent?.Stop();
			else if (!IsDead) SetBehavior(Target != null && GodotObject.IsInstanceValid(Target)
				? EnemyBehaviorState.Chasing : EnemyBehaviorState.Idle);
		}
	}

	public EnemyBehaviorState CurrentBehavior => _machine?.CurrentId ?? EnemyBehaviorState.Idle;
	public EnemyAction CurrentAction { get; private set; } = EnemyAction.Spawning;

	// The actor's AnimationTree advances on these; attacks, defenses and staggers pose through CombatAnimationComponent.
	public bool IsSleeping => CurrentBehavior == EnemyBehaviorState.Sleeping;
	public bool IsMoving => CurrentAction == EnemyAction.None && MovementComponent.IsMoving;
	public bool IsFalling => MovementComponent.IsFalling;
	public bool IsDead => CurrentAction == EnemyAction.Dying || CurrentBehavior == EnemyBehaviorState.Dead;
	/// <summary>The started action, or null; tools read it to show what the monster is doing.</summary>
	public MonsterActionRun RunningAction => _running;
	/// <summary>Cooldowns and selection state for tools; null until ready.</summary>
	public MonsterActionRuntime Actions => _context?.Actions;
	/// <summary>Drives the tree's Hit state: a knockback outside a stagger, since a stagger poses its own reaction.</summary>
	public bool IsKnockedBack => MovementComponent.IsKnockedBack;

	/// <summary>
	/// The target node that the enemy is chasing
	/// </summary>
	public Node3D Target => _context?.Target;
	/// <summary>Moves the actor over the floor's navigation; null until ready.</summary>
	public NavigationComponent Navigation => _navigation;
	/// <summary>Latest engagement choice for debug tools; changes are also emitted to the combat trace.</summary>
	public string TacticalDecisionReason => _context?.TacticalDecisionReason ?? "inactive";

	/// <summary>Held in the opening pose of its entrance, which <see cref="PlayEntrance"/> starts.</summary>
	public bool IsAwaitingEntrance { get; private set; }

	private NavigationComponent _navigation;
	private EnemyBehaviorProfile _profile;
	private AttackController _attackController;
	private EnemyContext _context;
	private EnemyStateMachine _machine;
	private MonsterActionRun _running;
	private Cooldown _actionCooldown;
	private Cooldown _supportCheck;
	// How often a monster without a target looks for a self or ally support action.
	private const float IdleSupportInterval = 0.25f;
	private readonly StumbleHeading _stumble = new();
	/// <summary>Share of its speed a confused monster staggers at.</summary>
	private const float StumblePace = .5f;
	/// <summary>Metres of open floor a confused monster needs ahead, so it never staggers into a pit.</summary>
	private const float StumbleLookAhead = .8f;
	// Slots of the target currently engaged; the running action holds its own.
	private AttackSlotsComponent _engagedSlots;

	/// <summary>Seed action and patrol choices independently from attack and defense execution.</summary>
	public void ConfigureActionRandom(ulong seed)
	{
		_context?.Actions.ConfigureRandom(seed);
		_context?.ConfigurePatrolRandom(GenerationRandom.DeriveSeed(seed, "patrol"));
		_stumble.ConfigureRandom(GenerationRandom.DeriveSeed(seed, "confusion"));
	}

	public override void _Ready()
	{
		if (!Actor.DefinitionValid) return;
		ProcessPhysicsPriority = CombatPhysics.Steering;
		base._Ready();

		_profile = Profile ?? new EnemyBehaviorProfile();
		if (_profile.Combat == null)
		{
			GD.PushError($"{Name}: the behavior profile has no combat profile.");
			return;
		}
		CurrentAction = _profile.InitialAction;

		// SightRay stays authored as a direct child of this component so inherited enemy scenes are not
		// disturbed; the perception component drives it by reference.
		var perception = GetNode<PerceptionComponent>("Perception");
		_navigation = GetNode<NavigationComponent>("Navigation");
		perception.Initialize(Actor, _profile, GetNode<RayCast3D>("SightRay"), _navigation.Layer == NavigationLayer.Phasing);
		_navigation.Initialize(Actor, MovementComponent, Actor.BodyRadius, _profile.StayInHomeRoom);

		_attackController = Actor.AttackController;

		// The context is the shared blackboard the behavior states read and mutate; the state machine
		// owns the behavior layer. The timed-action layer (spawn, hit, attack, death) stays on this
		// host as a gate above the machine - see _PhysicsProcess.
		_context = new EnemyContext(Actor, MovementComponent, perception, _navigation, _profile, filter => TryRequestAction(filter));
		if (_attackController != null) _attackController.AttackFinished += OnAttackFinished;
		_machine = new EnemyStateMachine(_context, new IEnemyState[]
		{
			new IdleState(),
			new PatrollingState(),
			new SearchingState(),
			new ChasingState(),
			new FleeingState(),
			new PassiveState(EnemyBehaviorState.Sleeping),
			new PassiveState(EnemyBehaviorState.Guarding),
			new PassiveState(EnemyBehaviorState.Dead),
		}, _profile.InitialBehavior);

		// Ensure to properly initialize the enemy's state with the current selection
		GameDebug.Ai($"{GetParent().Name} is initialized with {CurrentBehavior} and {CurrentAction}");
		_actionCooldown.Start(_profile.GetActionDuration(CurrentAction));
		if (CurrentAction == EnemyAction.Spawning) SpawnAnimation?.Begin();

		if (HealthComponent != null)
		{
			this.SubscribeUntilExit(
				HealthComponent,
				healthComponent => healthComponent.Died += OnDie,
				healthComponent => healthComponent.Died -= OnDie);
		}

		ApplyPhaseTurnRate(Actor.HealthPhases?.CurrentPhase ?? 0);
		this.SubscribeUntilExit(Actor.HealthPhases,
			phases => phases.PhaseChanged += OnPhaseChanged,
			phases => phases.PhaseChanged -= OnPhaseChanged);
	}

	public override void _PhysicsProcess(double delta)
	{
		if (_context == null) return;
		_context.TickThrottles(delta);
		SyncEngagedSlots();
		var gate = Actor.ActionGate;
		if (IsCowering)
		{
			DropActivity();
			MovementComponent.Stop();
			return;
		}
		if (IsDisoriented)
		{
			Stumble(delta);
			return;
		}
		_stumble.Reset();
		// A raised guard slows a monster but does not stop its pursuit: it keeps closing in behind it.
		bool guarding = gate?.CurrentKind == ActorActionKind.Guard;
		if (gate?.Disabled == true || (gate?.IsBusy == true && _running == null && !guarding))
		{
			MovementComponent.Stop();
			_navigation.ResetStuckTracking();
			return;
		}

		// Action layer: timed activities (spawn, stand up, hit, a running action, death) interrupt the
		// behavior layer. While one is active the body holds still and the state machine does not tick;
		// when it ends control returns to the machine.
		if (CurrentAction != EnemyAction.None)
		{
			MovementComponent.Stop();
			_navigation.ResetStuckTracking();
			if (_running != null)
			{
				_running.Tick(_context, delta);
				if (_running?.IsFinished == true) SetAction(EnemyAction.None);
			}
			else if (CurrentAction == EnemyAction.Spawning && SpawnAnimation != null)
			{
				if (!IsAwaitingEntrance && SpawnAnimation.Advance(delta)) SetAction(EnemyAction.None);
			}
			else if (_actionCooldown.Tick(delta)) SetAction(EnemyAction.None);
		}
		// A monster waiting in disguise neither looks for targets nor moves until something wakes it.
		else if (AIEnabled && Actor.AmbushComponent is not { IsDormant: true })
		{
			// Self and ally support stays available without a hostile target or a chase state, checked on a short cadence.
			if (Target == null && _supportCheck.Tick(delta))
			{
				_supportCheck.Start(IdleSupportInterval);
				if (TryRequestAction(MonsterActionFilter.SupportOnly) == ActorActionRequestResult.Success) return;
			}
			if (Target != null && Actor.IsAmnesiac) WalkOff();
			_machine.Tick(delta);
		}
	}

	/// <summary>Amnesia: lets go of the target for good and wanders off, away from where it stood (<see cref="PatrollingState"/>).</summary>
	private void WalkOff()
	{
		_context.RecordTargetPosition();
		_context.Target = null;
		_context.ResetReachabilityCache();
		SetBehavior(EnemyBehaviorState.Patrolling);
	}

	/// <summary>Sneak-attack window: no target yet, and not searching, chasing or fleeing. Amnesia opens none.</summary>
	public bool IsUnaware => _context != null && !IsDead && Target == null && !Actor.IsAmnesiac
		&& CurrentBehavior is EnemyBehaviorState.Sleeping or EnemyBehaviorState.Idle or EnemyBehaviorState.Guarding or EnemyBehaviorState.Patrolling;

	/// <summary>A sneak attack wakes the monster and turns it on the hostile attacker who struck it; with amnesia it forgets the blow at once.</summary>
	public void NoticeAttacker(Node attacker)
	{
		if (_context == null || IsDead || Target != null || Actor.IsAmnesiac || attacker is not Node3D attackerNode
			|| !CombatAllegiance.AreHostile(Actor, attackerNode)) return;
		SetTarget(attackerNode);
		SetBehavior(EnemyBehaviorState.Chasing);
	}

	/// <summary>When struck by an opposing actor (such as a possessed enemy), switch aggro if idle or busy elsewhere.</summary>
	public void NoticeHostileAttack(Node attackerNode)
	{
		if (attackerNode is not Node3D attacker || _context == null || IsDead || Actor.IsAmnesiac || !GodotObject.IsInstanceValid(attacker)
			|| !CombatAllegiance.AreHostile(Actor, attacker) || !_context.CanReachTarget(attacker, whenUnknown: true)) return;
		if (Target == null || (Target is Player && attacker is EnemyBase))
		{
			SetTarget(attacker);
			SetBehavior(EnemyBehaviorState.Chasing);
		}
	}

	/// <summary>Drops any invalid target and re-scans immediately when this actor's allegiance flips.</summary>
	public void OnAllegianceChanged()
	{
		if (IsDead || _context == null) return;
		if (CurrentAction == EnemyAction.Acting) SetAction(EnemyAction.None);
		ForgetTarget();
	}

	/// <summary>Drops the target and re-scans from idle, as when its allegiance flips or it goes back into hiding.</summary>
	public void ForgetTarget()
	{
		if (IsDead || _context == null) return;
		_context.Target = null;
		_context.ResetScanCooldown();
		_context.ResetReachabilityCache();
		if (CurrentBehavior is not (EnemyBehaviorState.Dead or EnemyBehaviorState.Sleeping))
			SetBehavior(EnemyBehaviorState.Idle);
	}

	private void OnPhaseChanged(int previous, int current) => ApplyPhaseTurnRate(current);

	/// <summary>Each health phase may turn the monster faster (<see cref="EnemyCombatProfile.TurnRateByPhase"/>).</summary>
	private void ApplyPhaseTurnRate(int phase) => MovementComponent.TurnRateScale = _profile.Combat?.TurnRateScale(phase) ?? 1;

	private void OnAttackFinished(AttackIdentity identity, bool interrupted)
	{
		if (interrupted && _attackController.FinishedBeforeContact) _context?.Actions.RefundAttack();
		_context?.Tactics.AttackFinished(identity, interrupted);
		_context?.TacticalSelector?.AttackFinished(identity);
	}

	public override void _ExitTree()
	{
		if (_attackController != null) _attackController.AttackFinished -= OnAttackFinished;
		ForgetSlots();
		EndRunningAction();
	}

	/// <summary>Leave the previous target's ring and slots when the target changes or is lost.</summary>
	private void SyncEngagedSlots()
	{
		var slots = _context.TargetSlots;
		if (slots == _engagedSlots) return;
		if (GodotObject.IsInstanceValid(_engagedSlots)) _engagedSlots.Forget(Actor);
		_engagedSlots = slots;
	}

	private void ForgetSlots()
	{
		if (GodotObject.IsInstanceValid(_engagedSlots)) _engagedSlots.Forget(Actor);
		_running?.ForgetSlots(Actor);
		_engagedSlots = null;
	}

	/// <summary>
	/// Select one ready action through the actor's <see cref="MonsterActionRuntime"/> and start it. A rejected start
	/// changes no cooldown or history; it only delays the next attempt briefly.
	/// </summary>
	public ActorActionRequestResult TryRequestAction(MonsterActionFilter filter = MonsterActionFilter.All)
	{
		// Another action holding the gate (a raised guard) is no failed attempt: it arms no retry delay.
		if (!IsFreeToAct || Actor.ActionGate?.IsBusy == true) return ActorActionRequestResult.Busy;
		if (_context.Actions.Select(filter) is not { } choice) return ActorActionRequestResult.Unavailable;
		var (action, target) = choice;
		var result = action.TryStart(_context, target, out var run);
		if (CombatTrace.Enabled)
			CombatTrace.Write(Actor, "ai.action_attempt", ("action", action.Label), ("type", action.GetType().Name),
				("target", target?.Name.ToString() ?? ""), ("result", result.ToString()));
		if (result == ActorActionRequestResult.Success && run == null)
			throw new System.InvalidOperationException($"{action.GetType().Name}.TryStart reported success without a run.");
		if (result != ActorActionRequestResult.Success)
		{
			_context.Actions.Rejected(action, result);
			return result;
		}
		_context.Actions.Accepted(action, target);
		SetAction(EnemyAction.Acting);
		_running = run;
		return ActorActionRequestResult.Success;
	}

	/// <summary>
	/// Whether <see cref="TryRequestAction"/> would find an action for <paramref name="filter"/> now, without starting one
	/// and whatever holds the action gate, which a caller such as a counter frees first.
	/// </summary>
	public bool CanRequestAction(MonsterActionFilter filter) => IsFreeToAct && _context.Actions.HasReady(filter);

	private bool IsFreeToAct => _context?.CombatProfile != null && CurrentAction == EnemyAction.None && !IsDead && !MovementComponent.IsPushed
		&& Actor.ActionGate?.IsStaggerPending != true && !IsDisoriented && !IsCowering;

	/// <summary>Confused and free to stagger about: it neither attacks nor defends.</summary>
	public bool IsDisoriented => IsOvercomeBy(ActorState.Confused);

	/// <summary>Frightened (<see cref="ActorState.Cowering"/>): it stands where it is and neither attacks nor defends.</summary>
	public bool IsCowering => IsOvercomeBy(ActorState.Cowering);

	/// <summary>
	/// Whether <paramref name="state"/> rules what the monster does now. Arriving, waking, dying, lying in ambush, held or
	/// reeling, and an uninterruptible attack, run on first.
	/// </summary>
	private bool IsOvercomeBy(ActorState state) => _context != null && AIEnabled && !IsDead && CurrentAction is EnemyAction.None or EnemyAction.Acting
		&& Actor.BuffController?.HasState(state) == true && Actor.AmbushComponent is not { IsDormant: true }
		&& Actor.ActionGate is not ({ Disabled: true } or { IsStatusLocked: true } or { IsStaggered: true } or { IsUnstoppable: true });

	/// <summary>Breaks off whatever it was doing.</summary>
	private void DropActivity()
	{
		if (CurrentAction == EnemyAction.Acting) SetAction(EnemyAction.None);
		if (Actor.ActionGate?.IsBusy == true) Actor.ActionGate.CancelCurrent(ActionInterruptReason.Invalidated);
		_navigation.ResetStuckTracking();
	}

	/// <summary>One confused step: drops whatever it was doing and staggers on, keeping to floor its body fits on.</summary>
	private void Stumble(double delta)
	{
		DropActivity();
		Vector3 heading = _stumble.Advance(MovementComponent.LookAtDirection, delta);
		if (_navigation.IsAvailable && !_navigation.HasClearDash(heading, StumbleLookAhead))
		{
			_stumble.TurnAway();
			MovementComponent.Stop();
			return;
		}
		MovementComponent.SetInputDirection(heading * StumblePace);
	}

	/// <summary>Request one of the monster's weapon attacks now, through the same selection and executors as the AI.</summary>
	public bool TryAttack() => TryRequestAction(MonsterActionFilter.Attacks) == ActorActionRequestResult.Success;

	/// <summary>
	/// Forces a behavior transition through the state machine. Kept as the public entry point used
	/// by the host (e.g. <see cref="OnDie"/>); normal transitions happen inside the states.
	/// </summary>
	public void SetBehavior(EnemyBehaviorState newBehavior)
	{
		_machine?.ChangeState(newBehavior);
	}

	/// <summary>Sets the chase target (delegates to the shared context).</summary>
	public void SetTarget(Node3D target)
	{
		_context?.SetTarget(target);
	}

	/// <summary>
	/// Holds a monster with an entrance of its own in that entrance's opening pose, offstage
	/// (<see cref="EnemyBase.IsOffstage"/>) until the entrance has played.
	/// </summary>
	public void AwaitEntrance()
	{
		PlayEntrance();
		IsAwaitingEntrance = true;
		Actor.IsOffstage = true;
	}

	/// <summary>Cuts an entrance short: the monster stands where it would have ended.</summary>
	public void FinishEntrance()
	{
		if (CurrentAction == EnemyAction.Spawning) SetAction(EnemyAction.None);
	}

	/// <summary>Play a live arrival after placement. Floor reconstruction and disguised ambushes stay in their authored poses.</summary>
	public void PlayEntrance(int index = 0)
	{
		if (_context == null || IsDead || Actor.AmbushComponent is { IsDormant: true }) return;
		if (IsAwaitingEntrance)
		{
			IsAwaitingEntrance = false; // Already in its opening pose.
			return;
		}
		if (SpawnAnimation is not { IsAvailable: true })
		{
			var entrance = CreateEntrance();
			if (entrance == null) return;
			SpawnAnimation = entrance;
			Actor.AddChild(SpawnAnimation);
		}
		else if (CurrentAction == EnemyAction.Spawning) return; // Authored entrance started in _Ready.
		SpawnAnimation.BatchIndex = index;
		SetAction(EnemyAction.Spawning);
		SpawnAnimation.Begin();
	}

	/// <summary>Gives a monster that is not in the tree yet <paramref name="birth"/> as its entrance.</summary>
	public void UseEntrance(BirthSpawnComponent birth)
	{
		birth.Model = Rig;
		Actor.AddChild(birth);
		SpawnAnimation = birth;
	}

	/// <summary>Every monster scene adds its rig as Pivot/Model. Pivot itself carries hit recoil and jolts.</summary>
	private Node3D Rig => Actor.GetNodeOrNull<Node3D>("Pivot/Model");

	/// <summary>Use the navigation layer and body dimensions so new monsters inherit an entrance without extra scene wiring.</summary>
	private SpawnAnimationComponent CreateEntrance()
	{
		var model = Rig;
		if (model == null)
		{
			GD.PushError($"{Actor.Name}: an entrance needs the monster's rig at Pivot/Model.");
			return null;
		}
		if (_navigation.Layer is NavigationLayer.Air or NavigationLayer.Phasing)
			return new DescentSpawnComponent
			{
				Model = model, Surface = SpawnSurface, Fade = SpawnFade,
				MaterializeInPlace = _navigation.Layer == NavigationLayer.Phasing,
			};

		var ground = GroundEntrance.Instantiate<GroundSpawnComponent>();
		ground.Model = model;
		if (GroundSpawnComponent.HasSpawnClip(Locomotion)) ground.Animation = Locomotion;
		ground.Scale = Vector3.One * Mathf.Clamp(Actor.BodyRadius * 2, .55f, 2.5f);
		var body = Actor.BodyShape;
		float height = body.Shape switch
		{
			CapsuleShape3D capsule => capsule.Height,
			CylinderShape3D cylinder => cylinder.Height,
			SphereShape3D sphere => sphere.Radius * 2,
			_ => Actor.BodyRadius * 4,
		};
		ground.Depth = body.Position.Y + height * body.Scale.Y * .5f + .35f;
		return ground;
	}

	public void SetAction(EnemyAction newAction)
	{
		if (CurrentAction == newAction) return;
		GameDebug.Ai($"{Actor.Name} is performing {newAction}");
		if (CurrentAction == EnemyAction.Spawning)
		{
			SpawnAnimation?.Finish();
			IsAwaitingEntrance = false;
			Actor.IsOffstage = false;
		}
		CurrentAction = newAction;
		_actionCooldown.Start(_profile.GetActionDuration(newAction));
		if (newAction != EnemyAction.None) MovementComponent.Stop();
		if (newAction == EnemyAction.Acting) return;
		// Leaving an action (finished, hit or dying) ends it and returns its slot; an attack started outside the AI ends too.
		EndRunningAction();
		if (newAction is EnemyAction.None or EnemyAction.Hit or EnemyAction.Dying) _attackController?.CancelAttack();
	}

	private void EndRunningAction()
	{
		var run = _running;
		if (run == null) return;
		_running = null;
		run.Cancel();
		run.ReleaseSlots(Actor);
	}

	public void OnDie()
	{
		ForgetSlots();
		_context?.Tactics.ClearTarget();
		_context?.TacticalSelector?.ClearTarget();
		SetAction(EnemyAction.Dying);
		SetBehavior(EnemyBehaviorState.Dead);
		MovementComponent.Stop();
	}
}