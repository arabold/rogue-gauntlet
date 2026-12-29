using Godot;

/// <summary>
/// A running pursuit (<see cref="MonsterPursuitAction"/>): steers the actor down the chase field at its own speed until it
/// has the target close and in sight. A flight rises in place first and comes down only where the actor may stand; no
/// hit stops it, and whatever ends it early (death, a transformation) still lands the actor.
/// </summary>
public sealed class MonsterPursuitRun(MonsterPursuitAction action, Node3D target, EnemyBase actor) : MonsterActionRun(action, target, null)
{
	/// <summary>
	/// Safety stop for a pursuit whose target keeps running and never comes into sight. One without a distance limit goes on
	/// for as long as it keeps getting nearer, and stops after this long without.
	/// </summary>
	private const float MaximumSeconds = 4;
	private const float BlockedSeconds = .4f;
	/// <summary>A pursuit slower than this share of its speed is held up by something.</summary>
	private const float BlockedSpeedShare = .2f;
	private const int ReadySteps = 4;
	/// <summary>Degrees per second.</summary>
	private const float TurnRate = 600;
	private const float RiseSpeed = 8;
	private const float LandingSearchRadius = 4;
	private const float LandingReach = .3f;
	private const float DropSpeed = 12;

	private enum Stage { Rising, Travelling, Landing, Dropping }

	private ActorActionLease _lease;
	private Stage _stage;
	private bool _ended;
	private int _readySteps;
	private float _elapsed, _travelled, _inSight, _blocked, _sinceNearer;
	private float _nearest = float.PositiveInfinity;
	private float _restHeight, _gravity;
	private Vector3 _lastPosition, _lastFooting, _landing;

	private NavigationComponent Navigation => actor.EnemyBehaviorComponent.Navigation;

	public override bool IsFinished => _ended || !GodotObject.IsInstanceValid(actor) || !actor.ActionGate.IsLeaseCurrent(_lease);

	public void Begin(ActorActionLease lease, EnemyContext context)
	{
		_lease = lease;
		_lastPosition = _lastFooting = actor.GlobalPosition;
		_stage = action.Flies ? Stage.Rising : Stage.Travelling;
		if (action.Flies) TakeOff();
		context.ResetPursuit();
		if (actor.AttackController?.AnimationComponent is { } animation && animation.BeginPose(this, action.Clip, .1)) animation.SamplePose(this, action.ClipTime);
		actor.MovementEffects?.BeginTravel(context.Target.GlobalPosition - actor.GlobalPosition);
		if (action.TravelCue != null) SignalBus.EmitWorldSoundEmitted(action.TravelCue, actor, actor.GlobalPosition);
		if (CombatTrace.Enabled) CombatTrace.Write(actor, "pursuit.started", ("distance", context.HorizontalTargetDistance), ("flies", action.Flies));
	}

	public override void Tick(EnemyContext context, double delta)
	{
		if (IsFinished) return;
		_elapsed += (float)delta;
		float step = actor.GlobalPosition.HorizontalDistanceTo(_lastPosition);
		_travelled += step;
		_lastPosition = actor.GlobalPosition;
		if (action.Flies && Navigation.CanLandAt(actor.GlobalPosition)) _lastFooting = actor.GlobalPosition;
		switch (_stage)
		{
			case Stage.Rising: Rise(context, (float)delta); break;
			case Stage.Travelling: Travel(context, step, (float)delta); break;
			case Stage.Landing: Approach((float)delta); break;
			case Stage.Dropping: Descend((float)delta); break;
		}
	}

	private void Rise(EnemyContext context, float delta)
	{
		float height = _restHeight + ClearanceGrid.AirClearanceHeight + .1f;
		var position = actor.GlobalPosition;
		position.Y = Mathf.MoveToward(position.Y, height, RiseSpeed * delta);
		actor.GlobalPosition = position;
		if (GodotObject.IsInstanceValid(context.Target)) context.Movement.FaceDirection(context.Target.GlobalPosition - position);
		if (Mathf.IsEqualApprox(position.Y, height)) _stage = Stage.Travelling;
	}

	/// <summary>Down fast, so the target it caught up with is still there; the last bit is ordinary falling.</summary>
	private void Descend(float delta)
	{
		var position = actor.GlobalPosition;
		if (!actor.IsOnFloor() && position.Y > _restHeight)
		{
			actor.GlobalPosition = position with { Y = Mathf.MoveToward(position.Y, _restHeight, DropSpeed * delta) };
			return;
		}
		Finish();
	}

