using Godot;
using System.Collections.Generic;

public partial class Projectile : Node3D, IPooledNode
{

	private const uint WorldLayer = 1 << 0;
	private const uint WallsLayer = 1 << 1;
	private const uint PlayerLayer = 1 << 2;
	private const uint EnemiesLayer = 1 << 3;
	private const uint PropsLayer = 1 << 4;
	private const uint BlockingCollisionMask = WorldLayer | WallsLayer | PropsLayer;
	/// <summary>The share of a burst's particles a shot of full force throws off a wall.</summary>
	private const float SurfaceBurstShare = .85f;
	private const float SurfaceBurstClearance = .1f;

	[Export] public float Speed { get; set; } = 10f;
	[Export] public float Range { get; set; } = 30f;
	[Export] public Vector3 Direction { get; set; } = Vector3.Forward;
	/// <summary>The hit this flight carries, set by <see cref="Initialize"/>: rolled once on direct contact and per splash owner.</summary>
	public AttackStats Hit { get; private set; }
	[Export] public PackedScene ImpactEffectScene { get; set; }
	[Export] public PackedScene ExpireEffectScene { get; set; }
	[Export] public bool SpawnImpactEffectOnExpire { get; set; } = true;
	/// <summary>Optional bursts for a shot that carries an element, or only looks like one, when a wall or prop stops it.</summary>
	[Export] public ElementalImpactProfile ElementalImpacts { get; set; }
	/// <summary>Optional chips and dust a solid shot without an impact effect of its own knocks out of what stops it.</summary>
	[Export] public PackedScene SurfaceChips { get; set; }
	/// <summary>Optional per-cast owner for impacts that must end with their source.</summary>
	public Node EffectRoot { get; set; }
	public DamageElement Element { get; set; }
	/// <summary>The element a magic shot without one looks like when it strikes, so it bursts instead of drawing blood. Its damage stays physical.</summary>
	[Export] public DamageElement MagicLook { get; set; }
	[Export(PropertyHint.Layers3DPhysics)] public uint WorldCollisionMask { get; set; } = BlockingCollisionMask;
	/// <summary>Reach of the splash this flight bursts in on contact, at a wall or at the end of its range; zero has none.</summary>
	[Export] public float ImpactRadius { get; set; } = 0.0f;
	/// <summary>
	/// Share of the hit every other damage owner in the splash takes: the one struck directly takes the full hit, the rest
	/// this much, wherever they stand in it. A burst that strikes no one deals this share to everyone. A lob's landing is
	/// its direct hit on everyone under it.
	/// </summary>
	[Export(PropertyHint.Range, "0,1,0.05")] public float SplashDamageScale { get; set; } = 1f;
	/// <summary>
	/// Depth of the damage lane hanging below the flight line. Only world geometry crossing the flight line blocks a
	/// shot, so it clears low furniture, yet it still hits any actor it passes over, however short. Zero limits contact
	/// to the hitbox.
	/// </summary>
	[Export] public float GroundReach { get; set; } = 1.5f;
	/// <summary>Half-width of the damage lane across the flight direction.</summary>
	[Export] public float GroundReachRadius { get; set; } = 0.25f;
	/// <summary>
	/// Optional ground marker a lobbed flight places where it will land, for its whole flight: a unit-radius ring the
	/// flight scales to <see cref="ImpactRadius"/>. Straight flights leave it hidden.
	/// </summary>
	[Export] public Node3D LandingMarker { get; set; }
	/// <summary>How hard a lobbed flight strikes the floor, as wide as <see cref="ImpactRadius"/>; none for a light or soft one.</summary>
	[Export] public GroundImpact Ground { get; set; }

