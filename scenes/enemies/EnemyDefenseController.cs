using System.Collections.Generic;
using Godot;

public enum EnemyDefenseMode
{
	ProfileDefault, // Uses EnemyBehaviorProfile chances & tuning (production game mode)
	Dodge,          // Forced dodge (100% chance, for harness/debug testing)
	GuardParry,     // Forced guard/parry (100% chance, for harness/debug testing)
	None            // Disabled defense
}

/// <summary>
/// Observes visible threats (opponent attack wind-up and incoming projectiles)
/// and triggers active defense via composed DodgeComponent and/or GuardComponent.
/// A blocked or parried hit may be answered at once: the guard drops and a riposte-eligible attack starts, armored from
/// its first frame, so attacking into a raised guard is punished instead of holding the monster behind it.
/// </summary>
[GlobalClass]
public partial class EnemyDefenseController : Node
{
	private static readonly StringName ProjectileGroup = "projectile";

	[Signal] public delegate void RiposteTriggeredEventHandler();

	[Export] public EnemyBase Enemy { get; set; }

	private GuardComponent _guardComponent;
	[Export]
	public GuardComponent GuardComponent
	{
		get => _guardComponent;
		set => SetGuardComponent(value);
	}

	[Export] public DodgeComponent DodgeComponent { get; set; }
	[Export] public Node3D Target { get; set; }
	private EnemyDefenseMode _mode = EnemyDefenseMode.ProfileDefault;
	[Export]
	public EnemyDefenseMode Mode
	{
		get => _mode;
		set
		{
			if (_mode == value) return;
			_mode = value;
			_pendingMeleeAttacker = null;
			_pendingMeleeController = null;
			_projectileReactionTimer = 0f;
			_pendingProjectile = null;
			_counterPending = false;
			if (value == EnemyDefenseMode.None) GuardComponent?.EndGuard();
		}
	}
	private bool _riposteEnabled = true;
	[Export]
	public bool RiposteEnabled
	{
		get => _riposteEnabled;
		set { _riposteEnabled = value; if (!value) _counterPending = false; }
	}

	public bool HasGuardCapability => GuardComponent != null;
	public bool HasDodgeCapability => DodgeComponent != null;
	public bool IsGuarding => GuardComponent?.IsGuarding ?? false;
	public bool IsDodging => DodgeComponent?.IsDodging ?? false;

	/// <summary>Maximum distance from attacker to consider a melee attack threatening.</summary>
	[Export] public float MeleeThreatDistance { get; set; } = 3.8f;

	/// <summary>
	/// Reaction delay in seconds of the forced harness modes, which always defend; the monster's own reactions come from
	/// its defense strategy.
	/// </summary>
	[Export] public float ReactionDelay { get; set; } = 0.04f;

	/// <summary>Distance within which incoming projectiles are observed for reaction.</summary>
	[Export] public float ProjectileDetectionRadius { get; set; } = 9.0f;

	/// <summary>Fallback duration in seconds to hold guard against an attack before lowering.</summary>
	[Export] public float GuardHoldDuration { get; set; } = 0.55f;

	private EnemyDefenseStrategy Strategy => Enemy?.EnemyBehaviorComponent?.Profile?.Combat?.DefenseStrategy;
	private float PressureWindow => Strategy?.GuardPressureWindow ?? GuardHoldDuration;
	private float RiposteChance => Mode == EnemyDefenseMode.GuardParry ? 1.0f : (Strategy?.RiposteChance ?? 0.65f);

	private AttackIdentity _lastObservedMeleeExecution;
	private float _meleeReactionTimer;
	private Node3D _pendingMeleeAttacker;
	private AttackController _pendingMeleeController;
	private EnemyDefenseMode _chosenMeleeDefense;

	private float _projectileReactionTimer;
	private Projectile _pendingProjectile;
	private AttackIdentity _pendingProjectileId;
	private EnemyDefenseMode _chosenProjectileDefense;

	private float _pressureRemaining;
	private float _totalGuardTime;
	private float _guardRestRemaining;
	private bool _counterPending;
	private readonly RandomNumberGenerator _rng = new();

