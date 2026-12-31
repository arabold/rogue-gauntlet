using Godot;
using System;

[GlobalClass]
public partial class DodgeComponent : Node, IDefenseEvaluator
{
	[Signal] public delegate void DodgeStartedEventHandler(Vector3 direction);
	[Signal] public delegate void DodgeEndedEventHandler();
	/// <summary>The dodge evaded a contact inside its perfect window; at most once per dodge.</summary>
	[Signal] public delegate void DodgePerfectedEventHandler();

	[Export] public CharacterBody3D Actor { get; set; }
	[Export] public MovementComponent MovementComponent { get; set; }
	[Export] public ActorActionGateComponent ActionGate { get; set; }
	[Export] public DodgeDefinition DodgeDef { get; set; }
	/// <summary>
	/// Share of the definition's distance a dodge covers, in the same travel time and immunity window. The hero's body armor
	/// sets it (<see cref="PlayerStats.DodgeDistanceScale"/>): heavy armor halves the escape, not the protection.
	/// </summary>
	[Export(PropertyHint.Range, "0.1,2,0.05")] public float DistanceScale { get; set; } = 1f;
	[Export] public CombatAnimationComponent AnimationComponent { get; set; }

	private DodgeDefinition _activeDefinition;
	private DodgeDefinition EffectiveDefinition => _activeDefinition ?? DodgeDef;

	public bool IsDodging { get; private set; }
	public float ElapsedTime => _dodgeElapsed;
	public bool IsImmune => IsDodging && EffectiveDefinition != null
		&& _dodgeElapsed >= EffectiveDefinition.ImmunityStart && _dodgeElapsed < EffectiveDefinition.ImmunityEnd;
	public float RecoveryRemaining => IsDodging ? Mathf.Max(0, EffectiveDefinition.TravelDuration + EffectiveDefinition.RecoveryDuration - _dodgeElapsed) : 0;

	/// <summary>Seconds left of the minimum interval between dodges.</summary>
	public float IntervalRemaining { get; private set; }

	/// <summary>Preserve progress as Burden comes and goes, including an in-flight charge refill.</summary>
	public float CooldownScale
	{
		get;
		set
		{
			float ratio = value / field;
			IntervalRemaining *= ratio;
			RechargeRemaining *= ratio;
			field = value;
		}
	} = 1;
	/// <summary>Charges available now; spent charges refill one at a time.</summary>
	public int ChargesRemaining => Mathf.Max(0, (DodgeDef?.MaxCharges ?? 1) - _spentCharges);
	/// <summary>Seconds until the next spent charge refills; zero while every charge is available.</summary>
	public float RechargeRemaining { get; private set; }
	/// <summary>How long one spent charge takes to refill.</summary>
	public float RechargeDuration => (DodgeDef?.ChargeRechargeDuration ?? 0) * CooldownScale;
	/// <summary>Seconds until another dodge may start: the interval, or the next recharge when no charge is left.</summary>
	public float CooldownRemaining => ChargesRemaining > 0 ? IntervalRemaining : Mathf.Max(IntervalRemaining, RechargeRemaining);

	/// <summary>A status refuses every dodge while it lasts: a root holds the actor in place, weakness leaves it too exhausted.</summary>
	public bool IsPrevented => MovementComponent?.IsRooted == true || Actor is IBuffTarget { Buffs.PreventsDash: true };

	private float _dodgeElapsed;
	private int _spentCharges;
	private bool _perfectRefunded;
	private Vector3 _dodgeDirection;
	private Vector3 _dodgeFacing;
	private float _dodgeSpeed;
	private float _steeringWindow;
	private StringName _dodgeClip;
	private ActorActionLease _dodgeLease = ActorActionLease.None;
	// Layers this dodge actually removed from the actor's mask; restored on every exit path.
	private uint _passThroughMask;
	private float _exitElapsed;
	// Shape queries for the exit check, built once per pass-through dodge; only their transforms change.
	private readonly System.Collections.Generic.List<(PhysicsShapeQueryParameters3D Query, Node3D Shape, Aabb Bounds)> _exitQueries = [];
	private readonly System.Collections.Generic.List<PhysicsBody3D> _passThroughBodies = [];
	private const int PassThroughQueryBatchSize = 32;
	private readonly PhysicsIntersectShapeResult3D _passThroughHits = new() { MaxIntersections = PassThroughQueryBatchSize };
	private readonly PhysicsIntersectShapeResult3D _exitHit = new() { MaxIntersections = 1 };
	private readonly Godot.Collections.Array<Rid> _passThroughExclude = [];
	private PhysicsShapeQueryParameters3D _passThroughQuery;