	private HitBoxComponent _hitBoxComponent;
	/// <summary>Distance flown this launch, for visuals that unfurl behind the shot.</summary>
	protected float DistanceTravelled { get; private set; }
	private AttackIdentity _executionId;
	private AttackIdentity _parentExecution;
	private CombatFeedbackSettings? _feedback;
	private ContactPayload _payload;
	private AttackDefenseTraits _defenseTraits = AttackDefenseTraits.Dodgeable | AttackDefenseTraits.Guardable;
	private AttackDefenseTraits _areaDefenseTraits;
	/// <summary>Optional callback invoked once when the projectile bursts or expires at its impact point.</summary>
	public System.Action<Vector3> OnBurst { get; set; }
	/// <summary>The releasing attack's impact, set by its executor before flight; unset projectiles use the default.</summary>
	public AttackImpact Impact { get; set; } = AttackImpact.Default;
	/// <summary>The releasing attack's <see cref="AttackDefinition.ManaOnHit"/>, set by its executor; 0 on every new flight.</summary>
	public float ManaOnHit { get; set; }
	/// <summary>
	/// The releasing attack's <see cref="AttackDefinition.ProjectilePierceCount"/>, set by its executor; 0 on every new flight:
	/// the flight passes through that many damage owners, striking each once in full, before the next one stops it.
	/// </summary>
	public int PierceCount { get; set; }
	/// <summary>Damage owners a piercing flight has passed through, each struck once.</summary>
	private readonly HashSet<Node> _pierced = [];
	private readonly RandomNumberGenerator _random = new();
	public AttackIdentity ExecutionId => _executionId;
	private static ulong _projectileSequence = 0;
	private Node _attacker;
	/// <summary>What fired it, kept from launch: the attacker can be gone when it lands.</summary>
	private DamageCredit _credit;
	private DamageSourceFlags _attackerFaction = DamageSourceFlags.Environment;
	private bool _hasResolvedHit;
	private bool _restrictedTarget;
	private Node _assignedTarget;
	private float _effectScale = 1f;
	private ProjectileFlight _flight = ProjectileFlight.Straight;
	private Node3D _homingTarget;
	private float _flightTime;
	private float _launchDelay;
	private bool _lobbing;
	private Vector3 _lobOrigin;
	private Vector3 _landing;
	private float _lobDuration;

	/// <summary>Whether this flight still steers toward its captured target.</summary>
	public bool IsHoming => _homingTarget != null;
	/// <summary>Whether the shot can still hit: one that struck stays in the scene a moment longer.</summary>
	public bool IsInFlight => IsPhysicsProcessing();

	/// <summary>Configures a freshly instantiated spell projectile's flight visuals and returns its impact scale.</summary>
	public virtual float ConfigureSpellVisual(int level) => 1f;

	/// <summary>Restricts this flight to one damage owner; null produces a cosmetic-only projectile.</summary>
	public void RestrictToTarget(Node target, float effectScale = 1f)
	{
		_restrictedTarget = true;
		_assignedTarget = target;
		_effectScale = effectScale;
		ImpactRadius = 0;
	}

	/// <summary>
	/// Lets this flight strike whatever it touches first and burst there, and at a wall or the end of its range, in a
	/// splash of <paramref name="impactRadius"/> dealing <paramref name="splashDamageScale"/> of the hit; zero bursts in none.
	/// </summary>
	public void ConfigureSplash(float impactRadius, float splashDamageScale, float effectScale = 1f)
	{
		_restrictedTarget = false;
		_assignedTarget = null;
		_effectScale = effectScale;
		ImpactRadius = impactRadius;
		SplashDamageScale = splashDamageScale;
	}
	private int _returnVersion;
	private uint _damageCollisionMask;
	private float _defaultImpactRadius;
	private float _defaultSplashDamageScale;
	private readonly PhysicsRayQueryParameters3D _worldRayQuery = new()
	{
		CollisionMask = BlockingCollisionMask,
		HitFromInside = false,
	};
	private readonly PhysicsIntersectRayResult3D _worldHit = new();
	private readonly SphereShape3D _impactShape = new();
	private readonly PhysicsShapeQueryParameters3D _impactQuery = new()
	{
		CollideWithBodies = true,
		CollideWithAreas = true,
	};
	private readonly PhysicsIntersectShapeResult3D _impactHits = new() { MaxIntersections = 32 };
	private readonly HashSet<Node> _damagedImpactOwners = [];
	private readonly BoxShape3D _laneShape = new();
	private readonly PhysicsShapeQueryParameters3D _laneQuery = new()
	{
		CollideWithBodies = true,
		CollideWithAreas = true,
	};
	private readonly PhysicsIntersectShapeResult3D _laneHits = new() { MaxIntersections = 8 };

	public Node Attacker => GetValidAttacker();
	public DamageSourceFlags AttackerFaction => _attackerFaction;
	/// <summary>The attack its hits count for: the one that released it, or its own flight if none did.</summary>
	public AttackIdentity AttackId => _parentExecution == default ? _executionId : _parentExecution;

	/// <summary>Stop a source-owned projectile immediately without generating an impact.</summary>
	public void Cancel()
	{
		_lobbing = false;
		HideLandingMarker();
		_hasResolvedHit = true;
		SetPhysicsProcess(false);
		SetHitBoxMonitoring(false, deferred: true);
	}

	public override void _Ready()
	{
		ProcessPhysicsPriority = CombatPhysics.Damage;
		AddToGroup("projectile");
		_defaultImpactRadius = ImpactRadius;
		_defaultSplashDamageScale = SplashDamageScale;
		_impactQuery.Shape = _impactShape;
		_hitBoxComponent = GetNode<HitBoxComponent>("%HitBoxComponent");
		// The hitbox is our own child, so the connection lives as long as we do.
		_hitBoxComponent.HitDetected += OnHitDetected;
		ResetRuntimeState();
	}

	public void OnSpawnedFromPool()
	{
		ResetRuntimeState();
	}