	private readonly HashSet<AttackIdentity> _observedProjectiles = new();
	private readonly HashSet<AttackIdentity> _activeProjectiles = new();
	private readonly List<Projectile> _projectilesBuffer = new();
	public void ConfigureRandom(ulong seed) => _rng.Seed = seed;
	private Node3D _cachedTarget;
	private AttackController _cachedTargetAttackCtrl;

	public override void _Ready()
	{
		ProcessPhysicsPriority = CombatPhysics.Intent;
		_rng.Seed = 42;
	}

	public override void _ExitTree()
	{
		if (GuardComponent != null)
		{
			GuardComponent.ParrySuccessful -= OnParrySuccessful;
			GuardComponent.BlockSuccessful -= OnBlockSuccessful;
			GuardComponent.GuardEnded -= OnGuardEnded;
		}
	}

	public void SetGuardComponent(GuardComponent guard)
	{
		if (_guardComponent == guard) return;
		if (_guardComponent != null)
		{
			_guardComponent.ParrySuccessful -= OnParrySuccessful;
			_guardComponent.BlockSuccessful -= OnBlockSuccessful;
			_guardComponent.GuardEnded -= OnGuardEnded;
		}
		_guardComponent = guard;
		if (_guardComponent != null)
		{
			_guardComponent.ParrySuccessful += OnParrySuccessful;
			_guardComponent.BlockSuccessful += OnBlockSuccessful;
			_guardComponent.GuardEnded += OnGuardEnded;
		}
	}

	private void OnParrySuccessful() => RegisterDefendedContact();

	private void OnBlockSuccessful(float chipDamage) => RegisterDefendedContact();

	/// <summary>A guard holds its ground, so a lowered one rests before the next rises and the monster advances open.</summary>
	private void OnGuardEnded() => _guardRestRemaining = Strategy?.GuardRest ?? 0;

	/// <summary>
	/// Every defended contact sustains guard and rolls the strategy's riposte chance; a counter it wins runs on the next
	/// physics step, once the defended hit has resolved.
	/// </summary>
	private void RegisterDefendedContact()
	{
		_pressureRemaining = PressureWindow;
		if (RiposteEnabled && _rng.Randf() <= RiposteChance) _counterPending = true;
	}

	public override void _PhysicsProcess(double delta)
	{
		if (Enemy == null || Enemy.IsDead || Enemy.AmbushComponent?.IsDormant == true
			|| Enemy.BuffController is { } buffs && (buffs.HasState(ActorState.Confused) || buffs.HasState(ActorState.Cowering)) || Mode == EnemyDefenseMode.None)
		{
			if (GuardComponent?.IsGuarding == true) GuardComponent.EndGuard();
			_meleeReactionTimer = 0;
			_projectileReactionTimer = 0f;
			_pendingProjectile = null;
			ResetGuardHold();
			_counterPending = false;
			return;
		}

		if (!HasGuardCapability && !HasDodgeCapability) return;

		float dt = (float)delta;
		if (_guardRestRemaining > 0) _guardRestRemaining -= dt;
		// A committed (hyper-armored) attack is not abandoned for a guard or dodge, and the gate refuses any defense during
		// an uninterruptible one, so the monster weighs no threats then and a reaction it had scheduled lapses.
		if (Enemy.ActionGate?.IsHyperArmored == true)
		{
			_meleeReactionTimer = 0;
			_projectileReactionTimer = 0f;
			_pendingProjectile = null;
			return;
		}
		if (_counterPending)
		{
			_counterPending = false;
			Counter();
		}
		UpdateGuardHold(dt);
		UpdateMeleeThreatObservation(dt);
		UpdateProjectileThreatObservation(dt);
	}

