using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// Shared blackboard and service references handed to every <see cref="IEnemyState"/>. It owns the
/// data that has to outlive a single state - the current target, the last position it was seen at,
/// and the roam anchor - plus the throttle timers and the small query helpers states use to talk to
/// the perception and navigation components.
/// </summary>
/// <remarks>
/// States read and mutate this context; the host <see cref="EnemyBehaviorComponent"/> ticks the
/// throttle timers each physics frame and bridges the timed-action layer through
/// <see cref="RequestAction"/> so states never poke <c>CurrentAction</c> directly. Detection
/// and locomotion themselves live in the perception/navigation components - this only coordinates
/// them; see docs/level-design.md for the authoritative behavior description.
/// </remarks>
public sealed class EnemyContext
{
	// How often a target-less enemy re-scans its surroundings for a player to chase.
	private const float TargetScanInterval = 0.2f;
	// How often the reachability of the current target is re-checked against its chase field.
	private const float TargetReachabilityCheckInterval = 0.35f;
	// How often a monster on a ring goal (waiting for an attack slot, flanking) recomputes its ring point.
	private const float RingRefreshInterval = 0.3f;
	/// <summary>Shortest dart a hovering flyer makes around its target: twice the distance a route counts as arrived.</summary>
	private const float HoverMinimumDart = 1f;

	private static readonly StringName EnemyGroup = "enemy";

	/// <summary>The monster this context decides for; its required components are validated at spawn.</summary>
	public EnemyBase Actor { get; }
	public MovementComponent Movement { get; }
	public PerceptionComponent Perception { get; }
	public NavigationComponent Navigation { get; }
	public EnemyBehaviorProfile Profile { get; }
	public EnemyCombatProfile CombatProfile => Profile.Combat;
	public EnemyTacticsState Tactics { get; } = new();
	public EnemyTacticalSelector TacticalSelector { get; }
	/// <summary>This actor's flank episodes, when its combat profile flanks (<see cref="EnemyCombatProfile.Flank"/>).</summary>
	public FlankRuntime Flanking { get; }
	/// <summary>Cooldowns, condition memory and the per-frame evaluation of this actor's actions.</summary>
	public MonsterActionRuntime Actions { get; }
	private EnemyTacticalDecision? _lastDecision;
	public string TacticalDecisionReason => _lastDecision?.Reason ?? "inactive";
	public double Delta { get; private set; }
	private Cooldown _ringRefresh;
	private Vector3 _ringPoint;
	private bool _hasRingPoint;
	private EnemyMovementGoal _ringGoal;
	private ulong _sightFrame = ulong.MaxValue;
	private Node3D _sightTarget;
	private bool _sightResult;
	private ulong _queryFrame = ulong.MaxValue;
	private readonly Dictionary<Node3D, bool> _sight = [];
	private readonly List<Node3D> _allies = [];
	private bool _alliesCollected;
	public float HorizontalTargetDistance
	{
		get
		{
			if (Target == null) return float.PositiveInfinity;
			var offset = Target.GlobalPosition - Actor.GlobalPosition;
			offset.Y = 0;
			return offset.Length();
		}
	}

	/// <summary>
	/// Whether the running tactics approach a target they have not reached: beyond the distance the strategy wants or the
	/// primary action's reach. Only then may a <see cref="MonsterPursuitAction"/> close the gap.
	/// </summary>
	public bool IsPursuing { get; private set; }
	/// <summary>How long this approach has lasted, and how long the target has been out of sight during the chase.</summary>
	public float SecondsPursuing { get; private set; }
	public float SecondsWithoutSight { get; private set; }
	/// <summary>Factor on the delays before a pursuit, drawn anew after each one so a pack does not dash as one.</summary>
	public float PursuitPatience { get; private set; } = 1;

	/// <summary>Start timing the chase afresh, for a new target or after a pursuit.</summary>
	public void ResetPursuit()
	{
		SecondsPursuing = SecondsWithoutSight = 0;
		PursuitPatience = RandomRange(.6f, 1.6f);
	}