	public void OnDespawnedToPool()
	{
		Hit = default;
		SetPhysicsProcess(false);
		HideLandingMarker();
		_attacker = null;
		_credit = default;
		_homingTarget = null;
		_assignedTarget = null;
		_restrictedTarget = false;
		EffectRoot = null;
		OnBurst = null;
		Element = DamageElement.None;
		_payload = default;
		_parentExecution = default;
		_attackerFaction = DamageSourceFlags.Environment;
		SetHitBoxMonitoring(false, deferred: true);
	}

	public void Initialize(Vector3 origin, Vector3 direction, float speed, float range, AttackStats hit, Node attacker = null, AttackDefenseTraits defenseTraits = AttackDefenseTraits.Dodgeable | AttackDefenseTraits.Guardable, AttackDefenseTraits areaDefenseTraits = AttackDefenseTraits.None, ulong randomSeed = 42, AttackIdentity parentExecution = default, CombatFeedbackSettings? feedback = null, ContactPayload payload = default, float launchDelay = 0, DamageCredit credit = default)
	{
		_parentExecution = parentExecution;
		_feedback = feedback;
		_payload = payload;
		_areaDefenseTraits = areaDefenseTraits;
		_random.Seed = randomSeed;
		_executionId = new AttackIdentity((ulong)GetInstanceId(), ++_projectileSequence);
		_defenseTraits = defenseTraits;
		Direction = direction.Normalized();
		Speed = speed;
		Range = range;
		Hit = hit;
		_attacker = attacker;
		_credit = credit;
		_attackerFaction = HurtBoxComponent.GetDamageSource(attacker);
		DistanceTravelled = 0.0f;
		_hasResolvedHit = false;
		_pierced.Clear();
		ResetFlight();
		if (CombatTrace.Enabled) CombatTrace.Write(this, "projectile.spawned", ("execution", _executionId.Sequence), ("execution_source", _executionId.SourceInstanceId),
			("parent_execution", _parentExecution.Sequence), ("parent_source", _parentExecution.SourceInstanceId), ("owner", CombatTrace.Identity(attacker)),
			("origin", CombatTrace.Vector(origin)), ("direction", CombatTrace.Vector(Direction)), ("speed", speed), ("range", range),
			("traits", defenseTraits.ToString()), ("area_traits", areaDefenseTraits.ToString()), ("seed", randomSeed));
		// Range counts distance flown, so a launch without a direction would hover forever; it is retired instead.
		if (Direction == Vector3.Zero)
		{
			GD.PushWarning($"{Name} was launched without a direction and is retired.");
			CallDeferred(MethodName.ReturnToPoolOrFree);
			return;
		}
		SetPhysicsProcess(true);

		GlobalTransform = new Transform3D(Basis.Identity, origin);
		if (IsInsideTree() && Direction.LengthSquared() > 0)
		{
			LookAt(origin + Direction, GetLookAtUpVector(Direction));
		}
		ResetPhysicsInterpolation();

		// Queued shots belong to the cast immediately so cancellation removes the whole volley.
		_launchDelay = launchDelay;
		if (_launchDelay > 0) Hide();
		if (_hitBoxComponent != null)
		{
			_damageCollisionMask = GetDamageCollisionMask();
			_hitBoxComponent.CollisionMask = _damageCollisionMask;
			SetHitBoxMonitoring(_launchDelay <= 0);
		}
	}

	/// <summary>
	/// Shape the flight started by <see cref="Initialize"/>: its launch ramp, and horizontal homing on
	/// <paramref name="homingTarget"/>. A null target or zero turn rate flies straight. The attack validated the values.
	/// </summary>
	public void ConfigureFlight(in ProjectileFlight flight, Node3D homingTarget)
	{
		_flight = flight;
		_homingTarget = flight.Homes && AttackController.IsLivingTarget(homingTarget) ? homingTarget : null;
		if (flight.Lobs) BeginLob(homingTarget);
	}