	public override void _Ready()
	{
		ProcessPhysicsPriority = CombatPhysics.Defense;
		SetPhysicsProcess(false);
	}

	public DefenseRequestResult TryDodge(Vector3 direction, float steeringWindow = 0f)
	{
		var result = TryDodgeInternal(direction, steeringWindow);
		if (CombatTrace.Enabled) CombatTrace.Write(this, "defense.request", ("kind", "dodge"), ("result", result.ToString()), ("direction", CombatTrace.Vector(direction)));
		return result;
	}

	private DefenseRequestResult TryDodgeInternal(Vector3 direction, float steeringWindow)
	{
		if (!float.IsFinite(steeringWindow) || steeringWindow < 0)
		{
			return DefenseRequestResult.InvalidDefinition;
		}

		if (DodgeDef == null)
		{
			return DefenseRequestResult.Unavailable;
		}

		if (IsDodging)
		{
			return DefenseRequestResult.Busy;
		}

		if (CooldownRemaining > 0)
		{
			return DefenseRequestResult.Cooldown;
		}

		Vector3 horiz = new(direction.X, 0, direction.Z);
		if (horiz.LengthSquared() < 0.0001f)
		{
			horiz = MovementComponent != null ? MovementComponent.LookAtDirection : (Actor != null ? -Actor.GlobalTransform.Basis.Z : Vector3.Forward);
			horiz.Y = 0;
			if (horiz.LengthSquared() < 0.0001f) horiz = Vector3.Forward;
		}
		_dodgeDirection = horiz.Normalized();

		if (ActionGate == null)
		{
			return DefenseRequestResult.Disabled;
		}

		// A push carries the actor, so it leaves no room to dodge.
		if (Actor is Player { IsDead: true } || Actor is EnemyBase { IsDead: true } || MovementComponent?.IsPushed == true
			|| IsPrevented)
			return DefenseRequestResult.Disabled;
		if (!float.IsFinite(DodgeDef.TravelDuration) || DodgeDef.TravelDuration <= 0 || !float.IsFinite(DodgeDef.Distance) || DodgeDef.Distance < 0
			|| !float.IsFinite(DodgeDef.RecoveryDuration) || DodgeDef.RecoveryDuration < 0 || !float.IsFinite(DodgeDef.CooldownDuration) || DodgeDef.CooldownDuration < 0
			|| !float.IsFinite(DodgeDef.ImmunityStart) || !float.IsFinite(DodgeDef.ImmunityEnd)
			|| DodgeDef.ImmunityStart < 0 || DodgeDef.ImmunityEnd < DodgeDef.ImmunityStart || DodgeDef.ImmunityEnd > DodgeDef.TravelDuration
			|| !float.IsFinite(DodgeDef.PassThroughExitTime) || DodgeDef.PassThroughExitTime < 0
			|| !(DodgeDef.PassThroughExitSpeedScale >= 0 && DodgeDef.PassThroughExitSpeedScale <= 1) || !DodgeDef.HasValidCharges)
			return DefenseRequestResult.InvalidDefinition;
		Vector3 facing = MovementComponent?.LookAtDirection ?? (Actor != null ? -Actor.GlobalTransform.Basis.Z : Vector3.Forward);
		if (AnimationComponent != null && !AnimationComponent.HasClip(ChooseDodgeClip(_dodgeDirection, facing, DodgeDef.AnimationProfile))) return DefenseRequestResult.Unavailable;

		var acquireResult = ActionGate.TryAcquire(
			ActorActionKind.Dodge,
			ActorActionPhase.Active,
			OnActionInterrupted,
			out var newLease);

		if (acquireResult != ActorActionRequestResult.Success)
		{
			return DefenseRequestResult.Busy;
		}

		_activeDefinition = (DodgeDefinition)DodgeDef.Duplicate(true);
		_dodgeLease = newLease;
		IsDodging = true;
		_dodgeElapsed = 0f;
		_dodgeFacing = facing;
		float distance = EffectiveDefinition.Distance * DistanceScale;
		_dodgeSpeed = distance / Mathf.Max(0.01f, EffectiveDefinition.TravelDuration);
		_steeringWindow = Mathf.Min(steeringWindow, EffectiveDefinition.TravelDuration);

		MovementComponent?.SetInputDirection(Vector3.Zero);
		MovementComponent?.SetLocomotionOverride(this, _dodgeDirection, _dodgeSpeed);
		MovementComponent?.SetFixedFacing(this, _dodgeFacing);
		IntervalRemaining = EffectiveDefinition.CooldownDuration * CooldownScale;
		_perfectRefunded = false;
		if (EffectiveDefinition.ChargeRechargeDuration > 0)
		{
			if (_spentCharges == 0) RechargeRemaining = EffectiveDefinition.ChargeRechargeDuration * CooldownScale;
			_spentCharges++;
		}
		BeginPassThrough();

		SetPhysicsProcess(true);
		PlayDodgeAnimation();
		if (CombatTrace.Enabled) CombatTrace.Write(this, "defense.started", ("kind", "dodge"), ("travel", EffectiveDefinition.TravelDuration),
			("recovery", EffectiveDefinition.RecoveryDuration), ("distance", distance),
			("immunity_start", EffectiveDefinition.ImmunityStart), ("immunity_end", EffectiveDefinition.ImmunityEnd),
			("interval", IntervalRemaining), ("charges", ChargesRemaining));
		EmitSignalDodgeStarted(_dodgeDirection);
		return DefenseRequestResult.Success;
	}