	private void TrackPursuit(bool approaching)
	{
		IsPursuing = approaching;
		SecondsPursuing = approaching ? SecondsPursuing + (float)Delta : 0;
		SecondsWithoutSight = Target == null || HasLineOfSightToTarget() ? 0 : SecondsWithoutSight + (float)Delta;
	}

	/// <summary>Bridge to the host's action layer, so states never poke <c>CurrentAction</c> directly.</summary>
	public Action<MonsterActionFilter> RequestAction { get; }

	/// <summary>Attack slots of the current target; null when the target lets every attacker strike.</summary>
	public AttackSlotsComponent TargetSlots => (Target as IAttackSlotHost)?.AttackSlots;

	/// <summary>The actor's latched health phase; 0 without a <see cref="HealthPhaseComponent"/>.</summary>
	public int Phase => Actor.HealthPhases?.CurrentPhase ?? 0;

	/// <summary>Whether this actor can reserve a turn of <paramref name="kind"/> against its target now.</summary>
	public bool CanTakeSlot(AttackSlotKind kind) => TargetSlots?.CanReserve(Actor, kind) != false;

	/// <summary>
	/// Reserve a turn of <paramref name="kind"/>; a null kind or a target without slots needs none. The caller releases
	/// the returned slots (without yielding) if its start fails afterwards.
	/// </summary>
	public bool TryReserveSlot(AttackSlotKind? kind, out AttackSlotsComponent slots)
	{
		slots = kind != null ? TargetSlots : null;
		if (slots == null) return true;
		if (slots.TryReserve(Actor, kind.Value)) return true;
		slots = null;
		return false;
	}

	/// <summary>Tell stateful tactics an attack was committed; rejected requests never reach them.</summary>
	public void NotifyAttackAccepted(AttackIdentity identity)
	{
		TacticalSelector?.AttackAccepted(identity);
		CombatProfile?.MovementStrategy?.AttackAccepted(this, identity);
	}

	/// <summary>The player currently being chased, or null when the enemy has no target.</summary>
	private Node3D _target;
	public Node3D Target
	{
		get => _target;
		set
		{
			if (_target != value)
			{
				Tactics.ClearTarget();
				TacticalSelector?.ClearTarget();
				Flanking?.Reset();
				Actions.ClearTargetMemory();
				ResetPursuit();
				_lastDecision = null;
				_hasRingPoint = false;
			}
			_target = value;
		}
	}

	/// <summary>Fellow living monsters in the scene, this actor included; collected once per physics frame.</summary>
	public IReadOnlyList<Node3D> Allies
	{
		get
		{
			BeginQueryFrame();
			if (_alliesCollected) return _allies;
			_alliesCollected = true;
			foreach (Node node in Actor.GetTree().GetNodesInGroup(EnemyGroup))
				if (node is EnemyBase ally && !ally.IsDead && ally.IsInsideTree() && ally.IsPossessed == Actor.IsPossessed) _allies.Add(ally);
			return _allies;
		}
	}

	/// <summary>Unobstructed sight to any node, raycast at most once per node per physics frame.</summary>
	public bool CanSee(Node3D target)
	{
		if (!GodotObject.IsInstanceValid(target) || !target.IsInsideTree()) return false;
		if (ReferenceEquals(target, Target)) return HasLineOfSightToTarget();
		BeginQueryFrame();
		if (_sight.TryGetValue(target, out bool visible)) return visible;
		visible = WorldSight.IsClear(Actor.GetWorld3D(), Actor.GlobalPosition + Vector3.Up, target.GlobalPosition + Vector3.Up);
		_sight[target] = visible;
		return visible;
	}

	private void BeginQueryFrame()
	{
		ulong frame = Engine.GetPhysicsFrames();
		if (frame == _queryFrame) return;
		_queryFrame = frame;
		_sight.Clear();
		_allies.Clear();
		_alliesCollected = false;
	}

	/// <summary>
	/// Where the target was last known to be. Written while chasing (in sight) and read by Searching
	/// as the place to investigate after contact is lost.
	/// </summary>
	public Vector3 LastKnownTargetPosition { get; set; }

	/// <summary>The position the enemy roams around while patrolling (its spawn point).</summary>
	public Vector3 HomePosition { get; }