	/// <summary>
	/// Aim a lob at the ground where <paramref name="target"/> stands now, or a full range ahead at the attacker's feet
	/// without one; the flight takes as long as a straight shot at <see cref="Speed"/> would. Contact waits for the landing.
	/// </summary>
	private void BeginLob(Node3D target)
	{
		_lobOrigin = GlobalPosition;
		float ground = GetValidAttacker() is Node3D attacker ? attacker.GlobalPosition.Y : GlobalPosition.Y - 1.2f;
		Vector3 landing = AttackController.IsLivingTarget(target) ? target.GlobalPosition : GlobalPosition + Direction * Range;
		Vector3 offset = (landing - _lobOrigin) with { Y = 0 };
		if (offset.Length() > Range) offset = offset.Normalized() * Range;
		_landing = new Vector3(_lobOrigin.X + offset.X, AttackController.IsLivingTarget(target) ? landing.Y : ground, _lobOrigin.Z + offset.Z);
		_lobDuration = Mathf.Max(0.2f, offset.Length() / Mathf.Max(Speed, 0.01f));
		_lobbing = true;
		SetHitBoxMonitoring(false);
		if (GodotObject.IsInstanceValid(LandingMarker))
		{
			LandingMarker.TopLevel = true;
			LandingMarker.GlobalTransform = new Transform3D(Basis.Identity.Scaled(Vector3.One * Mathf.Max(ImpactRadius, 0.1f)), _landing + Vector3.Up * 0.05f);
			LandingMarker.Visible = true;
			LandingMarker.ResetPhysicsInterpolation();
		}
		if (CombatTrace.Enabled) CombatTrace.Write(this, "projectile.lobbed", ("execution", _executionId.Sequence),
			("landing", CombatTrace.Vector(_landing)), ("duration", _lobDuration), ("arc", _flight.ArcHeight));
	}

	/// <summary>Follow the lob's parabola over everything between, turning along it, and land when it is done.</summary>
	private void Lob()
	{
		float progress = Mathf.Min(1, _flightTime / _lobDuration);
		Vector3 previous = GlobalPosition;
		Vector3 position = _lobOrigin.Lerp(_landing, progress) + Vector3.Up * (4 * _flight.ArcHeight * progress * (1 - progress));
		GlobalPosition = position;
		Vector3 velocity = position - previous;
		if (velocity.LengthSquared() > 1e-8f) LookAt(position + velocity, GetLookAtUpVector(velocity));
		if (progress < 1) return;

		_lobbing = false;
		_hasResolvedHit = true;
		SetPhysicsProcess(false);
		HideLandingMarker();
		if (CombatTrace.Enabled) CombatTrace.Write(this, "projectile.landed", ("execution", _executionId.Sequence),
			("position", CombatTrace.Vector(_landing)), ("radius", ImpactRadius));
		ApplyImpactRadiusDamage(landing: true);
		// Upright along the level launch heading: a lob's mark lies flat on the floor it fell to.
		Vector3 heading = (_landing - _lobOrigin) with { Y = 0 };
		if (heading.LengthSquared() > 1e-4f) Direction = heading.Normalized();
		Ground?.Play(this, _landing, ImpactRadius);
		SpawnEffect(ImpactEffectScene);
		CallDeferred(MethodName.ReturnToPoolOrFree);
	}

	private void HideLandingMarker()
	{
		if (!GodotObject.IsInstanceValid(LandingMarker)) return;
		LandingMarker.Visible = false;
		LandingMarker.TopLevel = false;
	}

	public override void _PhysicsProcess(double delta)
	{
		if (_hasResolvedHit) return;

		if (_launchDelay > 0)
		{
			_launchDelay -= (float)delta;
			if (_launchDelay <= 0)
			{
				Show();
				SetHitBoxMonitoring(true);
			}
			return;
		}

		_flightTime += (float)delta;
		if (_lobbing)
		{
			Lob();
			return;
		}
		if (_homingTarget != null) Steer((float)delta);
		Vector3 start = GlobalPosition;
		Vector3 movement = Direction * Speed * LaunchSpeedFactor() * (float)delta;
		Vector3 end = start + movement;
		bool hitWorld = TryHitWorld(start, end, out Vector3 hitPosition, out Vector3 hitNormal);
		Vector3 reached = hitWorld ? hitPosition : end;
		GlobalPosition = reached;

		// Actors under this step's flight line are reached before the wall that ends it.
		SweepGroundReach(start, reached);
		if (_hasResolvedHit) return;

		if (hitWorld)
		{
			if (CombatTrace.Enabled) CombatTrace.Write(this, "projectile.world_impact", ("execution", _executionId.Sequence), ("position", CombatTrace.Vector(hitPosition)), ("radius", ImpactRadius));
			StickThenFree(hitNormal);
			return;
		}

		DistanceTravelled += movement.Length();

		if (DistanceTravelled >= Range)
		{
			if (CombatTrace.Enabled) CombatTrace.Write(this, "projectile.expired", ("execution", _executionId.Sequence));
			GameDebug.Combat("Projectile reached max range");
			if (ImpactRadius > 0) ApplyImpactRadiusDamage();
			NotifyBurst();
			SpawnExpireEffect();
			CallDeferred(MethodName.ReturnToPoolOrFree);
		}
	}