	private void UpdateGuardHold(float dt)
	{
		if (GuardComponent == null || !GuardComponent.IsGuarding) return;

		float maxDuration = Strategy?.MaxGuardDuration ?? 3.5f;

		_totalGuardTime += dt;
		if (_pressureRemaining > 0)
		{
			_pressureRemaining -= dt;
		}

		if (_pressureRemaining <= 0 || _totalGuardTime >= maxDuration)
		{
			ResetGuardHold();
			GuardComponent.EndGuard();
		}
	}

	private void ResetGuardHold()
	{
		_pressureRemaining = 0;
		_totalGuardTime = 0;
	}

	/// <summary>
	/// Answer a defended hit: drop the guard without its release recovery and start a riposte that hits cannot stop
	/// before its contact, only a poise break. Out of sight or reach, or with no riposte ready to start (no attack slot
	/// free, say), the guard stays up.
	/// </summary>
	private void Counter()
	{
		if (GuardComponent?.IsGuarding != true || !FindRiposteTarget(out Node3D target, out Vector3 toTarget, out float distance, out float reach))
			return;
		Enemy.EnemyBehaviorComponent?.SetTarget(target);
		if (Enemy.EnemyBehaviorComponent?.CanRequestAction(MonsterActionFilter.Riposte) != true)
		{
			RecordRiposte(false, "attack_unavailable", target, distance, reach);
			return;
		}
		GuardComponent.EndGuard(immediate: true);
		ResetGuardHold();
		if (StartRiposte(target, toTarget, distance, reach)) Enemy.AttackController?.CommitCurrentAttack();
	}

	/// <summary>
	/// The observed target, and whether it stands within the riposte-eligible attacks' reach; a miss is recorded as the
	/// riposte's rejection.
	/// </summary>
	private bool FindRiposteTarget(out Node3D target, out Vector3 toTarget, out float distance, out float reach)
	{
		toTarget = Vector3.Zero;
		distance = reach = 0;
		target = ResolveTarget();
		if (target == null || !CanObserve(target))
		{
			target = null;
			return RecordRiposte(false, "unobservable");
		}
		toTarget = GetPosition(target) - GetPosition(Enemy);
		toTarget.Y = 0;
		distance = toTarget.Length();
		// The same reach the action selector uses: authored range capped by the attack's own contact reach.
		foreach (var action in Enemy.EnemyBehaviorComponent?.Profile?.Combat?.Actions ?? [])
			if (action?.CanRiposte == true) reach = Mathf.Max(reach, action.EffectiveMaximumRange);
		return distance <= reach || RecordRiposte(false, "out_of_reach", target, distance, reach);
	}

	/// <summary>Attempt one riposte-eligible attack now, revalidating current sight, reach and the action gate.</summary>
	public bool TryExecuteRiposte()
	{
		if (!RiposteEnabled) return RecordRiposte(false, "disabled");
		if (Enemy == null || Enemy.IsDead) return RecordRiposte(false, "unavailable");
		if (Enemy.MovementComponent?.IsPushed == true || Enemy.ActionGate?.IsBusy == true)
			return RecordRiposte(false, "busy");
		return FindRiposteTarget(out Node3D target, out Vector3 toTarget, out float distance, out float reach)
			&& StartRiposte(target, toTarget, distance, reach);
	}

	/// <summary>Turn toward the target at the actor's normal turn rate and request a riposte-eligible attack.</summary>
	private bool StartRiposte(Node3D target, Vector3 toTarget, float distance, float reach)
	{
		if (toTarget.LengthSquared() > 0.001f) Enemy.MovementComponent?.FaceDirection(toTarget.Normalized());

		Enemy.EnemyBehaviorComponent?.SetTarget(target);
		bool accepted = Enemy.EnemyBehaviorComponent?.TryRequestAction(MonsterActionFilter.Riposte) == ActorActionRequestResult.Success;
		RecordRiposte(accepted, accepted ? "accepted" : "attack_rejected", target, distance, reach);
		if (accepted) EmitSignalRiposteTriggered();
		return accepted;
	}

	private bool RecordRiposte(bool accepted, string reason, Node3D target = null, float distance = 0, float reach = 0)
	{
		if (CombatTrace.Enabled) CombatTrace.Write(this, "defense.riposte", ("accepted", accepted), ("reason", reason),
			("target", CombatTrace.Identity(target)), ("distance", distance), ("reach", reach));
		return accepted;
	}