	private Cooldown _scanCooldown;
	private Cooldown _reachabilityCooldown;
	private bool _lastReachable = true;

	public EnemyContext(
		EnemyBase actor,
		MovementComponent movement,
		PerceptionComponent perception,
		NavigationComponent navigation,
		EnemyBehaviorProfile profile,
		Action<MonsterActionFilter> requestAction)
	{
		Actor = actor;
		Movement = movement;
		Perception = perception;
		Navigation = navigation;
		Profile = profile;
		TacticalSelector = profile.Combat?.TacticalStrategy?.CreateRuntime();
		Flanking = profile.Combat?.Flank?.CreateRuntime();
		Actions = new MonsterActionRuntime(this);
		RequestAction = requestAction;
		HomePosition = actor.GlobalPosition;
	}

	/// <summary>Reuses one perception ray result per physics frame for reach, attack and positioning checks.</summary>
	public bool HasLineOfSightToTarget()
	{
		if (Target == null || !GodotObject.IsInstanceValid(Target)) return false;
		ulong frame = Engine.GetPhysicsFrames();
		if (frame != _sightFrame || !ReferenceEquals(Target, _sightTarget))
		{
			_sightFrame = frame;
			_sightTarget = Target;
			_sightResult = Perception.CanSee(Target);
		}
		return _sightResult;
	}

	/// <summary>
	/// Advances the scan/repath/reachability throttle timers. The host calls this every physics
	/// frame, before any action or behavior logic, so the cadence is independent of which state runs.
	/// </summary>
	public void TickThrottles(double delta)
	{
		Delta = delta;
		TacticalSelector?.Tick(delta);
		Actions.Tick(delta);
		_ringRefresh.Tick(delta);
		_scanCooldown.Tick(delta);
		_reachabilityCooldown.Tick(delta);
	}

	/// <summary>Clears the target-scan throttle so an allegiance flip acquires immediately.</summary>
	public void ResetScanCooldown() => _scanCooldown.Start(0);

	/// <summary>
	/// True while <see cref="Target"/> remains valid, living (for enemies), and not on this actor's side: a target that
	/// turns ally (a possessed monster, or one whose possession ends) is dropped, a target without a side is kept.
	/// </summary>
	public bool IsTargetStillHostile() =>
		GodotObject.IsInstanceValid(Target) && Target.IsInsideTree()
		&& !CombatAllegiance.AreAllied(Actor, Target)
		&& (Target is not EnemyBase enemy || !enemy.IsDead);

	/// <summary>True when the enemy has no target and the scan throttle has elapsed.</summary>
	public bool ShouldScanForTarget()
	{
		return Target == null && _scanCooldown.IsReady;
	}

	/// <summary>
	/// Scans for a detectable, reachable hostile target and acquires it. Returns true when a new target was
	/// acquired this call. Detection (vision cone, hearing radius, line-of-sight) lives in
	/// <see cref="PerceptionComponent"/>; this only supplies the reachability gate and
	/// records the sighting. See docs/level-design.md "Enemy Detection (sight &amp; hearing)".
	/// </summary>
	public bool LookForNewTarget()
	{
		_scanCooldown.Start(TargetScanInterval);
		if (Target != null)
		{
			return false;
		}

		// A target is acquired only once its chase field says it can be reached.
		Node3D target = Perception.FindVisibleTarget(candidate => CanReachTarget(candidate, whenUnknown: false));
		if (target == null)
		{
			return false;
		}

		GameDebug.Ai($"{Actor.Name} has spotted {target.Name}");
		SetTarget(target);
		AlertAllies(target);
		return true;
	}

	/// <summary>
	/// Unaware allies this monster can see within its profile's <see cref="EnemyBehaviorProfile.AlertRadius"/> turn on
	/// <paramref name="target"/> too. They take it as noticed, not spotted, so the alert goes no further.
	/// </summary>
	private void AlertAllies(Node3D target)
	{
		float radius = Profile.AlertRadius;
		if (radius <= 0) return;
		foreach (var ally in Allies)
			if (ally != Actor && ally is EnemyBase { EnemyBehaviorComponent: { IsUnaware: true } behavior }
				&& ally.GlobalPosition.DistanceTo(Actor.GlobalPosition) <= radius && CanSee(ally))
				behavior.NoticeAttacker(target);
	}