	/// <summary>Correct the current travel heading while this accepted dodge is inside its fixed steering window.</summary>
	public bool TryRedirect(Vector3 direction)
	{
		if (!IsDodging || EffectiveDefinition == null || _dodgeElapsed >= _steeringWindow
			|| !GodotObject.IsInstanceValid(Actor) || !GodotObject.IsInstanceValid(MovementComponent)
			|| !GodotObject.IsInstanceValid(ActionGate) || ActionGate.Disabled || ActionGate.IsStatusLocked || ActionGate.IsStaggered
			|| ActionGate.CurrentPhase != ActorActionPhase.Active || !ActionGate.IsLeaseCurrent(_dodgeLease)
			|| Actor is Player { IsDead: true } || Actor is EnemyBase { IsDead: true }
			|| MovementComponent.IsPushed || !MovementComponent.HasOverrideVelocity
			|| (AnimationComponent != null && !GodotObject.IsInstanceValid(AnimationComponent))
				|| !direction.TryNormalizeHorizontal(out Vector3 nextDirection))
			return false;

		if (_dodgeDirection.DistanceSquaredTo(nextDirection) < 0.000001f) return false;

		StringName nextClip = ChooseDodgeClip(nextDirection, _dodgeFacing, EffectiveDefinition.AnimationProfile);
		if (AnimationComponent != null)
		{
			if (!AnimationComponent.HasClip(nextClip)) return false;
			if (nextClip != _dodgeClip)
			{
				if (!AnimationComponent.BeginPose(this, nextClip)) return false;
				AnimationComponent.SamplePose(this,
					_dodgeElapsed / EffectiveDefinition.TravelDuration * AnimationComponent.PoseLength(this));
				_dodgeClip = nextClip;
			}
		}

		Vector3 previousDirection = _dodgeDirection;
		_dodgeDirection = nextDirection;
		MovementComponent.SetLocomotionOverride(this, _dodgeDirection, _dodgeSpeed);
		if (CombatTrace.Enabled) CombatTrace.Write(this, "defense.redirected", ("kind", "dodge"),
			("previous_direction", CombatTrace.Vector(previousDirection)), ("direction", CombatTrace.Vector(_dodgeDirection)), ("elapsed", _dodgeElapsed));
		return true;
	}

	/// <summary>Close the per-execution steering window when its input owner loses focus or control.</summary>
	public void LockDirection() => _steeringWindow = 0f;

	public void Cancel(ActionInterruptReason reason)
	{
		if (!IsDodging) return;
		IsDodging = false;
		LockDirection();
		_dodgeClip = "";
		EndPassThrough();
		MovementComponent?.ClearLocomotionOverride(this);
		if (ActionGate?.IsLeaseCurrent(_dodgeLease) == true) ActionGate.CancelCurrent(reason);
		_dodgeLease = ActorActionLease.None;
		StopDodgeAnimation();
		EmitSignalDodgeEnded();
		if (!IsTimerRunning) SetPhysicsProcess(false);
	}