	private static Vector3 GetPosition(Node3D node) =>
		node.IsInsideTree() ? node.GlobalPosition : node.Position;

	private Node3D ResolveTarget()
	{
		var target = GodotObject.IsInstanceValid(Target) ? Target : Enemy?.EnemyBehaviorComponent?.Target;
		return GodotObject.IsInstanceValid(target) ? target : null;
	}

	private bool CanObserve(Node3D target)
	{
		if (!GodotObject.IsInstanceValid(target) || target.GetNodeOrNull<HealthComponent>("HealthComponent")?.IsDead == true) return false;
		var perception = Enemy?.EnemyBehaviorComponent?.GetNodeOrNull<PerceptionComponent>("Perception");
		return perception != null ? perception.CanPerceive(target) : ReferenceEquals(target, Target);
	}

	private void UpdateMeleeThreatObservation(float dt)
	{
		if (_meleeReactionTimer > 0)
		{
			_meleeReactionTimer -= dt;
			if (_meleeReactionTimer <= 0)
			{
				TryExecuteMeleeDefense();
			}
		}

		Node3D target = ResolveTarget();
		if (target == null) return;

		var attackCtrl = _cachedTargetAttackCtrl;
		if (!ReferenceEquals(_cachedTarget, target) || attackCtrl == null || !GodotObject.IsInstanceValid(attackCtrl))
		{
			attackCtrl = target.GetNodeOrNull<AttackController>("AttackController")
				?? target.GetNodeOrNull<AttackController>("PlayerAttackController");
			_cachedTargetAttackCtrl = attackCtrl;
			_cachedTarget = target;
		}

		if (attackCtrl == null || !attackCtrl.IsAttacking || attackCtrl.Phase != ActorActionPhase.WindUp) return;
		if (attackCtrl.CurrentAttack != null && attackCtrl.CurrentAttack.IsRanged) return;

		var execution = attackCtrl.CurrentExecutionId;
		if (execution == _lastObservedMeleeExecution) return;

		Vector3 enemyPos = GetPosition(Enemy);
		Vector3 targetPos = GetPosition(target);
		float dist = enemyPos.DistanceTo(targetPos);
		if (dist > EffectiveMeleeThreatRange(attackCtrl)) return;
		// Sight is meaningful only for a new, nearby melee wind-up, not for every idle opponent tick.
		if (!CanObserve(target)) return;

		// If already guarding, incoming attack refreshes pressure
		if (GuardComponent != null && GuardComponent.IsGuarding)
		{
			_lastObservedMeleeExecution = execution;
			_pressureRemaining = PressureWindow;
			return;
		}

		EnemyDefenseMode chosen = ResolveDefenseMode(attackCtrl.CurrentAttack?.DefenseTraits.IsSafeToGuard() ?? true);

		_lastObservedMeleeExecution = execution;

		if (chosen == EnemyDefenseMode.None)
		{
			return;
		}
		float delay = NextReactionDelay();

		// A forced mode always defends, at its own reaction delay; cooldowns and the guard rest still apply.
		if (CombatTrace.Enabled) CombatTrace.Write(this, "defense.observed", ("source", CombatTrace.Identity(attackCtrl)),
			("execution", execution.Sequence), ("decision", chosen.ToString()), ("delay", delay));

		_chosenMeleeDefense = chosen;
		_pendingMeleeAttacker = target;
		_pendingMeleeController = attackCtrl;

		if (delay <= 0f)
		{
			_meleeReactionTimer = 0f;
			TryExecuteMeleeDefense();
		}
		else
		{
			_meleeReactionTimer = delay;
		}
	}

	/// <summary>This wind-up's reaction delay: drawn from the strategy's range, or the forced modes' own.</summary>
	private float NextReactionDelay() => Mode == EnemyDefenseMode.ProfileDefault && Strategy is { } strategy
		? strategy.ReactionDelay(_rng.Randf()) : ReactionDelay;