	/// <summary>Sets the chase target and records where it was seen.</summary>
	public void SetTarget(Node3D target)
	{
		if (Target != target)
		{
			GameDebug.Ai($"{Actor.Name} is now targeting {target.Name}");
			Target = target;
		}
		RecordTargetPosition();
	}

	/// <summary>
	/// Whether this body can get at <paramref name="target"/>, as its movement strategy judges (see
	/// <see cref="EnemyMovementStrategy.CanReach"/>) or by an action that crosses what it cannot walk around
	/// (<see cref="MonsterAction.Reaches"/>); <paramref name="whenUnknown"/> while its chase field is still being built.
	/// </summary>
	public bool CanReachTarget(Node3D target, bool whenUnknown) =>
		target != null && ((CombatProfile?.MovementStrategy?.CanReach(this, target, whenUnknown) ?? Navigation.CanReach(target, whenUnknown))
			|| HasActionReaching(target, whenUnknown));

	private bool HasActionReaching(Node3D target, bool whenUnknown)
	{
		if (CombatProfile == null) return false;
		foreach (var action in CombatProfile.Actions)
			if (action?.Reaches(this, target, whenUnknown) == true) return true;
		return false;
	}

	/// <summary>
	/// Throttled reachability check for the current <see cref="Target"/>, caching the last answer so
	/// the field query runs at most once per <see cref="TargetReachabilityCheckInterval"/>. A chase field still being
	/// built does not end the chase.
	/// </summary>
	public bool CanReachCurrentTarget()
	{
		if (!_reachabilityCooldown.IsReady)
		{
			return _lastReachable;
		}

		_reachabilityCooldown.Start(TargetReachabilityCheckInterval);
		_lastReachable = CanReachTarget(Target, whenUnknown: true);
		return _lastReachable;
	}

	/// <summary>
	/// Resets the cached reachability answer to "reachable". Called when a chase ends so the next
	/// chase starts from a clean assumption rather than a stale "unreachable" result.
	/// </summary>
	public void ResetReachabilityCache()
	{
		_lastReachable = true;
	}

	/// <summary>Records the target's current position as last known, for a search after contact is lost.</summary>
	public void RecordTargetPosition()
	{
		if (Target != null) LastKnownTargetPosition = Target.GlobalPosition;
	}

	/// <summary>
	/// The movement strategy's decision, reshaped by the profile's flank; low-health movement temporarily overrides both
	/// after action commitment permits it, and a strategy's preemption (<see cref="EnemyMovementStrategy.Preempt"/>)
	/// overrides all three.
	/// </summary>
	public EnemyMovementIntent EvaluateMovement()
	{
		var strategy = CombatProfile.MovementStrategy;
		if (strategy.Preempt(this) is { } preempted) return preempted;
		var retreat = CombatProfile.RetreatCondition;
		if (retreat != null && Tactics.EvaluateLowHealth(Delta, Actor.HealthComponent.Fraction, Target != null,
			retreat.EnterHealthFraction, retreat.ExitHealthFraction, retreat.MaximumDuration))
			return RetreatOrHold(retreat.DesiredDistance);
		var intent = strategy.Evaluate(this);
		return Flanking?.Apply(this, intent) ?? intent;
	}

	/// <summary>Back away from the target until <paramref name="distance"/> lies between them, then hold there; never attack.</summary>
	public EnemyMovementIntent RetreatOrHold(float distance) => HorizontalTargetDistance < distance
		? new(EnemyMovementGoal.Retreat, false, distance) : new(EnemyMovementGoal.Hold, false);