	/// <summary>
	/// Immunity avoids contacts that declare <see cref="AttackDefenseTraits.Dodgeable"/>: strikes and projectiles. Area
	/// contacts (a slam's wave, an explosion, a field), hazards and the environment never declare it, so only leaving
	/// them avoids them.
	/// </summary>
	public bool TryEvaluate(in DamageContext contact, out DefenseEvaluation evaluation)
	{
		if ((contact.DefenseTraits & AttackDefenseTraits.Dodgeable) != 0
			&& IsDodging && DodgeDef != null
			&& _dodgeElapsed >= EffectiveDefinition.ImmunityStart
			&& _dodgeElapsed < EffectiveDefinition.ImmunityEnd)
		{
			RefundPerfectDodge();
			evaluation = new DefenseEvaluation(DamageOutcome.Dodged, 0f, ConsumesParry: false, SuppressHitStun: true);
			return true;
		}

		evaluation = default;
		return false;
	}

	public override void _PhysicsProcess(double delta)
	{
		float dt = (float)delta;

		IntervalRemaining = Mathf.Max(0, IntervalRemaining - dt);
		UpdateRecharge(dt);

		if (IsDodging)
		{
			float previous = _dodgeElapsed;
			_dodgeElapsed += dt;
			bool travelEnded = previous >= EffectiveDefinition.TravelDuration;
			AnimationComponent?.SamplePose(this, ActionGate?.CurrentPhase == ActorActionPhase.Recovery
				? _dodgeElapsed - EffectiveDefinition.TravelDuration
				: _dodgeElapsed / EffectiveDefinition.TravelDuration * AnimationComponent.PoseLength(this));
			// Ending inside a pass-through body keeps the dodge moving out, without immunity, before collision returns.
			bool exiting = travelEnded && UpdatePassThroughExit(dt);
			if (!travelEnded)
			{
				if (MovementComponent?.HasOverrideVelocity == true && dt > 0)
					MovementComponent.SetLocomotionOverride(this, _dodgeDirection,
						_dodgeSpeed * Mathf.Min(1, (EffectiveDefinition.TravelDuration - previous) / dt));
			}
			else if (!exiting) MovementComponent?.ClearLocomotionOverride(this);
			UpdatePassThroughBodies(dt);
			// Fresh steering may queue the next turn, but a sidestep keeps its starting orientation through recovery.
			MovementComponent?.SetFixedFacing(this, _dodgeFacing);

			if (_dodgeElapsed >= EffectiveDefinition.TravelDuration && ActionGate?.CurrentPhase == ActorActionPhase.Active)
			{
				if (EffectiveDefinition.RecoveryDuration > 0)
				{
					ActionGate?.ReportPhase(_dodgeLease, ActorActionPhase.Recovery);
					PlayDodgeExitAnimation(0.08f);
				}
				else if (travelEnded && !exiting)
				{
					FinishDodge();
				}
			}

			float totalDodgeTime = EffectiveDefinition.TravelDuration + EffectiveDefinition.RecoveryDuration;
			if (_dodgeElapsed >= totalDodgeTime && !exiting && (EffectiveDefinition.RecoveryDuration > 0 || travelEnded))
			{
				FinishDodge();
			}
		}

		if (!IsDodging && !IsTimerRunning)
		{
			SetPhysicsProcess(false);
		}
	}

	private bool IsTimerRunning => IntervalRemaining > 0 || _spentCharges > 0;

	/// <summary>Refill spent charges one at a time; a removed recharge duration refills them at once.</summary>
	private void UpdateRecharge(float dt)
	{
		float duration = RechargeDuration;
		_spentCharges = Mathf.Min(_spentCharges, DodgeDef?.MaxCharges ?? 0);
		if (_spentCharges == 0 || !(duration > 0)) { _spentCharges = 0; RechargeRemaining = 0; return; }
		RechargeRemaining -= dt;
		if (RechargeRemaining > 0) return;
		_spentCharges--;
		RechargeRemaining = _spentCharges > 0 ? RechargeRemaining + duration : 0;
	}

	/// <summary>Return the charge this dodge spent when it evades a contact inside the perfect window.</summary>
	private void RefundPerfectDodge()
	{
		if (_perfectRefunded || _dodgeElapsed > EffectiveDefinition.PerfectWindow || EffectiveDefinition.PerfectWindow <= 0) return;
		_perfectRefunded = true;
		if (_spentCharges > 0 && --_spentCharges == 0) RechargeRemaining = 0;
		if (CombatTrace.Enabled) CombatTrace.Write(this, "defense.perfect_dodge", ("elapsed", _dodgeElapsed), ("charges", ChargesRemaining));
		EmitSignalDodgePerfected();
	}