	/// <summary>Forced harness modes bypass the policy, so guard breaks stay reproducible in the harness.</summary>
	private EnemyDefenseMode ResolveDefenseMode(bool guardSafe)
	{
		var roll = _rng.Randf();
		var chosen = Mode != EnemyDefenseMode.ProfileDefault ? Mode
			: Strategy?.Choose(HasGuardCapability, HasDodgeCapability, roll, guardSafe) ?? EnemyDefenseMode.None;
		if (CombatTrace.Enabled) CombatTrace.Write(this, "defense.decision", ("mode", Mode.ToString()),
			("decision", chosen.ToString()), ("roll", roll), ("guard_safe", guardSafe));
		return chosen;
	}

	private float EffectiveMeleeThreatRange(AttackController attackCtrl, float margin = 0f) =>
		Mathf.Max(MeleeThreatDistance, (attackCtrl?.CurrentAttack?.MeleeContact?.Reach ?? 0f) + 1.0f) + margin;

	private void TryExecuteMeleeDefense()
	{
		if (_pendingMeleeAttacker == null || !GodotObject.IsInstanceValid(_pendingMeleeAttacker)
			|| !ReferenceEquals(_pendingMeleeAttacker, ResolveTarget())) return;
		if (!GodotObject.IsInstanceValid(_pendingMeleeController) || !_pendingMeleeController.IsAttacking
			|| !CanObserve(_pendingMeleeAttacker)) return;
		if (_pendingMeleeController.CurrentExecutionId != _lastObservedMeleeExecution) return;

		Vector3 enemyPos = GetPosition(Enemy);
		Vector3 attackerPos = GetPosition(_pendingMeleeAttacker);
		float dist = enemyPos.DistanceTo(attackerPos);
		if (dist > EffectiveMeleeThreatRange(_pendingMeleeController, 0.5f)) return;

		EnemyDefenseMode chosen = Mode != EnemyDefenseMode.ProfileDefault ? Mode : _chosenMeleeDefense;
		// Past the wind-up the reaction is too late for this blow: a dodge comes to nothing, but a guard still rises for
		// the blows that follow.
		if (_pendingMeleeController.Phase != ActorActionPhase.WindUp && chosen != EnemyDefenseMode.GuardParry) return;
		TryExecuteDefensiveAction(chosen, attackerPos);
	}

	private bool TryExecuteDefensiveAction(EnemyDefenseMode mode, Vector3 threatOrigin)
	{
		Vector3 enemyPos = GetPosition(Enemy);
		if (mode == EnemyDefenseMode.Dodge && HasDodgeCapability)
		{
			Vector3 away = enemyPos - threatOrigin;
			away.Y = 0;
			Vector3 dodgeDir = away.LengthSquared() > 0.001f ? away.Normalized() : -Enemy.GlobalTransform.Basis.Z;
			if (!DodgeComponent.IsDodging && DodgeComponent.CooldownRemaining <= 0 && IsSafeDodge(dodgeDir))
			{
				return DodgeComponent.TryDodge(dodgeDir) == DefenseRequestResult.Success;
			}
		}
		else if (mode == EnemyDefenseMode.GuardParry && HasGuardCapability && _guardRestRemaining <= 0)
		{
			// A guard is raised along the current facing; a threat outside its frontal sector cannot be
			// guarded, so flanking a guarding monster works instead of snapping it around.
			Vector3 facing = Enemy.MovementComponent?.LookAtDirection ?? -Enemy.GlobalTransform.Basis.Z;
			if (!GuardComponent.Covers(facing, threatOrigin - enemyPos))
			{
				if (CombatTrace.Enabled) CombatTrace.Write(this, "defense.out_of_sector", ("facing", CombatTrace.Vector(facing)),
					("threat", CombatTrace.Vector(threatOrigin - enemyPos)));
				return false;
			}
			if (!GuardComponent.IsGuarding && !GuardComponent.IsGuardRecovering)
			{
				if (GuardComponent.TryBeginGuard(facing) == DefenseRequestResult.Success)
				{
					_pressureRemaining = PressureWindow;
					_totalGuardTime = 0f;
					return true;
				}
			}
		}
		return false;
	}