	/// <summary>
	/// Resolve tactical priorities and navigation, then request an action. Offensive actions are requested only when the
	/// decision allows attacking, so retreating, fleeing and encircling monsters never attack; support actions always may.
	/// </summary>
	public void ExecuteTactics(EnemyMovementIntent? preference = null)
	{
		// Whether the actor could attack instead only matters when a retreat is refused, so evaluate it only then.
		var intent = preference ?? EvaluateMovement();
		var decision = TacticalSelector.Select(intent, HorizontalTargetDistance, intent.Goal == EnemyMovementGoal.Retreat && Actions.CanActNow);
		if (decision.Intent.Goal == EnemyMovementGoal.Retreat && !FollowRetreat())
			decision = TacticalSelector.RetreatBlocked(Actions.CanActNow);
		// An approach that is already in reach (but not yet facing or eligible) holds and turns instead, unless its strategy
		// wants to come closer than that reach.
		float wanted = decision.Intent.DesiredDistance;
		bool approaching = decision.Intent.Goal == EnemyMovementGoal.Approach
			&& (!Actions.IsPrimaryInReach || (wanted > 0 && HorizontalTargetDistance > wanted));
		TrackPursuit(approaching);
		if (approaching)
		{
			RecordTargetPosition();
			FollowTargetPath();
		}
		else if (decision.Intent.Goal is EnemyMovementGoal.Hold or EnemyMovementGoal.Approach) Navigation.Stop();
		bool ring = decision.Intent.Goal is EnemyMovementGoal.Encircle or EnemyMovementGoal.Flank;
		if (ring) FollowRing(decision.Intent);
		else if (decision.Intent.Goal == EnemyMovementGoal.Hover) FollowHover(decision.Intent);
		else _hasRingPoint = false;
		// Every goal but an approach faces the target, limited by the actor's movement turn rate; approaching faces its path,
		// and so does a body that faces its travel while it moves to reposition.
		bool facingTravel = Profile.FacesTravel && Movement.IsMoving && (ring || decision.Intent.Goal == EnemyMovementGoal.Retreat);
		if (!approaching && !facingTravel && Target != null) Movement.FaceDirection(Target.GlobalPosition - Actor.GlobalPosition);
		if (_lastDecision != decision)
		{
			_lastDecision = decision;
			if (CombatTrace.Enabled) CombatTrace.Write(Actor, "ai.tactical_decision", ("goal", decision.Intent.Goal.ToString()),
				("reason", decision.Reason), ("allow_attack", decision.Intent.AllowAttack));
		}
		RequestAction(decision.Intent.AllowAttack ? MonsterActionFilter.All : MonsterActionFilter.SupportOnly);
		IsPursuing = false;
	}

	/// <summary>Chase the target down its shared field. A stall only restarts progress tracking: the field updates as the target moves.</summary>
	private void FollowTargetPath()
	{
		if (Target == null) { Navigation.Stop(); return; }
		Navigation.Chase(Target);
		if (Navigation.IsStuck) Navigation.ResetStuckTracking();
	}

	/// <summary>
	/// The attack slots of the current target and the kind this actor's primary action takes; false without a target,
	/// slots or a slotted primary action, whose actors have no place on the target's ring.
	/// </summary>
	public bool TryGetPrimarySlot(out AttackSlotsComponent slots, out AttackSlotKind kind)
	{
		slots = Target != null ? TargetSlots : null;
		kind = default;
		if (slots == null || Actions.PrimaryOffense?.ReservedSlot is not { } reserved) return false;
		kind = reserved;
		return true;
	}

	/// <summary>
	/// Degrees between this actor's bearing from the target and its ring bearing on an arc of <paramref name="arcDegrees"/>
	/// (<see cref="AttackSlotsComponent.GetRingBearing"/>); 0 for an actor without a place on the ring.
	/// </summary>
	public float RingBearingError(float arcDegrees) => TryGetPrimarySlot(out var slots, out var kind)
		? (Actor.GlobalPosition - Target.GlobalPosition).HorizontalAngleTo(slots.GetRingBearing(Actor, kind, arcDegrees)) : 0;