	private void Travel(EnemyContext context, float step, float delta)
	{
		if (!context.IsTargetStillHostile() || context.Target is Player { Invisibility.IsInvisible: true }) { Arrive("target_lost"); return; }
		if (context.Movement.IsRooted) { Arrive("rooted"); return; }
		bool sees = context.HasLineOfSightToTarget();
		// A few steps further into an attack's reach, so a target that keeps running does not slip out of it at once.
		// A flyer arrives only where it can touch down; drifting to a landing would lose the target again.
		bool lands = !action.Flies || Navigation.CanLandAt(actor.GlobalPosition);
		_readySteps = sees && lands && context.Actions.HasReady(MonsterActionFilter.Attacks) ? _readySteps + 1 : 0;
		if (_readySteps >= ReadySteps) { Arrive("attack_ready"); return; }
		if (context.HorizontalTargetDistance <= action.StopDistance && sees && lands) { Arrive("reached"); return; }
		// A target round the corner is what a pursuit is for: only the way covered in sight of it counts against the limit.
		if (sees) _inSight += step;
		bool nearer = context.HorizontalTargetDistance < _nearest;
		_nearest = Mathf.Min(_nearest, context.HorizontalTargetDistance);
		_sinceNearer = nearer ? 0 : _sinceNearer + delta;
		bool spent = action.MaximumDistance > 0 ? _elapsed >= MaximumSeconds || _inSight >= action.MaximumDistance : _sinceNearer >= MaximumSeconds;
		if (spent) { Arrive("spent"); return; }
		if (!Navigation.TryChaseHeading(context.Target, out var heading) || IsBlocked(context.Movement, delta)) { Arrive("blocked"); return; }
		Turn(sees ? context.Target.GlobalPosition - actor.GlobalPosition : heading, delta);
		Drive(heading);
	}

	private bool IsBlocked(MovementComponent movement, float delta)
	{
		_blocked = movement.GroundSpeed < action.Speed * BlockedSpeedShare ? _blocked + delta : 0;
		return _blocked >= BlockedSeconds;
	}

	/// <summary>
	/// A heavy monster turns slowly in a fight, too slowly to follow its own dash round a corner: it would arrive with its
	/// back to the target. A pursuit turns it at its own rate, toward the target as soon as it sees it.
	/// </summary>
	private void Turn(Vector3 toward, float delta)
	{
		if (!toward.TryNormalizeHorizontal(out var direction)) return;
		var facing = actor.MovementComponent.LookAtDirection;
		float step = Mathf.DegToRad(TurnRate) * delta;
		actor.MovementComponent.SnapLookAtDirection(facing.Rotated(Vector3.Up, Mathf.Clamp(facing.SignedAngleTo(direction, Vector3.Up), -step, step)));
	}

	/// <summary>The input keeps the run cycle going; the override sets the pace.</summary>
	private void Drive(Vector3 heading)
	{
		actor.MovementComponent.SetInputDirection(heading);
		actor.MovementComponent.SetLocomotionOverride(this, heading, action.Speed);
	}

	/// <summary>A walker is done where it stands; a flyer still has to find ground it may stand on.</summary>
	private void Arrive(string reason)
	{
		if (CombatTrace.Enabled) CombatTrace.Write(actor, "pursuit.ended", ("reason", reason), ("travelled", _travelled), ("seconds", _elapsed));
		if (!action.Flies) { Finish(); return; }
		_landing = LandingSpot();
		_blocked = 0;
		_stage = Stage.Landing;
		Approach(0);
	}

	private void Approach(float delta)
	{
		var to = (_landing - actor.GlobalPosition).Horizontal();
		bool stranded = actor.MovementComponent.IsRooted || (delta > 0 && IsBlocked(actor.MovementComponent, delta));
		if (to.Length() <= LandingReach || Navigation.CanLandAt(actor.GlobalPosition) || stranded)
		{
			SnapToFooting();
			actor.MovementComponent.HaltLocomotion();
			TouchDown();
			_stage = Stage.Dropping;
			return;
		}
		Drive(to.Normalized());
	}

	private Vector3 LandingSpot() => Navigation.TryFindLanding(LandingSearchRadius, out var spot) ? spot : _lastFooting;

	private void TakeOff()
	{
		_restHeight = actor.GlobalPosition.Y;
		_gravity = actor.MovementComponent.Gravity;
		actor.MovementComponent.Gravity = 0;
		Navigation.IsAirborne = true;
		actor.ActionGate.ReportHyperArmor(_lease, true, unstoppable: true);
	}

	/// <summary>Back to walking; its own weight brings the body down. Safe to call twice.</summary>
	private void TouchDown()
	{
		if (Navigation?.IsAirborne != true) return;
		actor.MovementComponent.Gravity = _gravity;
		Navigation.IsAirborne = false;
	}

	private void SnapToFooting()
	{
		if (Navigation.CanLandAt(actor.GlobalPosition)) return;
		var spot = LandingSpot();
		actor.GlobalPosition = spot with { Y = actor.GlobalPosition.Y };
		actor.ResetPhysicsInterpolation();
	}

	private void Finish()
	{
		if (IsFinished) return;
		CleanUp();
		actor.ActionGate.Release(_lease);
	}

	/// <summary>The gate took the actor back: a stagger, a transformation or death ended the pursuit where it was.</summary>
	public void Interrupted(ActionInterruptReason reason)
	{
		if (_ended || !GodotObject.IsInstanceValid(actor)) return;
		if (CombatTrace.Enabled) CombatTrace.Write(actor, "pursuit.interrupted", ("reason", reason.ToString()));
		if (Navigation?.IsAirborne == true && actor.IsInsideTree()) SnapToFooting();
		CleanUp();
	}

	private void CleanUp()
	{
		_ended = true;
		TouchDown();
		actor.MovementComponent.HaltLocomotion();
		actor.AttackController?.AnimationComponent?.EndPose(this);
		actor.MovementEffects?.EndTravel();
	}

	public override void Cancel()
	{
		if (!IsFinished) actor.ActionGate.CancelCurrent(ActionInterruptReason.NewAction);
	}
}