	private void CollectProjectiles()
	{
		_projectilesBuffer.Clear();
		if (IsInsideTree() && GetTree() != null)
		{
			var tree = GetTree();
			if (tree.GetNodeCountInGroup(ProjectileGroup) == 0) return;
			var nodes = tree.GetNodesInGroup(ProjectileGroup);
			foreach (Node node in nodes)
			{
				if (node is Projectile p) _projectilesBuffer.Add(p);
			}
		}
		else
		{
			var parent = Enemy?.GetParent() ?? GetParent();
			if (parent != null)
			{
				foreach (Node child in parent.GetChildren())
				{
					if (child is Projectile p) _projectilesBuffer.Add(p);
				}
			}
		}
	}

	private void UpdateProjectileThreatObservation(float dt)
	{
		if (Mode == EnemyDefenseMode.ProfileDefault && Strategy?.CanDefendProjectiles != true)
		{
			return;
		}

		if (_projectileReactionTimer > 0f)
		{
			if (_pendingProjectile == null || !GodotObject.IsInstanceValid(_pendingProjectile)
				|| (_pendingProjectile.IsInsideTree() && !_pendingProjectile.IsPhysicsProcessing())
				|| _pendingProjectile.ExecutionId != _pendingProjectileId)
			{
				_projectileReactionTimer = 0f;
				_pendingProjectile = null;
			}
			else
			{
				_projectileReactionTimer -= dt;
				if (_projectileReactionTimer <= 0f)
				{
					TryExecuteProjectileDefense();
				}
			}
		}

		CollectProjectiles();
		_activeProjectiles.Clear();
		for (int i = 0; i < _projectilesBuffer.Count; i++)
		{
			_activeProjectiles.Add(_projectilesBuffer[i].ExecutionId);
		}
		_observedProjectiles.IntersectWith(_activeProjectiles);
		Vector3 enemyPos = GetPosition(Enemy);
		for (int i = 0; i < _projectilesBuffer.Count; i++)
		{
			Projectile projectile = _projectilesBuffer[i];
			if (!GodotObject.IsInstanceValid(projectile)) continue;
			if (projectile.IsInsideTree() && !projectile.IsPhysicsProcessing()) continue;

			if (projectile.Attacker == Enemy) continue;
			bool friendlyProjectile = Enemy.IsPossessed
				? projectile.AttackerFaction == DamageSourceFlags.Player
				: projectile.AttackerFaction != DamageSourceFlags.None && (projectile.AttackerFaction & DamageSourceFlags.Enemy) != 0;
			if (friendlyProjectile)
				continue;

			Vector3 projPos = GetPosition(projectile);
			Vector3 toEnemy = enemyPos - projPos;
			toEnemy.Y = 0;
			float dist = toEnemy.Length();
			if (dist > ProjectileDetectionRadius) continue;

			Vector3 projDir = projectile.Direction;
			projDir.Y = 0;
			if (projDir.LengthSquared() < 0.001f || toEnemy.LengthSquared() < 0.001f) continue;

			float alignment = toEnemy.Normalized().Dot(projDir.Normalized());
			if (alignment < 0.60f) continue;
			if (!CanObserve(projectile)) continue;

			if (GuardComponent != null && GuardComponent.IsGuarding)
			{
				if (_observedProjectiles.Add(projectile.ExecutionId)) _pressureRemaining = PressureWindow;
				continue;
			}

			if (_projectileReactionTimer > 0f) continue;
			if (!_observedProjectiles.Add(projectile.ExecutionId)) continue;

			EnemyDefenseMode chosen = ResolveDefenseMode(guardSafe: true);
			if (chosen == EnemyDefenseMode.None) continue;

			float delay = NextReactionDelay();
			if (CombatTrace.Enabled) CombatTrace.Write(this, "defense.observed",
				("source", CombatTrace.Identity(projectile)), ("execution", projectile.ExecutionId.Sequence),
				("decision", chosen.ToString()), ("distance", dist), ("delay", delay));

			_pendingProjectile = projectile;
			_pendingProjectileId = projectile.ExecutionId;
			_chosenProjectileDefense = chosen;
			if (delay <= 0f)
			{
				_projectileReactionTimer = 0f;
				TryExecuteProjectileDefense();
			}
			else
			{
				_projectileReactionTimer = delay;
			}
			break;
		}
	}