	/// <summary>
	/// Move toward this actor's point on the target's ring (<paramref name="intent"/>'s radius and arc), facing the target:
	/// at most the intent's orbit step around the target per ring point, since the straight line to a point across the
	/// target runs through it. The point refreshes on a throttle, or at once when the ring goal changes, and moves to the
	/// nearest spot this body fits; without one the actor holds where it is.
	/// </summary>
	private void FollowRing(EnemyMovementIntent intent)
	{
		if (!TryGetPrimarySlot(out var slots, out var kind)) { Navigation.Stop(); return; }
		if (IsPointDue(intent) || !_hasRingPoint)
		{
			Vector3 center = Target.GlobalPosition;
			Vector3 to = slots.GetRingBearing(Actor, kind, intent.Arc);
			Vector3 from = (Actor.GlobalPosition - center).TryNormalizeHorizontal(out var bearing) ? bearing : to;
			float limit = Mathf.DegToRad(intent.OrbitStep);
			float step = Mathf.Clamp(from.SignedAngleTo(to, Vector3.Up), -limit, limit);
			PickPoint(intent, RingRefreshInterval, center + from.Rotated(Vector3.Up, step) * intent.DesiredDistance);
		}
		if (!MoveToPoint()) Navigation.Stop();
	}

	/// <summary>
	/// Dart to a fresh point <paramref name="intent"/>'s distance from the target, swung up to its orbit step either way,
	/// after about its burst or on arrival, facing the target throughout: a flyer never holds still long enough to be
	/// pinned. Shares the ring's point and refresh; without a spot it can reach it holds until the ring's refresh interval
	/// passes, so an unreachable pick does not search a new route every frame.
	/// </summary>
	private void FollowHover(EnemyMovementIntent intent)
	{
		if (Target == null) { Navigation.Stop(); return; }
		if (IsPointDue(intent) || (_hasRingPoint && Navigation.HasArrived))
		{
			float burst = intent.Burst * RandomRange(.7f, 1.3f);
			Vector3 center = Target.GlobalPosition;
			Vector3 from = (Actor.GlobalPosition - center).TryNormalizeHorizontal(out var bearing) ? bearing : Vector3.Forward;
			// Each dart swings at least HoverMinimumDart around the target, so it never lands where the body already is.
			float swing = Mathf.DegToRad(intent.OrbitStep);
			float least = Mathf.Min(swing, HoverMinimumDart / Mathf.Max(intent.DesiredDistance, HoverMinimumDart));
			float turn = RandomRange(least, swing) * (RandomRange(0, 1) < .5f ? -1 : 1);
			PickPoint(intent, burst, center + from.Rotated(Vector3.Up, turn) * intent.DesiredDistance);
		}
		if (MoveToPoint()) return;
		Navigation.Stop();
		if (_hasRingPoint) _ringRefresh.Start(RingRefreshInterval);
		_hasRingPoint = false;
	}

	/// <summary>Whether the point a ring or hover goal moves to is due a fresh pick: on its throttle, or for a new goal.</summary>
	private bool IsPointDue(EnemyMovementIntent intent) => _ringRefresh.IsReady || _ringGoal != intent.Goal;

	/// <summary>
	/// Picks the nearest spot this body fits within the intent's distance of <paramref name="point"/> as the point its
	/// goal moves to, due again after <paramref name="interval"/>; without a spot there is no point.
	/// </summary>
	private void PickPoint(EnemyMovementIntent intent, float interval, Vector3 point)
	{
		_ringRefresh.Start(interval);
		_ringGoal = intent.Goal;
		_hasRingPoint = Navigation.TryFindTraversable(point, intent.DesiredDistance, out _ringPoint);
	}

	/// <summary>Moves toward the picked point; false without one, when no route reaches it, or once the body stalls.</summary>
	private bool MoveToPoint() => _hasRingPoint && Navigation.MoveTo(_ringPoint) && !Navigation.IsStuck;

	/// <summary>Flee the target down its shared field. False when cornered or stalled, which permits an eligible attack.</summary>
	private bool FollowRetreat()
	{
		if (Target == null || !Navigation.Flee(Target)) return false;
		if (!Navigation.IsStuck) return true;
		Navigation.Stop();
		return false;
	}

	private readonly RandomNumberGenerator _patrolRandom = new() { Seed = RunState.DefaultSeed };

	/// <summary>Seeds patrol roaming independently from global random state.</summary>
	public void ConfigurePatrolRandom(ulong seed) => _patrolRandom.Seed = seed;

	/// <summary>Uniform random float in [min, max).</summary>
	public float RandomRange(float min, float max) => _patrolRandom.RandfRange(min, max);
}