	/// <summary>
	/// After the homing delay, turn horizontally toward the target's current position by at most the turn rate.
	/// A freed or dead target, or one more than 90 degrees off the nose (overshot or dodged past), ends homing for
	/// good, so a missed projectile flies on instead of circling.
	/// </summary>
	private void Steer(float delta)
	{
		if (_flightTime < _flight.HomingDelay) return;
		if (!AttackController.IsLivingTarget(_homingTarget))
		{
			LoseHoming("target_lost");
			return;
		}
		Vector3 toTarget = _homingTarget.GlobalPosition - GlobalPosition;
		toTarget.Y = 0;
		var heading = new Vector3(Direction.X, 0, Direction.Z);
		if (toTarget.LengthSquared() < 0.0001f || heading.LengthSquared() < 0.0001f) return;
		float angle = heading.SignedAngleTo(toTarget, Vector3.Up);
		if (Mathf.Abs(angle) > Mathf.Pi * 0.5f)
		{
			LoseHoming("overshot");
			return;
		}
		float maxTurn = Mathf.DegToRad(_flight.TurnRate) * delta;
		Direction = Direction.Rotated(Vector3.Up, Mathf.Clamp(angle, -maxTurn, maxTurn)).Normalized();
		LookAt(GlobalPosition + Direction, GetLookAtUpVector(Direction));
	}

	private void LoseHoming(string reason)
	{
		_homingTarget = null;
		if (CombatTrace.Enabled) CombatTrace.Write(this, "projectile.homing_lost", ("execution", _executionId.Sequence), ("reason", reason));
	}

	/// <summary>Fraction of full speed during the launch ramp.</summary>
	private float LaunchSpeedFactor() => _flight.RampDuration > 0
		? Mathf.Lerp(_flight.LaunchSpeedScale, 1, Mathf.Min(1, _flightTime / _flight.RampDuration))
		: 1;

	private void ResetFlight()
	{
		if (_launchDelay > 0) Show();
		_launchDelay = 0;
		_lobbing = false;
		HideLandingMarker();
		_flight = ProjectileFlight.Straight;
		_homingTarget = null;
		_flightTime = 0;
	}

	private void OnHitDetected(Node body)
	{
		if (_hasResolvedHit) return;

		GameDebug.Combat($"Projectile hit {body.Name}");
		if (TryGetDamageTarget(body, out Node damageOwner, out IDamageable damageable))
		{
			// A monster's shot passes its own side (a possessed ally's passes the hero's); a trap's stops on anyone.
			if (damageOwner is EnemyBase && CombatAllegiance.AreAllied(GetValidAttacker(), damageOwner)) return;
			if (_restrictedTarget && (!GodotObject.IsInstanceValid(_assignedTarget) || damageOwner != _assignedTarget)) return;
			if (!AttackController.IsLivingTarget(damageOwner)) return;
			if (_pierced.Contains(damageOwner)) return;
			var (damage, critical) = Hit.Roll(_random, out var bonuses);
			if (critical) GameDebug.Combat("Critical hit!");

			if (CombatTrace.Enabled) CombatTrace.Write(this, "projectile.contact", ("execution", _executionId.Sequence), ("target", CombatTrace.Identity(damageOwner)), ("critical", critical), ("raw_damage", damage));
			var context = new DamageContext
			{
				ExecutionId = _executionId,
				Parent = _parentExecution,
				Payment = Hit.Payment,
				SourceNode = this,
				OwnerNode = GetValidAttacker(),
				Credit = _credit,
				Faction = _attackerFaction,
				Amount = damage,
				Random = _random,
				IncomingDirection = Direction,
				DefenseTraits = _defenseTraits,
				DeliveryKind = DamageDeliveryKind.Projectile,
				Element = Element,
				MagicLook = MagicLook,
				Bonuses = bonuses,
				Impact = Impact,
					Critical = critical,
					Feedback = _feedback
			};
			context = _payload.Carry(context);

			if (damageable is ICombatDamageable combatDamageable)
			{
				DamageResolution resolution = combatDamageable.ResolveDamage(in context);
				if (ManaOnHit > 0 && resolution is { Outcome: DamageOutcome.Damaged, Amount: > 0 }
					&& GetValidAttacker() is IManaOwner { Mana: { } mana })
				{
					mana.Restore(ManaOnHit);
				}
			}
			else
			{
				damageable.TakeDamage(damage, Direction, GetValidAttacker(), _attackerFaction);
			}

			// A piercing flight strikes on; walls and props still stop it.
			if (_pierced.Count < PierceCount)
			{
				_pierced.Add(damageOwner);
				if (CombatTrace.Enabled) CombatTrace.Write(this, "projectile.pierced", ("execution", _executionId.Sequence), ("target", CombatTrace.Identity(damageOwner)));
				SpawnEffect(ImpactEffectScene, damageOwner);
				return;
			}

			_hasResolvedHit = true;
			SetPhysicsProcess(false);
			SetHitBoxMonitoring(false, deferred: true);

			ApplyImpactRadiusDamage(damageOwner);
			NotifyBurst();
			SpawnEffect(ImpactEffectScene, damageOwner);
			CallDeferred(MethodName.ReturnToPoolOrFree);
		}
	}