	private void TryExecuteProjectileDefense()
	{
		Projectile projectile = _pendingProjectile;
		AttackIdentity expectedId = _pendingProjectileId;
		_pendingProjectile = null;
		_projectileReactionTimer = 0f;

		if (projectile == null || !GodotObject.IsInstanceValid(projectile)) return;
		if (projectile.IsInsideTree() && !projectile.IsPhysicsProcessing()) return;
		if (projectile.ExecutionId != expectedId || !CanObserve(projectile)) return;

		Vector3 toEnemy = GetPosition(Enemy) - GetPosition(projectile);
		toEnemy.Y = 0;
		Vector3 projDir = projectile.Direction;
		projDir.Y = 0;
		if (toEnemy.LengthSquared() < 0.001f || projDir.LengthSquared() < 0.001f) return;
		if (toEnemy.Length() > ProjectileDetectionRadius) return;
		if (toEnemy.Normalized().Dot(projDir.Normalized()) < 0.60f) return;

		EnemyDefenseMode chosen = Mode != EnemyDefenseMode.ProfileDefault ? Mode : _chosenProjectileDefense;
		if (chosen == EnemyDefenseMode.Dodge && HasDodgeCapability)
		{
			if (!DodgeComponent.IsDodging && DodgeComponent.CooldownRemaining <= 0)
			{
				Vector3 lateral = Vector3.Up.Cross(projDir.Normalized()).Normalized();
				if (_rng.Randf() > 0.5f) lateral = -lateral;
				if (IsSafeDodge(lateral)) DodgeComponent.TryDodge(lateral);
			}
		}
		else if (chosen == EnemyDefenseMode.GuardParry && HasGuardCapability && _guardRestRemaining <= 0)
		{
			if (!GuardComponent.IsGuarding && !GuardComponent.IsGuardRecovering
				&& GuardComponent.TryBeginGuard(-projDir.Normalized()) == DefenseRequestResult.Success)
			{
				_pressureRemaining = PressureWindow;
				_totalGuardTime = 0f;
			}
		}
	}

	private readonly PhysicsRayQueryParameters3D _floorProbe = new() { CollisionMask = 1 };
	private readonly PhysicsIntersectRayResult3D _floorHit = new();

	/// <summary>AI declines a dash without a supported endpoint, a collision-free path, or room for its body there.</summary>
	private bool IsSafeDodge(Vector3 direction)
	{
		if (!Enemy.IsInsideTree()) return true;
		float distance = DodgeComponent?.DodgeDef?.Distance ?? 0;
		Vector3 motion = direction * distance;
		if (Enemy.TestMove(Enemy.GlobalTransform, motion)) return false;
		Vector3 end = Enemy.GlobalPosition + motion;
		if (Enemy.EnemyBehaviorComponent?.Navigation?.CanStandAt(end) == false) return false;
		_floorProbe.From = end + Vector3.Up;
		_floorProbe.To = end - Vector3.Up * 2;
		return Enemy.GetWorld3D().DirectSpaceState.IntersectRayInto(_floorProbe, _floorHit);
	}

	public bool RequestDodge(Vector3 direction)
	{
		return DodgeComponent != null && DodgeComponent.TryDodge(direction) == DefenseRequestResult.Success;
	}

	public bool RequestGuard(Vector3 facing)
	{
		return GuardComponent != null && GuardComponent.TryBeginGuard(facing) == DefenseRequestResult.Success;
	}

	public void ReleaseGuard()
	{
		GuardComponent?.EndGuard();
	}
}