	private void FinishDodge()
	{
		if (!IsDodging) return;
		IsDodging = false;
		LockDirection();
		_dodgeClip = "";
		EndPassThrough();
		MovementComponent?.ClearLocomotionOverride(this);
		if (ActionGate != null && ActionGate.IsLeaseCurrent(_dodgeLease))
		{
			ActionGate.Release(_dodgeLease);
		}
		_dodgeLease = ActorActionLease.None;

		RestoreTreePlayback();
		EmitSignalDodgeEnded();
	}

	private void OnActionInterrupted(ActionInterruptReason reason)
	{
		if (!IsDodging) return;
		IsDodging = false;
		LockDirection();
		_dodgeClip = "";
		EndPassThrough();
		MovementComponent?.ClearLocomotionOverride(this);
		_dodgeLease = ActorActionLease.None;
		StopDodgeAnimation();
		EmitSignalDodgeEnded();
	}

	private void BeginPassThrough()
	{
		_exitElapsed = 0;
		_exitQueries.Clear();
		_passThroughMask = Actor != null ? Actor.CollisionMask & EffectiveDefinition.PassThroughLayers : 0;
		if (_passThroughMask == 0) return;
		Actor.CollisionMask &= ~_passThroughMask;
		var exclude = new Godot.Collections.Array<Rid> { Actor.GetRid() };
		_passThroughExclude.Clear();
		_passThroughExclude.Add(Actor.GetRid());
		// Existing exceptions belong to their original owner and must survive this dodge.
		foreach (var body in Actor.GetCollisionExceptions())
			if (GodotObject.IsInstanceValid(body)) _passThroughExclude.Add(body.GetRid());
		_passThroughQuery = new PhysicsShapeQueryParameters3D
		{
			Shape = new BoxShape3D(), CollisionMask = _passThroughMask, Exclude = _passThroughExclude
		};
		foreach (uint owner in Actor.GetShapeOwners())
		{
			if (Actor.IsShapeOwnerDisabled(owner) || Actor.ShapeOwnerGetOwner(owner) is not Node3D shapeNode) continue;
			for (int i = 0; i < Actor.ShapeOwnerGetShapeCount(owner); i++)
			{
				var shape = Actor.ShapeOwnerGetShape(owner, i);
				_exitQueries.Add((new PhysicsShapeQueryParameters3D
				{
					Shape = shape, CollisionMask = _passThroughMask, Exclude = exclude
				}, shapeNode, shape.GetDebugMesh().GetAabb()));
			}
		}
	}

	/// <summary>Ignore bodies along this step in both directions, preventing their MoveAndSlide recovery from pushing them away.</summary>
	private void UpdatePassThroughBodies(float dt)
	{
		if (_passThroughMask == 0 || !GodotObject.IsInstanceValid(Actor) || !Actor.IsInsideTree()) return;
		var space = Actor.GetWorld3D().DirectSpaceState;
		Vector3 motion = _dodgeDirection * (_dodgeSpeed * dt);
		motion.Y = (MovementComponent?.Velocity.Y ?? 0) * dt;
		foreach (var (_, shape, localBounds) in _exitQueries)
		{
			// A swept bounding box includes slowed travel and wall slides as well as the intended endpoint.
			Aabb bounds = shape.GlobalTransform * localBounds;
			bounds = bounds.Merge(new Aabb(bounds.Position + motion, bounds.Size)).Grow(Actor.SafeMargin);
			((BoxShape3D)_passThroughQuery.Shape).Size = bounds.Size;
			_passThroughQuery.Transform = new Transform3D(Basis.Identity, bounds.GetCenter());
			// Page results so dense crowds exceed the query limit without one native query per body.
			while (true)
			{
				if (!space.IntersectShapeInto(_passThroughQuery, _passThroughHits)) break;
				int count = _passThroughHits.GetIntersectionCount();
				bool progressed = false;
				for (int i = 0; i < count; i++)
				{
					if (_passThroughHits.GetCollider(i) is not PhysicsBody3D body) continue;
					Rid rid = body.GetRid();
					if (_passThroughExclude.Contains(rid)) continue;
					Actor.AddCollisionExceptionWith(body);
					_passThroughBodies.Add(body);
					_passThroughExclude.Add(rid);
					progressed = true;
				}
				_passThroughQuery.Exclude = _passThroughExclude;
				if (count < PassThroughQueryBatchSize || !progressed) break;
			}
		}
	}