	private bool TryHitWorld(Vector3 start, Vector3 end, out Vector3 hitPosition, out Vector3 hitNormal)
	{
		PhysicsDirectSpaceState3D space = GetWorld3D()?.DirectSpaceState;
		if (space == null)
		{
			hitPosition = default;
			hitNormal = default;
			return false;
		}

		_worldRayQuery.From = start;
		_worldRayQuery.To = end;
		_worldRayQuery.CollisionMask = WorldCollisionMask;
		_worldRayQuery.HitFromInside = false;

		if (!WorldSight.FirstHit(space, _worldRayQuery, _worldHit))
		{
			hitPosition = default;
			hitNormal = default;
			return false;
		}

		hitPosition = _worldHit.Position;
		hitNormal = _worldHit.Normal;
		return true;
	}

	/// <summary>
	/// Resolve contact with actors anywhere in the upright lane below one flight step. The query is world-aligned and
	/// swept, so it holds whatever way the projectile visual is turned and cannot step over a short actor.
	/// </summary>
	private void SweepGroundReach(Vector3 start, Vector3 end)
	{
		if (GroundReach <= 0 || _damageCollisionMask == 0) return;
		PhysicsDirectSpaceState3D space = GetWorld3D()?.DirectSpaceState;
		if (space == null) return;

		Vector3 travel = end - start;
		travel.Y = 0;
		_laneShape.Size = new Vector3(GroundReachRadius * 2, GroundReach, travel.Length() + GroundReachRadius * 2);
		_laneQuery.Shape = _laneShape;
		_laneQuery.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Atan2(travel.X, travel.Z)),
			(start + end) * 0.5f + Vector3.Down * (GroundReach * 0.5f));
		_laneQuery.CollisionMask = _damageCollisionMask;
		space.IntersectShapeInto(_laneQuery, _laneHits);
		for (int i = 0; i < _laneHits.GetIntersectionCount(); i++)
		{
			OnHitDetected(_laneHits.GetCollider(i) as Node);
			if (_hasResolvedHit) return;
		}
	}

	private uint GetDamageCollisionMask() => _attackerFaction switch
	{
		DamageSourceFlags.Player => EnemiesLayer,
		DamageSourceFlags.None => 0,
		_ => PlayerLayer | EnemiesLayer
	};

	private void StickThenFree(Vector3 hitNormal)
	{
		_hasResolvedHit = true;
		SetPhysicsProcess(false);
		SetHitBoxMonitoring(false, deferred: true);

		ApplyImpactRadiusDamage();
		NotifyBurst();
		SpawnSurfaceAlignedEffect(ImpactEffectScene, hitNormal);
		BurstOffSurface(hitNormal);
		int returnVersion = _returnVersion;
		// The tree's timer outlives a projectile freed with its scene (a level change), so it checks the projectile is still there.
		GetTree().CreateTimer(0.3f).Timeout += () =>
		{
			if (IsInstanceValid(this)) ReturnToPoolOrFree(returnVersion);
		};
	}

	/// <summary>
	/// Hit everyone within <see cref="ImpactRadius"/> but <paramref name="excludedDamageOwner"/>, the one struck directly,
	/// with <see cref="SplashDamageScale"/> of the hit; a lob's <paramref name="landing"/> is its one contact, so it hits
	/// everyone under it as the projectile itself: full damage, the shot's own defense traits and its on-hit statuses.
	/// </summary>
	private void ApplyImpactRadiusDamage(Node excludedDamageOwner = null, bool landing = false)
	{
		if (ImpactRadius <= 0.0f)
		{
			return;
		}

		PhysicsDirectSpaceState3D space = GetWorld3D()?.DirectSpaceState;
		if (space == null)
		{
			return;
		}

		_impactShape.Radius = ImpactRadius;
		_impactQuery.Shape = _impactShape;
		_impactQuery.Transform = new Transform3D(Basis.Identity, GlobalPosition + Vector3.Up * 0.6f);
		_impactQuery.CollisionMask = _damageCollisionMask == 0 ? GetDamageCollisionMask() : _damageCollisionMask;
		_impactQuery.CollideWithBodies = true;
		_impactQuery.CollideWithAreas = true;
		_damagedImpactOwners.Clear();
		if (excludedDamageOwner != null)
		{
			_damagedImpactOwners.Add(excludedDamageOwner);
		}

		try
		{
			space.IntersectShapeInto(_impactQuery, _impactHits);
			for (int i = 0; i < _impactHits.GetIntersectionCount(); i++)
			{
				Node collider = _impactHits.GetCollider(i) as Node;
				if (!TryGetDamageTarget(collider, out Node damageOwner, out IDamageable damageable))
				{
					continue;
				}
				if (!AttackController.IsLivingTarget(damageOwner)
					|| (damageOwner is EnemyBase && CombatAllegiance.AreAllied(GetValidAttacker(), damageOwner)))
				{
					continue;
				}

				if (!_damagedImpactOwners.Add(damageOwner))
				{
					continue;
				}

				float damageScale = landing ? 1 : SplashDamageScale;
				var (amount, critical) = Hit.Roll(_random, out var bonuses);
				float damage = amount * damageScale;
				if (critical) GameDebug.Combat("Critical impact radius hit!");

				Vector3 pushDirection = damageOwner is Node3D node3D
					? (node3D.GlobalPosition - GlobalPosition).Normalized()
					: Direction;
				if (pushDirection.LengthSquared() < 0.001f)
				{
					pushDirection = Direction;
				}

				var areaContext = new DamageContext
				{
					ExecutionId = _executionId,
					Parent = _parentExecution,
					SourceNode = this,
					OwnerNode = GetValidAttacker(),
					Credit = _credit,
					Faction = _attackerFaction,
					Amount = damage,
				Random = _random,
					IncomingDirection = pushDirection,
					DefenseTraits = landing ? _defenseTraits : _areaDefenseTraits,
					DeliveryKind = landing ? DamageDeliveryKind.Projectile : DamageDeliveryKind.AreaImpact,
					Element = Element,
					MagicLook = MagicLook,
					Bonuses = bonuses,
					// A splash carries no effect: only the struck target is staggered or shoved.
					Impact = landing ? Impact : Impact with { PoiseDamage = 0 },
						Critical = critical,
						Feedback = _feedback
				};
				if (landing) areaContext = _payload.Carry(areaContext);

				if (damageable is ICombatDamageable areaCombatDamageable)
				{
					areaCombatDamageable.ResolveDamage(in areaContext);
				}
				else
				{
					damageable.TakeDamage(damage, pushDirection, GetValidAttacker(), _attackerFaction);
				}
			}
		}
		finally
		{
			_damagedImpactOwners.Clear();
		}
	}

	private bool TryGetDamageTarget(Node collider, out Node damageOwner, out IDamageable damageable)
	{
		damageOwner = null;
		damageable = null;
		if (collider == null)
		{
			return false;
		}

		if (collider is HurtBoxComponent hurtBox)
		{
			damageOwner = hurtBox.GetParent() ?? hurtBox;
			damageable = hurtBox;
			return true;
		}

		// Detection areas (interaction, pickup, stairs) are not combat surfaces, even on a damageable actor.
		if (collider is Area3D && collider is not IDamageable) return false;

		HurtBoxComponent childHurtBox = collider.GetNodeOrNull<HurtBoxComponent>("%HurtBoxComponent")
			?? collider.GetNodeOrNull<HurtBoxComponent>("HurtBoxComponent");
		if (childHurtBox != null)
		{
			damageOwner = collider;
			damageable = childHurtBox;
			return true;
		}

		if (collider is IDamageable directDamageable)
		{
			damageOwner = collider;
			damageable = directDamageable;
			return true;
		}

		Node parent = collider.GetParent();
		if (parent is IDamageable parentDamageable)
		{
			damageOwner = parent;
			damageable = parentDamageable;
			return true;
		}

		return false;
	}

	private void SpawnEffect(PackedScene effectScene, Node struck = null)
	{
		if (effectScene == null) return;

		Node3D effect = SpawnImpactVisual(effectScene);
		effect.GlobalPosition = GlobalPosition;
		if (!Mathf.IsEqualApprox(_effectScale, 1f)) effect.Scale *= _effectScale;
		if (Direction.LengthSquared() > 0)
		{
			effect.LookAt(GlobalPosition + Direction, GetLookAtUpVector(Direction));
		}
		OnImpactSpawned(effect, struck, onSurface: false);
		effect.ResetPhysicsInterpolation();
	}

	private static Vector3 GetLookAtUpVector(Vector3 direction)
	{
		return Mathf.Abs(direction.Normalized().Dot(Vector3.Up)) > 0.95f ? Vector3.Forward : Vector3.Up;
	}

	private void SpawnSurfaceAlignedEffect(PackedScene effectScene, Vector3 surfaceNormal)
	{
		if (effectScene == null) return;

		if (surfaceNormal.LengthSquared() < 0.001f)
		{
			SpawnEffect(effectScene);
			return;
		}

		Vector3 normal = surfaceNormal.Normalized();
		Vector3 forward = Direction - normal * Direction.Dot(normal);
		if (forward.LengthSquared() < 0.001f)
		{
			forward = Mathf.Abs(normal.Dot(Vector3.Forward)) > 0.95f ? Vector3.Right : Vector3.Forward;
			forward = (forward - normal * forward.Dot(normal)).Normalized();
		}
		else
		{
			forward = forward.Normalized();
		}

		Vector3 right = forward.Cross(normal).Normalized();
		forward = normal.Cross(right).Normalized();

		Node3D effect = SpawnImpactVisual(effectScene);
		effect.GlobalTransform = new Transform3D(new Basis(right, forward, normal).Scaled(Vector3.One * _effectScale), GlobalPosition + normal * 0.03f);
		OnImpactSpawned(effect, struck: null, onSurface: true);
		effect.ResetPhysicsInterpolation();
	}

	/// <summary>
	/// Throws the shot's element, or chips of what stopped it, back off the surface, more of it for a harder shot. A shot
	/// that splashes has its own explosion, and one with an impact effect but no element (a web) knocks nothing loose.
	/// </summary>
	private void BurstOffSurface(Vector3 normal)
	{
		if (ImpactRadius > 0) return;
		var element = DamageContext.ShownElement(Element, MagicLook);
		PackedScene scene = null;
		if (element != DamageElement.None) scene = ElementalImpacts?.For(element);
		else if (ImpactEffectScene == null) scene = SurfaceChips;
		if (scene == null) return;
		var burst = ScenePool.Spawn<HitEffect>(scene, ImpactParent);
		burst.Play(GlobalPosition + normal * SurfaceBurstClearance, normal + Direction.Bounce(normal),
			SurfaceBurstShare * CombatContactFeedback.Force(Hit.Average));
	}

	/// <summary>Hands a placed impact or expiry effect the flight it ends and the actor it struck, if any; <paramref name="onSurface"/> when it struck a wall or prop.</summary>
	protected virtual void OnImpactSpawned(Node3D effect, Node struck, bool onSurface) { }

	/// <summary>Where impacts go: the cast's own group while it lasts, so cancelling the cast clears them, or else the scene.</summary>
	private Node ImpactParent => GodotObject.IsInstanceValid(EffectRoot) && EffectRoot.IsInsideTree() ? EffectRoot : GetTree().CurrentScene ?? GetParent();

	private Node3D SpawnImpactVisual(PackedScene scene)
	{
		Node parent = ImpactParent;
		Node3D effect;
		if (!_restrictedTarget && Mathf.IsEqualApprox(_effectScale, 1f)) effect = ScenePool.Spawn<Node3D>(scene, parent);
		else
		{
			// Scaled spell impacts must not leak their transform into the shared effect pool.
			effect = scene.Instantiate<Node3D>();
			parent.AddChild(effect);
		}
		if (effect is LingeringAreaField puddle) puddle.HoldCredit = _credit;
		return effect;
	}

	private void SpawnExpireEffect()
	{
		if (ExpireEffectScene != null)
		{
			SpawnEffect(ExpireEffectScene);
			return;
		}

		if (SpawnImpactEffectOnExpire)
		{
			SpawnEffect(ImpactEffectScene);
		}
	}

	private void ResetRuntimeState()
	{
		DistanceTravelled = 0.0f;
		_hasResolvedHit = false;
		ResetFlight();
		_restrictedTarget = false;
		_assignedTarget = null;
		_effectScale = 1f;
		EffectRoot = null;
		Element = DamageElement.None;
		_payload = default;
		_returnVersion++;
		ImpactRadius = _defaultImpactRadius;
		SplashDamageScale = _defaultSplashDamageScale;
		Impact = AttackImpact.Default;
		ManaOnHit = 0;
		PierceCount = 0;
		_pierced.Clear();
		_feedback = null;
		OnBurst = null;
		SetPhysicsProcess(false);
		if (_hitBoxComponent != null)
		{
			SetHitBoxMonitoring(false);
			_damageCollisionMask = GetDamageCollisionMask();
			_hitBoxComponent.CollisionMask = _damageCollisionMask;
		}
	}

	private void NotifyBurst()
	{
		var callback = OnBurst;
		OnBurst = null;
		callback?.Invoke(GlobalPosition);
	}

	private Node GetValidAttacker()
	{
		return _attacker != null && GodotObject.IsInstanceValid(_attacker) ? _attacker : null;
	}

	private void SetHitBoxMonitoring(bool enabled, bool deferred = false)
	{
		if (_hitBoxComponent == null)
		{
			return;
		}

		if (deferred)
		{
			_hitBoxComponent.SetDeferred(Area3D.PropertyName.Monitoring, enabled);
			return;
		}

		_hitBoxComponent.Monitoring = enabled;
	}

	private void ReturnToPoolOrFree()
	{
		if (ScenePool.IsTracked(this))
		{
			ScenePool.Despawn(this);
			return;
		}

		QueueFree();
	}

	private void ReturnToPoolOrFree(int returnVersion)
	{
		if (returnVersion != _returnVersion)
		{
			return;
		}

		ReturnToPoolOrFree();
	}
}