	private void EndPassThrough()
	{
		if (_passThroughMask == 0) return;
		if (GodotObject.IsInstanceValid(Actor))
		{
			Actor.CollisionMask |= _passThroughMask;
			foreach (var body in _passThroughBodies)
				if (GodotObject.IsInstanceValid(body)) Actor.RemoveCollisionExceptionWith(body);
		}
		_passThroughBodies.Clear();
		_passThroughExclude.Clear();
		_passThroughQuery = null;
		_exitQueries.Clear();
		_passThroughMask = 0;
	}

	/// <summary>True while the actor still overlaps a pass-through body and may keep pushing out.</summary>
	private bool UpdatePassThroughExit(float dt)
	{
		if (_passThroughMask == 0) return false;
		if (_exitElapsed < EffectiveDefinition.PassThroughExitTime && OverlapsPassThroughBody())
		{
			_exitElapsed += dt;
			MovementComponent?.SetLocomotionOverride(this, _dodgeDirection, _dodgeSpeed * EffectiveDefinition.PassThroughExitSpeedScale);
			return true;
		}
		if (CombatTrace.Enabled && _exitElapsed > 0) CombatTrace.Write(this, "defense.pass_through_exit", ("elapsed", _exitElapsed));
		EndPassThrough();
		return false;
	}

	private bool OverlapsPassThroughBody()
	{
		if (!GodotObject.IsInstanceValid(Actor) || !Actor.IsInsideTree()) return false;
		var space = Actor.GetWorld3D().DirectSpaceState;
		foreach (var (query, shape, _) in _exitQueries)
		{
			query.Transform = shape.GlobalTransform;
			if (space.IntersectShapeInto(query, _exitHit)) return true;
		}
		return false;
	}

	/// <summary>Restore saved charge and interval timers; values are clamped to the current definition.</summary>
	public void RestoreCharges(int chargesRemaining, float rechargeRemaining, float intervalRemaining)
	{
		int max = DodgeDef?.MaxCharges ?? 1;
		_spentCharges = DodgeDef?.ChargeRechargeDuration > 0 ? Mathf.Clamp(max - chargesRemaining, 0, max) : 0;
		RechargeRemaining = _spentCharges > 0 ? Mathf.Clamp(rechargeRemaining, 0, DodgeDef.ChargeRechargeDuration * CooldownScale) : 0;
		IntervalRemaining = Mathf.Clamp(intervalRemaining, 0, (DodgeDef?.CooldownDuration ?? 0) * CooldownScale);
		if (IsTimerRunning) SetPhysicsProcess(true);
	}

	private void PlayDodgeAnimation()
	{
		_dodgeClip = ChooseDodgeClip(_dodgeDirection, _dodgeFacing, EffectiveDefinition.AnimationProfile);
		AnimationComponent?.BeginPose(this, _dodgeClip, 0.08f);
	}
	private void PlayDodgeExitAnimation(float duration) => AnimationComponent?.BeginPose(this, EffectiveDefinition.AnimationProfile?.RecoveryClip ?? "", duration, true);
	private void StopDodgeAnimation() => AnimationComponent?.EndPose(this);
	private void RestoreTreePlayback() => AnimationComponent?.EndPose(this);
	private static StringName ChooseDodgeClip(Vector3 direction, Vector3 forward, DefenseAnimationProfile profile)
	{
		if (profile == null) return "";
		forward.Y = 0;
		if (forward.LengthSquared() < 0.0001f) forward = Vector3.Forward;
		forward = forward.Normalized();
		Vector3 right = forward.Cross(Vector3.Up);
		float fwd = direction.Dot(forward), side = direction.Dot(right);
		return Mathf.Abs(fwd) >= Mathf.Abs(side)
			? (fwd >= 0 ? profile.DodgeForwardClip : profile.DodgeBackwardClip)
			: (side >= 0 ? profile.DodgeRightClip : profile.DodgeLeftClip);
	}

	public override void _ExitTree()
	{
		Cancel(ActionInterruptReason.Invalidated);
		Actor?.GetNodeOrNull<HurtBoxComponent>("HurtBoxComponent")?.UnregisterDefenseEvaluator(this);
		MovementComponent?.ClearLocomotionOverride(this);
	}
}