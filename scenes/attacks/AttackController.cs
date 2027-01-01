using Godot;
using System.Linq;
using System.Collections.Generic;

/// <summary>
/// Handles timing-synchronized hit detection and projectile spawning for actors.
/// </summary>
[GlobalClass]
public partial class AttackController : Node, IParryInterruptible
{
	/// <summary>One accepted wind-up and one committed release, independent of visual feedback.</summary>
	[Signal] public delegate void AttackStartedEventHandler(AttackDefinition definition, SoundCueProfile voiceCue);
	[Signal] public delegate void AttackReleasedEventHandler(AttackDefinition definition);

	/// <summary>Scratch list the target searches reuse, so aiming allocates nothing per call.</summary>
	private readonly List<Node3D> _hostileBuffer = [];

	/// <summary>One completion notification per accepted execution, after releasing its action/pose ownership.</summary>
	public event System.Action<AttackIdentity, bool> AttackFinished;
	/// <summary>
	/// A direct melee contact damaged its target, past every defense: the node it hit, the damage it dealt after armor and
	/// shields, and this controller's random stream, for actor capabilities that act on a landed touch, such as a thief's
	/// theft (<see cref="TheftComponent"/>).
	/// </summary>
	public event System.Action<Node3D, float, RandomNumberGenerator> ContactDamaged;
	/// <summary>Whether the attack that just finished ended before its contact window opened; read it in <see cref="AttackFinished"/>.</summary>
	public bool FinishedBeforeContact { get; private set; }
	/// <summary>Travel phase of a travelling attack started; <see cref="MovementEffectsComponent"/> smears it.</summary>
	public event System.Action<Vector3> TravelStarted;
	/// <summary>Travel phase of a travelling attack ended.</summary>
	public event System.Action TravelEnded;
	public bool IsTravelling => _travelling;
	[Export] public CombatAnimationComponent AnimationComponent { get; set; }
	[Export] public AttackIndicatorComponent Indicator { get; set; }
	[Export] public CombatVisualMotionComponent VisualMotion { get; set; }
	public bool IsAttacking => _execution.IsRunning;
	public double PerformDuration => _preparedAttack?.Duration ?? 0;
	public StringName CurrentStyle => _preparedAttack?.Playback?.Style ?? "";
	public AttackDefinition CurrentAttack => _currentAttack;
	public bool IsRanged => _currentAttack?.IsRanged ?? false;
	private PreparedAttack _preparedAttack;
	/// <summary>How the running execution warns, resolved once when it starts.</summary>
	private AttackWarning _warning;
	/// <summary>The attacker's movement, which carries an attack that travels (<see cref="AttackDefinition.TravelDistance"/>).</summary>
	[Export] public MovementComponent Movement { get; set; }
	/// <summary>A run that meets a wall within about 60° of head-on ends there; a glancing wall slides it along.</summary>
	private const float WallHeadOnShare = .5f;
	/// <summary>The travel warning's length snaps to this step, so the lane is rebuilt only when it changes visibly.</summary>
	private const float LaneStep = .25f;
	private bool _travelling;
	// A body this run hit but cannot throw aside; the run ends once it is up against it.
	private EnemyBase _runBlocker;
	/// <summary>How squarely ahead, as a cosine, such a body stands to stop the run; one beside the lane is only hit.</summary>
	private const float RunBlockShare = .6f;
	/// <summary>Metres from the runner's centre to such a body's edge at which the run ends: the runner's own radius and a hand's width.</summary>
	private const float RunBlockerGap = .7f;
	/// <summary>How wide dust rolls away where a run meets a wall, in metres.</summary>
	private const float WallImpactRadius = 2f;
	private Vector2[] _lane;
	private float _laneLength;
	/// <summary>The actor's action gate. Unassigned runs attacks without action ownership, phases or hyper-armor.</summary>
	[Export] public ActorActionGateComponent ActionGate { get; set; }
	private ActorActionLease _actionLease;
	public float RecoveryRemaining => IsAttacking ? Mathf.Max(0, (float)_preparedAttack.Duration - _elapsedTime) : 0;
	/// <summary>
	/// True once a shot that holds its aim has reached its clip's <see cref="AttackPlayback.RefireStart"/>: the next shot,
	/// plain or special, may cut the recovery short and start already raised, skipping its action's delay.
	/// </summary>
	public bool CanRefire => IsAttacking && Phase == ActorActionPhase.Recovery
		&& _preparedAttack.Playback is { RefireStart: > 0 } playback && _elapsedTime >= playback.RefireStart * _preparedAttack.Duration;
	public ActorActionPhase Phase => _execution.Phase;
	public void ConfigureRandom(ulong seed) => _random.Seed = seed;
	/// <summary>
	/// A weapon attack reached its contact moment, just before its first contact or projectile: its swing is struck or its
	/// shot loosed, whether or not it hits. An attack cut short in its wind-up never raises it; a cast raises
	/// <see cref="SpellCaster.Released"/> instead.
	/// </summary>
	public event System.Action<AttackIdentity, DamageCredit> ContactReached;

	[Export] public MeleeHitDetector MeleeDetector { get; set; }
	[Export] public MeleeAttackProfile DefaultMeleeContact { get; set; }
	/// <summary>
	/// A weapon baked into the actor's model, mounted on a <see cref="BoneAttachment3D"/> with <c>TrailBase</c> and
	/// <c>TrailTip</c> markers, so melee swooshes trace the blade the clip actually swings. Equipment attached through a
	/// <see cref="BoneAttachmentManager"/> takes precedence; unassigned, swooshes draw their profile's generic arc.
	/// </summary>
	[Export] public Node3D BakedWeapon { get; set; }
	[Export] public bool EffectsEnabled { get; set; } = true;
	[Signal] public delegate void AttackFeedbackEventHandler(string result, float damage);
	/// <summary>Presentation hook (camera impulse, sound) when a contact pauses this execution.</summary>
	[Signal] public delegate void HitStopStartedEventHandler(float duration);
	public string LastResult { get; private set; } = "Ready";
	public float LastDamage { get; private set; }
	public int ContactCount { get; private set; }
	public bool HasCommittedFacing { get; private set; }
	public Vector3 CommittedFacing { get; private set; }
	/// <summary>Seconds of wind-up left before the running attack's contact starts.</summary>
	public float SecondsToContact => IsAttacking ? Mathf.Max(0, (float)_currentAttack.HitWindowStart - _elapsedTime) : 0;
	private Basis _contactBasis;
	private bool _contactEvaluated;
	private bool _swingReleased;
	private bool _blockedContact;
	private MeleeSwoosh _swoosh;
	[Export] public PackedScene DefaultProjectileScene { get; set; }
	[Export] public bool DebugDrawEnabled { get; set; } = false;
	public static bool GlobalDebugDrawEnabled { get; set; } = false;
	/// <summary>
	/// Whether a plain swing (<see cref="IsPlainSwing"/>) draws its ground warning. Off by default: its reach shows in the
	/// attacker's body, so it is read from its wind-up, and only heavy, unblockable, all-around, charging and aimed attacks
	/// and spells warn on the ground, where the warning tells something the body cannot.
	/// </summary>
	[Export] public bool WarnsPlainSwings { get; set; }

	/// <summary>
	/// Maximum distance a melee attack will auto-turn the actor toward a target ("aim assist"), so a
	/// swing connects as long as the target is roughly in front rather than requiring exact facing.
	/// </summary>
	[Export] public float MeleeAimAssistRange { get; set; } = 3.0f;

	/// <summary>
	/// Half-angle, in degrees, of the melee aim-assist cone measured from the actor's forward.
	/// </summary>
	[Export] public float MeleeAimAssistAngle { get; set; } = 90.0f;

	private readonly AttackExecution _execution = new();
	private float _elapsedTime => _execution.Elapsed;
	private AttackDefinition _currentAttack;
	private AttackStats _currentHit;
	/// <summary>Mean damage of the running attack's hit, before the target's armor.</summary>
	public float CurrentMeanDamage => IsAttacking ? (_currentHit.MinDamage + _currentHit.MaxDamage) / 2 : 0;
	private uint _targetMask;

	private ulong _executionSequence = 0;
	public AttackIdentity CurrentExecutionId => new((ulong)GetInstanceId(), _executionSequence);
	/// <summary>The last attack to finish without interruption, so a follow-up only runs after recovery.</summary>
	public AttackIdentity LastCompletedExecutionId { get; private set; }

	// The first release captures the targets and fan; staggered projectiles then leave one by one.
	private bool _releaseStarted;
	private int _projectilesReleased;
	private readonly List<Vector3> _releaseDirections = [];
	// The aimed target alone, or for a volley that spreads, up to one per projectile ordered across the fan.
	private readonly List<Node3D> _releaseTargets = [];
	private Node3D _projectileAimTarget;
	private Vector3 _projectileAimOrigin;
	private Vector3 _projectileAimDirection;
	private float _projectileAimLength;
	public bool IsProjectileAimLocked => IsRanged && HasCommittedFacing;
	private HashSet<Node> _hitTargets = new HashSet<Node>();

	private Node3D _actor;
	private readonly RandomNumberGenerator _random = new();
	/// <summary>Cosmetic only: picks the roll of each release burst.</summary>
	private readonly RandomNumberGenerator _burstRandom = new();
	private int _lastBurstRoll;
	private bool _burstPending;

	public override void _Ready()
	{
		_actor = GetParent<Node3D>();
		ProcessPhysicsPriority = CombatPhysics.Damage;
		AddToGroup("attack_controller");
		_random.Seed = 42;
		SetPhysicsProcess(false);
	}

	/// <summary>
	/// Begins playing an attack with its stats and targeting parameters.
	/// </summary>
	public bool StartAttack(AttackDefinition def, AttackStats hit, uint targetMask)
	{
		return TryPrepareAttack(def, "", 0, out var attack)
			&& StartAttack(attack, hit, targetMask);
	}

	/// <summary>Validate and capture the complete attack before animations, timers or hits start.</summary>
	public bool TryPrepareAttack(AttackDefinition definition, StringName weaponStyle, double duration, out PreparedAttack attack, MeleeAttackProfile weaponContact = null)
	{
		attack = null;
		_actor ??= GetParent<Node3D>();
		if (definition == null || _actor == null) return false;
		StringName style = string.IsNullOrWhiteSpace(definition.AttackStyle) ? weaponStyle : definition.AttackStyle;
		AttackPlayback playback = null;
		if (AnimationComponent != null && !AnimationComponent.TryResolve(style, out playback))
		{
			GD.PushWarning($"{_actor.Name}: missing/invalid attack animation style '{style}' in {AnimationComponent.Profile?.ResourcePath}.");
			return false;
		}
		if (duration == 0) duration = playback?.ClipLength ?? System.Math.Max(definition.HitWindowEnd, definition.HitWindowStart + 0.1f);
		if (!double.IsFinite(duration) || duration <= 0) return false;
		var copy = (AttackDefinition)definition.Duplicate();
		if (copy.Travels && !GodotObject.IsInstanceValid(Movement)) return false;
		if (!copy.IsRanged)
		{
			var contact = definition.MeleeContact ?? weaponContact ?? DefaultMeleeContact;
			if (contact == null || !contact.IsValid || MeleeDetector == null) return false;
			copy.MeleeContact = (MeleeAttackProfile)contact.Duplicate();
		}
		if (playback != null)
		{
			copy.HitWindowStart = (float)duration * playback.ContactStart;
			copy.HitWindowEnd = (float)duration * playback.ContactEnd;
		}
		if (copy.Commit > 0) Commit(copy, (float)duration, copy.Commit * copy.HitWindowStart / (float)duration);
		if (!copy.HasValidImpact(copy.HitWindowStart) || !copy.HasValidFlight(copy.HitWindowStart, duration)) return false;
		if (!Effect.AreValid(copy.Effects)) return false;
		if (!float.IsFinite(copy.ProjectileAimLockDuration) || copy.ProjectileAimLockDuration < 0) return false;
		if (copy.ProjectileAimLockDuration > 0 && (!copy.IsRanged || copy.ProjectileAimLockDuration > copy.HitWindowStart)) return false;
		var feedback = copy.FeedbackProfile?.Capture();
		attack = new PreparedAttack(copy, playback, duration, Feedback: feedback, Effects: copy.Effects ?? [], Credit: DamageCredit.Of(_actor));
		return true;
	}

	/// <summary>
	/// Arms the snapshot from <paramref name="start"/> (a share of <paramref name="duration"/>: the commit point,
	/// <see cref="AttackDefinition.Commit"/> of the wind-up, or 0 for a counter) until its contact ends, joined with any
	/// authored hyper-armor window.
	/// </summary>
	private static void Commit(AttackDefinition attack, float duration, float start)
	{
		float end = Mathf.Min(1, Mathf.Max(attack.HitWindowStart, attack.HitWindowEnd) / duration);
		bool authored = attack.HyperArmorEnd > attack.HyperArmorStart;
		attack.HyperArmorStart = authored ? Mathf.Min(attack.HyperArmorStart, start) : start;
		attack.HyperArmorEnd = authored ? Mathf.Max(attack.HyperArmorEnd, end) : end;
	}

	/// <summary>
	/// Arms the running attack from now until its contact ends, as a counter: hits no longer stop it before contact, only
	/// a poise break does. The snapshot belongs to this execution, so the authored definition is untouched.
	/// </summary>
	public void CommitCurrentAttack()
	{
		if (!IsAttacking || _currentAttack == null) return;
		Commit(_currentAttack, (float)_preparedAttack.Duration, 0);
		ReportProgress();
	}

	/// <summary>Commit an already validated execution snapshot to this actor.</summary>
	public bool StartAttack(PreparedAttack attack, AttackStats hit, uint targetMask, ActorActionLease lease = default)
	{
		if (attack == null || _actor == null) return false;
		var def = attack.Definition;
		Node3D aimTarget = def.ProjectileAimLockDuration > 0 ? FindProjectileAimTarget(def.Range, def.AimingAngle, def.Flight.Lobs) : null;
		if (def.ProjectileAimLockDuration > 0 && aimTarget == null) return false;

		if (_actor is Player { IsDead: true } || _actor is EnemyBase { IsDead: true }) return false;
		if (_execution.IsRunning) return false;
		if (ActionGate != null)
		{
			if (lease.IsValid)
			{
				if (!lease.Kind.IsAttack()
					|| !ActionGate.Adopt(lease, _ => CancelAttack())) return false;
			}
			else if (ActionGate.TryAcquire(ActorActionKind.PrimaryAttack, ActorActionPhase.WindUp,
				_ => CancelAttack(), out lease) != ActorActionRequestResult.Success) return false;
		}
		if (!_execution.TryStart((float)attack.Duration, def.HitWindowStart, def.HitWindowEnd))
		{
			ActionGate?.Release(lease);
			return false;
		}
		_actionLease = lease;
		_executionSequence++;
		_preparedAttack = attack;
		_currentAttack = def;
		// A spell warns as the spell strikes, whatever cast plays it; weapon attacks as their delivery reaches.
		_warning = attack.Spell is { } release ? release.Spell?.Warning(release.Context.Power.Level) ?? default
			: def.IsRanged ? AttackWarning.Aimed(def.Range, def.AimingAngle)
			: WarnsPlainSwings || !IsPlainSwing(def) ? def.MeleeContact.Warning()
			: default;
		_lane = null;
		_currentHit = hit;
		_targetMask = targetMask;

		HasCommittedFacing = false;
		_contactEvaluated = _blockedContact = _swingReleased = false;
		ContactCount = 0;
		LastDamage = 0;
		LastResult = "Preparing";
		if (!def.IsRanged) MeleeDetector.Begin(_actor, def.MeleeContact, targetMask, DebugDrawEnabled || GlobalDebugDrawEnabled);
		ResetRelease();
		_projectileAimTarget = null;
		Indicator?.Clear();
		if (def.ProjectileAimLockDuration > 0)
		{
			_projectileAimTarget = aimTarget;
			UpdateProjectileAim();
		}
		_hitTargets.Clear();
		_runBlocker = null;

		GameDebug.Combat($"{_actor.Name} starting attack: {CurrentStyle} (Ranged: {def.IsRanged})");

		ReportProgress();
		if (CombatTrace.Enabled) CombatTrace.Write(this, "attack.started", ("monster", (_actor as EnemyBase)?.Definition?.DebugName), ("execution", _executionSequence), ("execution_source", GetInstanceId()), ("style", CurrentStyle.ToString()),
			("delivery", TraceDelivery(attack)), ("homing", attack.Spell == null && def.IsRanged && def.HomingTurnRate > 0),
			("contact_start", def.HitWindowStart), ("contact_end", def.HitWindowEnd), ("duration", attack.Duration),
			("traits", def.DefenseTraits.ToString()), ("min_damage", hit.MinDamage), ("max_damage", hit.MaxDamage),
			("poise_damage", def.PoiseDamage), ("facing_lock_lead", def.FacingLockLead), ("hyper_armor", $"{def.HyperArmorStart}-{def.HyperArmorEnd}"));
		if (attack.Playback != null) AnimationComponent.Begin(attack.Playback);
		UpdateIndicator(AttackIndicatorStage.Aiming);
		SetPhysicsProcess(true);
		EmitSignalAttackStarted(def, attack.VoiceCue);
		return true;
	}

	/// <summary>How an execution's contacts arrive: melee, projectiles, or its spell's delivery, "None" for a spell without damage.</summary>
	private static string TraceDelivery(PreparedAttack attack) => attack.Spell != null
		? attack.Spell.Spell?.Delivery?.ToString() ?? "None"
		: (attack.Definition.IsRanged ? DamageDeliveryKind.Projectile : DamageDeliveryKind.DirectMelee).ToString();

	/// <summary>
	/// An ordinary blow whose reach the attacker's own body shows: a guardable melee swing that neither travels (unless
	/// suppressed as a beast lunge) nor strikes all around it.
	/// </summary>
	private static bool IsPlainSwing(AttackDefinition def) => !def.IsRanged && (!def.Travels || def.SuppressWarning)
		&& def.ThreatTier == AttackThreatTier.Normal && def.MeleeContact.Volume != MeleeVolume.Radial;

	/// <summary>
	/// Cancels any active attack and cleans up active hitboxes.
	/// </summary>
	public void CancelAttack() => FinishAttack(true);

	/// <summary>
	/// End the parried execution and stagger its attacker. An uninterruptible window refuses: the parry still stopped the
	/// hit, but only death ends the attack. A boss finishes its attack and staggers after it
	/// (<see cref="ActorActionGateComponent.StaggersAfterAction"/>).
	/// </summary>
	public bool TryInterruptForParry(AttackIdentity execution, float staggerDuration)
	{
		if (!_execution.IsRunning || _preparedAttack == null) return false;
		if (CurrentExecutionId != execution || ActionGate?.IsUnstoppable == true) return false;
		if (ActionGate?.DefersStagger == true) return ActionGate.TryStagger(staggerDuration);

		_actor ??= GetParent<Node3D>();
		CancelAttack();

		if (_actor is IStaggerable staggerable)
		{
			staggerable.TryStagger(staggerDuration);
		}
		else
		{
			ActionGate?.TryStagger(staggerDuration);
		}
		return true;
	}

	private void FinishAttack(bool interrupted)
	{
		if (!_execution.IsRunning) return;
		var identity = CurrentExecutionId;
		StopTravel();
		CloseContact();
		MeleeDetector?.End();
		if (interrupted) ReportFeedback("Interrupted");
		else if (!_currentAttack.IsRanged && ContactCount == 0) ReportFeedback(_blockedContact ? "Obstructed" : "No contact");
		if (CombatTrace.Enabled) CombatTrace.Write(this, "attack.ended", ("execution", _executionSequence), ("interrupted", interrupted), ("contacts", ContactCount), ("result", LastResult));
		FinishedBeforeContact = _elapsedTime < _currentAttack.HitWindowStart;
		_execution.Finish();
		Indicator?.End(identity, interrupted);
		_projectileAimTarget = null;
		ResetRelease();
		ActionGate?.Release(_actionLease);
		_actionLease = ActorActionLease.None;
		_currentAttack = null;
		_preparedAttack = null;
		AnimationComponent?.End();
		SetPhysicsProcess(false);
		if (!interrupted) LastCompletedExecutionId = identity;
		AttackFinished?.Invoke(identity, interrupted);
	}

	public override void _PhysicsProcess(double delta)
	{
		if (!_execution.IsRunning || _currentAttack == null) { SetPhysicsProcess(false); return; }
		// Death ends any attack; a hit or a push only one outside an uninterruptible window.
		bool knocked = ActionGate?.IsUnstoppable != true
			&& (_actor is Player { IsHit: true } || _actor is EnemyBase { MovementComponent.IsPushed: true });
		if (_actor is Player { IsDead: true } || _actor is EnemyBase { IsDead: true } || knocked)
		{
			CancelAttack();
			return;
		}
		// Hit-stop freezes this execution's clock (timing, contact sampling and pose) without slowing anyone else.
		var step = _execution.Advance((float)delta);
		if (step.ClockStopped)
		{
			// The run holds still with the rest of the execution.
			if (_travelling) Movement.SetLocomotionOverride(this, CommittedFacing, 0);
			return;
		}
		float previous = step.PreviousTime;
		// A finished execution reports nothing more, so an uninterruptible window that lasts to the end finishes the attack
		// instead of handing it to a waiting status lock; one that closes earlier ends the attack there.
		if (!step.Completed)
		{
			ReportProgress();
			if (!_execution.IsRunning) return;
		}
		if (_preparedAttack.Playback != null)
			AnimationComponent.Sample(_preparedAttack.Playback, _elapsedTime / _preparedAttack.Duration);

		// A positive lead commits melee facing before contact, so a defender can step out of the swing.
		if (!_currentAttack.IsRanged && !HasCommittedFacing && _elapsedTime >= _currentAttack.HitWindowStart - _currentAttack.FacingLockLead)
			CommitMeleeFacing();
		if (_preparedAttack.Spell == null && !_currentAttack.IsRanged && !_swingReleased
			&& _elapsedTime >= _currentAttack.HitWindowStart - _currentAttack.ReleaseCueLead)
		{
			_swingReleased = true;
			var swing = _preparedAttack;
			EmitSignalAttackReleased(swing.Definition);
			if (!ReferenceEquals(swing, _preparedAttack)) return;
		}
		if (_currentAttack.Travels && !Travel()) return;
		if (EffectsEnabled && _preparedAttack.Playback is { Ground: not null } cue)
		{
			double contact = _preparedAttack.Duration * cue.GroundContact;
			if (previous < contact && _elapsedTime >= contact) PlayGroundImpact(cue);
		}
		if (_preparedAttack.Spell != null)
		{
			if (_currentAttack.IsRanged && _currentAttack.ProjectileAimLockDuration > 0 && !_releaseStarted)
			{
				if (!GodotObject.IsInstanceValid(_projectileAimTarget) || !IsValidAimTarget(_projectileAimTarget))
				{
					CancelAttack();
					return;
				}
				UpdateProjectileAim();
			}
			if (!_releaseStarted && _elapsedTime >= _currentAttack.HitWindowStart)
			{
				_releaseStarted = true;
				var execution = _preparedAttack;
				if (ReleaseSpell(execution.Spell)) EmitSignalAttackReleased(execution.Definition);
				if (!ReferenceEquals(execution, _preparedAttack)) return;
				// The shot replaces its aim lane immediately. Area outlines blend into the burst.
				if (_warning.Shape == AttackWarningShape.Aimed) Indicator?.Clear();
				else
				{
					UpdateIndicator(AttackIndicatorStage.Released);
					Indicator?.End(CurrentExecutionId, false);
				}
			}
		}
		else if (_currentAttack.IsRanged)
		{
			if (_currentAttack.ProjectileAimLockDuration > 0 && !_releaseStarted)
			{
				if (!GodotObject.IsInstanceValid(_projectileAimTarget) || !IsValidAimTarget(_projectileAimTarget))
				{
					CancelAttack();
					return;
				}
				UpdateProjectileAim();
			}
			if (_elapsedTime >= _currentAttack.HitWindowStart)
			{
				if (!_releaseStarted)
				{
					_releaseStarted = true;
					ContactReached?.Invoke(CurrentExecutionId, _preparedAttack.Credit);
					BeginRelease();
				}
				ReleaseDueProjectiles();
			}
		}
		else if (_elapsedTime >= _currentAttack.HitWindowStart && previous <= _currentAttack.HitWindowEnd
			&& (!_contactEvaluated || previous < _currentAttack.HitWindowEnd))
		{
			// Interval intersection, not just the current timestamp: even a whole skipped window queries once.
			if (!HasCommittedFacing) CommitMeleeFacing();
			var profile = _currentAttack.MeleeContact;
			var frame = new Transform3D(_contactBasis, _actor.GlobalPosition + Vector3.Up * profile.CenterHeight);
			var execution = _preparedAttack;
			if (!_contactEvaluated && CombatTrace.Enabled && _actor is Player) TraceCrowd(profile.Reach);
			if (!_contactEvaluated) ContactReached?.Invoke(CurrentExecutionId, _preparedAttack.Credit);
			Node3D touched = null;
			foreach (var target in MeleeDetector.Sample(frame).OrderBy(node =>
				(node is HurtBoxComponent ? node.GetParent() : node).GetInstanceId()))
			{
				touched ??= target as Node3D;
				ApplyMeleeContact(target);
				if (!ReferenceEquals(execution, _preparedAttack)) return;
			}
			_blockedContact |= MeleeDetector.BlockedContacts > 0;
			bool firstContact = !_contactEvaluated;
			_contactEvaluated = true;
				bool swooshTriggered = false;
				bool followsWeapon = false;
				string swooshReason = "";
				if (firstContact) _burstPending = EffectsEnabled && profile.ReleaseBurstScene != null;
				// A leap shows its marks where it lands on someone, or where it ends, not where it left the ground.
				if (_burstPending && (!_currentAttack.Travels || touched != null || _elapsedTime >= _currentAttack.HitWindowEnd))
				{
					_burstPending = false;
					if (!(-_contactBasis.Z).TryNormalizeHorizontal(out Vector3 forward)) forward = Vector3.Forward;
					// On the near side of whoever was struck, or in the middle of an empty swing.
					float ahead = GodotObject.IsInstanceValid(touched)
						? Mathf.Clamp((touched.GlobalPosition - _actor.GlobalPosition).Dot(forward) - .25f, profile.Reach * .3f, profile.Reach)
						: profile.Reach * .55f;
					PlayReleaseBurst(profile, _actor.GlobalPosition + Vector3.Up * profile.CenterHeight + forward * ahead, forward);
				}
				if (EffectsEnabled && profile.SwooshScene != null)
			{
				if (_swoosh == null)
				{
					_swoosh = ScenePool.Spawn<MeleeSwoosh>(profile.SwooshScene, GetTree().CurrentScene ?? _actor.GetParent());
					_swoosh.Initialize(frame, profile.Reach, FindWeaponInstance());
				}
				SampleSwoosh(frame, previous);
					swooshTriggered = GodotObject.IsInstanceValid(_swoosh);
					followsWeapon = swooshTriggered && _swoosh.FollowsWeapon;
			}
				else swooshReason = EffectsEnabled ? "not_configured" : "effects_disabled";
				if (CombatTrace.Enabled) CombatTrace.Write(this, "effect.melee_swoosh", ("execution", _executionSequence),
					("scene", profile.SwooshScene?.ResourcePath ?? ""), ("reach", profile.Reach),
						("follows_weapon", followsWeapon),
						("samples", swooshTriggered ? _swoosh.TrailSampleCount : 0),
						("has_geometry", swooshTriggered && _swoosh.Mesh?.GetSurfaceCount() > 0),
						("triggered", swooshTriggered), ("reason", swooshReason));
		}
		if (!_releaseStarted)
		{
			if (_elapsedTime >= _currentAttack.HitWindowStart) Indicator?.Clear();
			else UpdateIndicator(HasCommittedFacing ? AttackIndicatorStage.Committed : AttackIndicatorStage.Aiming);
		}
		if (!_currentAttack.IsRanged && _elapsedTime >= _currentAttack.HitWindowEnd) CloseContact();
		if (step.Completed) FinishAttack(false);
	}

	/// <summary>
	/// Trace the blade through the poses of this tick's slice of the contact window, keeping collision independent of
	/// animation geometry. One pose per animation key is enough: the swoosh curves through them, and denser poses only
	/// trace the clip's linear interpolation between keys. A tick that crosses one key or less uses the pose it already set.
	/// </summary>
	private void SampleSwoosh(Transform3D frame, float previous)
	{
		float start = _currentAttack.HitWindowStart, end = _currentAttack.HitWindowEnd;
		float window = Mathf.Max(.0001f, end - start);
		var playback = _preparedAttack.Playback;
		if (!_swoosh.FollowsWeapon || playback == null)
		{
			_swoosh.Sample(frame, (_elapsedTime - start) / window);
			return;
		}
		double duration = _preparedAttack.Duration;
		float from = Mathf.Max(previous, start), to = Mathf.Min(_elapsedTime, end);
		int steps = Mathf.Clamp(Mathf.CeilToInt((float)playback.KeysBetween(from / duration, to / duration)), 1, 32);
		// The tick already posed the actor at its own time; any other sample poses it there again afterwards.
		bool posed = true;
		for (int i = _swoosh.TrailSampleCount == 0 ? 0 : 1; i <= steps; i++)
		{
			float time = i == steps ? to : Mathf.Lerp(from, to, (float)i / steps);
			if (time != _elapsedTime || !posed)
			{
				AnimationComponent.Sample(playback, time / duration);
				posed = time == _elapsedTime;
			}
			_swoosh.Sample(frame, (time - start) / window);
		}
		if (posed) return;
		AnimationComponent.Sample(playback, _elapsedTime / duration);
		_swoosh.RefreshWeaponPose();
	}

	private void CloseContact()
	{
		MeleeDetector?.CloseWindow();
		if (GodotObject.IsInstanceValid(_swoosh)) _swoosh.Finish();
		_swoosh = null;
	}

	/// <summary>
	/// Carry a travelling attack along its committed facing while its contact window is open, so its contact moves with
	/// the attacker; outside the window it holds still. False when the run met a wall head-on, or a body it cannot throw aside: that ends the attack and
	/// staggers the attacker for the definition's <see cref="AttackDefinition.WallImpactStagger"/>.
	/// </summary>
	private bool Travel()
	{
		var attack = _currentAttack;
		if (_travelling && (MetWallHeadOn() || MetBlocker()))
		{
			if (CombatTrace.Enabled) CombatTrace.Write(this, "attack.wall_impact", ("execution", _executionSequence));
			attack.WallImpact?.Play(_actor, _actor.GlobalPosition, WallImpactRadius);
			CancelAttack();
			if (attack.WallImpactStagger > 0)
			{
				if (_actor is IStaggerable staggerable) staggerable.TryStagger(attack.WallImpactStagger);
				else ActionGate?.TryStagger(attack.WallImpactStagger);
			}
			return false;
		}
		if (_elapsedTime < attack.HitWindowStart || _elapsedTime >= attack.HitWindowEnd)
		{
			StopTravel();
			return true;
		}
		if (!_travelling)
		{
			_travelling = true;
			TravelStarted?.Invoke(CommittedFacing);
		}
		float window = Mathf.Max(attack.HitWindowEnd - attack.HitWindowStart, .01f);
		Movement.SetLocomotionOverride(this, CommittedFacing, attack.TravelDistance / window);
		return true;
	}

	/// <summary>Play the floor impact once, even on a miss. Keep a forward smash on this side of a wall.</summary>
	private void PlayGroundImpact(AttackPlayback cue)
	{
		Vector3 origin = _actor.GlobalPosition;
		Vector3 forward = HasCommittedFacing ? CommittedFacing : GetActorForward();
		if (cue.GroundOffset > 0)
		{
			float clear = WorldSight.ClearDistance(_actor.GetWorld3D(), origin + Vector3.Up * MeleeAttackProfile.BlockingHeight,
				forward, cue.GroundOffset + .1f);
			origin += forward * Mathf.Clamp(clear - .1f, 0, cue.GroundOffset);
		}
		cue.Ground.Play(_actor, origin, cue.GroundRadius);
	}

	/// <summary>Show the contact's bursts, each turned by a roll of its own from a separate stream, so no combat draw shifts.</summary>
	private void PlayReleaseBurst(MeleeAttackProfile profile, Vector3 position, Vector3 forward)
	{
		for (int i = 0; i < profile.ReleaseBurstCount; i++)
		{
			if (ScenePool.SpawnAt<Node3D>(profile.ReleaseBurstScene, _actor, position) is not { } burst) return;
			float roll = 0;
			if (burst is PooledVfxBurst { Rolls: { Length: > 0 } rolls })
			{
				_lastBurstRoll = (_lastBurstRoll + _burstRandom.RandiRange(Mathf.Min(1, rolls.Length - 1), rolls.Length - 1)) % rolls.Length;
				roll = rolls[_lastBurstRoll];
			}
			// Set whole, never turned further: the pool hands the same burst out again with its last pose.
			burst.GlobalBasis = Basis.LookingAt(forward, Vector3.Up) * new Basis(Vector3.Back, Mathf.DegToRad(roll))
				* Basis.FromScale(Vector3.One * profile.ReleaseBurstScale);
			burst.ResetPhysicsInterpolation();
		}
	}

	private void StopTravel()
	{
		if (!_travelling) return;
		_travelling = false;
		if (GodotObject.IsInstanceValid(Movement)) Movement.ClearLocomotionOverride(this);
		TravelEnded?.Invoke();
	}

	/// <summary>Whether the last move met solid level geometry head-on; bodies (the hero, other monsters) never stop a run.</summary>
	private bool MetWallHeadOn()
	{
		if (_actor is not CharacterBody3D body || !body.IsOnWall()) return false;
		for (int i = 0, count = body.GetSlideCollisionCount(); i < count; i++)
		{
			var collision = body.GetSlideCollision(i);
			if (collision.GetCollider() is not CharacterBody3D && collision.GetNormal().Dot(-CommittedFacing) > WallHeadOnShare) return true;
		}
		return false;
	}

	/// <summary>Whether the run is up against the body ahead that it could not throw aside.</summary>
	private bool MetBlocker()
	{
		if (!GodotObject.IsInstanceValid(_runBlocker)) return false;
		Vector3 toBlocker = _runBlocker.GlobalPosition - _actor.GlobalPosition;
		return toBlocker.TryNormalizeHorizontal(out var direction) && direction.Dot(CommittedFacing) > RunBlockShare
			&& _runBlocker.GlobalPosition.HorizontalDistanceTo(_actor.GlobalPosition) < _runBlocker.BodyRadius + RunBlockerGap;
	}

	/// <summary>
	/// The contact footprint swept forward along the run, cut short at the first wall, so a travelling attack warns of
	/// everywhere it can land rather than only where its contact starts. Rebuilt only when its length changes by a step.
	/// </summary>
	private Vector2[] TravelLane(Vector3 origin, Vector3 direction)
	{
		float reach = _currentAttack.MeleeContact.Reach;
		float clear = WorldSight.ClearDistance(_actor.GetWorld3D(), origin + Vector3.Up * MeleeAttackProfile.BlockingHeight,
			direction, reach + _currentAttack.TravelDistance);
		float length = Mathf.Snapped(Mathf.Max(0, clear - reach), LaneStep);
		if (_lane != null && Mathf.IsEqualApprox(length, _laneLength)) return _lane;
		_laneLength = length;
		Vector2[] footprint = _warning.Footprint;
		int count = footprint.Length;
		var points = new Vector2[count * 2];
		for (int i = 0; i < count; i++)
		{
			points[i] = footprint[i];
			points[count + i] = footprint[i] + new Vector2(0, -length);
		}
		// The hull comes back closed, its first point repeated at the end.
		var hull = Geometry2D.ConvexHull(points);
		_lane = hull[..^1];
		return _lane;
	}

	/// <summary>
	/// Build the execution's <see cref="AttackWarning"/> from its current tracking or already captured release data: an
	/// aimed warning tracks its target like a shot, as a cone while it aims and a lane once committed; a circle or footprint
	/// lies around the attacker, and a travelling attack's footprint covers its whole run.
	/// </summary>
	private void UpdateIndicator(AttackIndicatorStage stage)
	{
		if (Indicator == null || _currentAttack == null || _warning.Shape == AttackWarningShape.None) return;
		if (!Indicator.Enabled || (_actor is EnemyBase { Invisibility.IsInvisible: true })
			|| (_actor is EnemyBase { IsPossessed: true })) { Indicator.Clear(); return; }
		bool aimed = _warning.Shape == AttackWarningShape.Aimed;
		Vector3 origin = _actor.GlobalPosition;
		Vector3 direction = HasCommittedFacing ? CommittedFacing : GetActorForward();
		float length = _warning.Reach;
		Vector3[] directions = null;
		bool sweeps = !aimed && _currentAttack.Travels && stage is AttackIndicatorStage.Aiming or AttackIndicatorStage.Committed;
		Vector2[] footprint = sweeps ? TravelLane(origin, direction) : _warning.Footprint;
		var shape = _warning.Shape switch
		{
			AttackWarningShape.Aimed when stage == AttackIndicatorStage.Aiming && _warning.AimHalfAngleDegrees > 0 => AttackIndicatorShape.Cone,
			AttackWarningShape.Aimed => AttackIndicatorShape.Line,
			AttackWarningShape.Circle when !sweeps => AttackIndicatorShape.Circle,
			_ => AttackIndicatorShape.Footprint
		};
		if (aimed)
		{
			Node3D warningTarget;
			if (IsProjectileAimLocked)
			{
				origin = _projectileAimOrigin;
				direction = _projectileAimDirection;
				warningTarget = _projectileAimTarget;
			}
			else if (_releaseStarted && _releaseDirections.Count > 0)
			{
				direction = _releaseDirections[0];
				warningTarget = _releaseTargets.Count > 0 ? _releaseTargets[0] : null;
			}
			else
			{
				warningTarget = FindReleaseTarget(length, _warning.AimHalfAngleDegrees, out float fallbackHeight, _currentAttack.Flight.Lobs);
				origin = GetProjectileOrigin();
				if (warningTarget != null) direction = GetDirectionToTarget(origin, warningTarget, fallbackHeight);
			}
			if (!CombatAllegiance.IsMonsterHostile(_actor) || warningTarget is not { } target || !GodotObject.IsInstanceValid(target)
				|| !target.IsInGroup(CombatAllegiance.PlayerGroup) || (_actor as EnemyBase)?.Invisibility?.IsInvisible == true)
			{ Indicator.Clear(); return; }
			length = Mathf.Min(length, WorldSight.ClearDistance(_actor.GetWorld3D(), origin, direction, length));
			if (length <= 0.05f || origin.DistanceTo(target.GlobalPosition) > length + 0.1f)
			{ Indicator.Clear(); return; }
			// Aim-locked fans also retain only the lanes that have yet to fire.
			directions = _releaseStarted
				? _releaseDirections.Skip(_projectilesReleased).ToArray()
				: GetProjectileDirections(direction).ToArray();
		}
		float aimProgress = 1;
		if (aimed && stage == AttackIndicatorStage.Aiming)
		{
			float lockTime = _currentAttack.HitWindowStart - _currentAttack.ProjectileAimLockDuration;
			aimProgress = lockTime > 0 ? Mathf.Clamp(_elapsedTime / lockTime, 0, 1) : 1;
		}
		Indicator.Present(new AttackIndicatorFrame(CurrentExecutionId, stage, _currentAttack.ThreatTier,
			shape, origin, direction, length, footprint, directions, aimProgress, _warning.AimHalfAngleDegrees));
	}

	private void CommitMeleeFacing()
	{
		CommittedFacing = GetActorForward();
		_contactBasis = Basis.LookingAt(CommittedFacing, Vector3.Up);
		HasCommittedFacing = true;
		if (CombatTrace.Enabled) CombatTrace.Write(this, "attack.facing_committed", ("execution", _executionSequence),
			("elapsed", _elapsedTime), ("facing", CombatTrace.Vector(CommittedFacing)));
	}

	/// <summary>Publish the phase and hyper-armor state of the current elapsed time to the action gate.</summary>
	private void ReportProgress()
	{
		ActionGate?.ReportPhase(_actionLease, Phase);
		bool armored = _currentAttack.IsHyperArmoredAt(_elapsedTime / (float)_preparedAttack.Duration);
		ActionGate?.ReportHyperArmor(_actionLease, armored, !_currentAttack.Interruptible);
	}

	/// <summary>
	/// Traces how many living monsters stand within <paramref name="reach"/> of the hero all around as a swing's contact
	/// opens: the crowd its arc picks from, which <c>simulate.py calibrate</c> fits the balance model's cleave to.
	/// </summary>
	private void TraceCrowd(float reach)
	{
		CombatAllegiance.CollectHostileCandidates(GetTree(), _actor, _hostileBuffer);
		int crowd = _hostileBuffer.Count(target => target is EnemyBase && IsValidAimTarget(target)
			&& AreaSpellTargets.Reaches(target, _actor.GlobalPosition, reach));
		CombatTrace.Write(this, "attack.crowd", ("execution", _executionSequence), ("execution_source", GetInstanceId()),
			("in_reach", crowd));
	}

	private void ApplyMeleeContact(Node3D target)
	{
		Node owner = target is HurtBoxComponent ? target.GetParent() : target;
		if (!_hitTargets.Add(owner)) return;
		if (target is HurtBoxComponent { HealthComponent: { IsDead: true } }) return;
		ContactCount++;
		var (damage, critical) = _currentHit.Roll(_random, out var bonuses);
		if (CombatTrace.Enabled) CombatTrace.Write(this, "attack.contact", ("execution", _executionSequence), ("execution_source", GetInstanceId()),
			("target", CombatTrace.Identity(target)), ("critical", critical), ("raw_damage", damage));

		Vector3 incomingDir = CommittedFacing;
		if (target != null && _actor != null)
		{
			Vector3 offset = target.GlobalPosition - _actor.GlobalPosition;
			offset.Y = 0;
			if (offset.LengthSquared() > 0.0001f)
			{
				incomingDir = offset.Normalized();
			}
		}

		var traits = _currentAttack?.DefenseTraits ?? (AttackDefenseTraits.Dodgeable | AttackDefenseTraits.Guardable | AttackDefenseTraits.Parryable);
		var context = new DamageContext
		{
			ExecutionId = CurrentExecutionId,
			Payment = _currentHit.Payment,
			SourceNode = this,
			OwnerNode = _actor,
			Credit = _preparedAttack.Credit,
			Faction = HurtBoxComponent.GetDamageSource(_actor),
			Amount = damage,
			Random = _random,
			IncomingDirection = incomingDir,
			DefenseTraits = traits,
			DeliveryKind = DamageDeliveryKind.DirectMelee,
			Element = _currentAttack.Element,
			Bonuses = bonuses,
			Impact = _currentAttack.Impact,
			PushDirection = _currentAttack.ThrowsAside ? ThrowAside(incomingDir) : null,
			Critical = critical,
			Blunt = _currentAttack.Blunt,
			SwingDirection = SwingDirection(),
			Feedback = _preparedAttack.Feedback,
			LandedBlow = _currentAttack.LandedBlow
		};
		context = new ContactPayload(_preparedAttack.Effects).Carry(context);

		if (_currentAttack.ThrowsAside && owner is EnemyBase { MovementComponent.ResistsKnockback: true } blocker) _runBlocker = blocker;

		if (target is ICombatDamageable combatDamageable)
		{
			var result = combatDamageable.ResolveDamage(in context);
			ReportFeedback(result.Outcome.ToString(), result.Amount);
			if (result.Outcome == DamageOutcome.Damaged) ContactDamaged?.Invoke(target, result.Amount, _random);
			if (result.Outcome is DamageOutcome.Damaged or DamageOutcome.Blocked or DamageOutcome.GuardBroken)
				StartHitStop(result.HitStopScale);
		}
		else if (target is IDamageable damageable)
		{
			damageable.TakeDamage(damage, incomingDir, _actor);
			ReportFeedback("Contact", damage);
		}
	}

	/// <summary>The slice of the contact window, from its start, over which the blade's direction is read.</summary>
	private const float SwingSlice = .4f;
	private ulong _swingExecution = ulong.MaxValue;
	private Vector3 _swingDirection;

	/// <summary>
	/// The way the blade's tip travels as this swing's contact opens, read once per swing from the attack's own poses. Zero
	/// for an attack without a marked blade.
	/// </summary>
	private Vector3 SwingDirection()
	{
		if (_swingExecution == _executionSequence) return _swingDirection;
		_swingExecution = _executionSequence;
		_swingDirection = Vector3.Zero;
		var playback = _preparedAttack.Playback;
		if (!EffectsEnabled || playback == null || AnimationComponent == null
			|| FindWeaponInstance()?.FindChild("TrailTip", true, false) is not Marker3D tip) return _swingDirection;
		var mount = tip.GetAncestorOrNull<BoneAttachment3D>();
		double duration = _preparedAttack.Duration;
		float start = _currentAttack.HitWindowStart, end = Mathf.Lerp(start, _currentAttack.HitWindowEnd, SwingSlice);
		Vector3 TipAt(double time)
		{
			AnimationComponent.Sample(playback, time / duration);
			mount?.OnSkeletonUpdate();
			return tip.GlobalPosition;
		}
		Vector3 from = TipAt(start), to = TipAt(end);
		// Pose the actor back at the swing's own time.
		TipAt(_elapsedTime);
		Vector3 travel = to - from;
		return _swingDirection = travel.LengthSquared() > .01f ? travel.Normalized() : Vector3.Zero;
	}

	/// <summary>Sideways off the run, toward the side <paramref name="toTarget"/> lies on; dead ahead goes right.</summary>
	private Vector3 ThrowAside(Vector3 toTarget)
	{
		Vector3 right = CommittedFacing.Cross(Vector3.Up);
		return toTarget.Dot(right) >= 0 ? right : -right;
	}

	/// <summary>
	/// Pause this execution once per swing; later contacts in the same swing do not extend it. A contact whose resolution
	/// ended the swing (a hold or death applied to the attacker, such as the Vigil Eye's paralysis) has nothing to pause.
	/// </summary>
	private void StartHitStop(float scale)
	{
		if (_currentAttack == null || !_execution.IsRunning) return;
		float requestedDuration = _currentAttack.HitStopDuration * scale;
		bool started = _execution.IsRunning && requestedDuration > 0 && _execution.TryStartHitStop(requestedDuration);
		if (CombatTrace.Enabled) CombatTrace.Write(this, "effect.hit_stop", ("execution", _executionSequence),
			("requested_duration", requestedDuration), ("duration", started ? requestedDuration : 0),
			("triggered", started));
		if (started) EmitSignalHitStopStarted(requestedDuration);
	}

	private void ReportFeedback(string result, float damage = 0)
	{
		LastResult = result; LastDamage = damage;
		EmitSignalAttackFeedback(result, damage);
	}

	public override void _ExitTree() => CancelAttack();

	private PackedScene CurrentProjectileScene => _currentAttack.ProjectileScene ?? DefaultProjectileScene;

	private void ResetRelease()
	{
		_releaseStarted = false;
		_projectilesReleased = 0;
		_releaseDirections.Clear();
		_releaseTargets.Clear();
	}

	/// <summary>
	/// Capture the release once per execution: the aim target (also the homing target, with the others a spreading volley
	/// takes), the fan of directions and the cast/muzzle effects.
	/// </summary>
	private void BeginRelease()
	{
		PackedScene scene = CurrentProjectileScene;
		if (scene == null)
		{
			GD.PushError($"{Name} cannot spawn projectile without a projectile scene.");
			return;
		}

		Vector3 origin = IsProjectileAimLocked ? _projectileAimOrigin : GetProjectileOrigin();
		Vector3 aimedDirection;
		if (IsProjectileAimLocked)
		{
			aimedDirection = _projectileAimDirection;
			if (_projectileAimTarget != null) _releaseTargets.Add(_projectileAimTarget);
		}
		else
		{
			Node3D aimed = FindReleaseTarget(_currentAttack.Range, _currentAttack.AimingAngle, out float fallbackHeight, _currentAttack.Flight.Lobs);
			aimedDirection = aimed != null ? GetDirectionToTarget(origin, aimed, fallbackHeight) : GetActorForward();
			if (aimed != null) CaptureSpreadTargets(aimed, aimedDirection);
		}
		ScenePool.SpawnAt<Node3D>(_currentAttack.CastEffectScene, _actor, _actor.GlobalPosition, GetActorForward());
		ScenePool.SpawnAt<Node3D>(_currentAttack.MuzzleEffectScene, _actor, origin, aimedDirection);
		_releaseDirections.AddRange(GetProjectileDirections(aimedDirection));
	}

	/// <summary>
	/// Casts the attack's spell once at its contact time; a spell freed with its focus no longer casts. Like a projectile,
	/// the cast rolls from its own seeded stream, so its lingering contacts never shift this controller's later draws.
	/// </summary>
	private bool ReleaseSpell(SpellRelease release)
	{
		ScenePool.SpawnAt<Node3D>(_currentAttack.CastEffectScene, _actor, _actor.GlobalPosition, GetActorForward());
		var random = new RandomNumberGenerator { Seed = _random.Randi() };
		var context = release.Context with { Parent = CurrentExecutionId };
		Node3D muzzle = EffectsEnabled ? FindMuzzlePoint() : null;
		Vector3? flareOrigin = muzzle == null ? null : VisualMotion?.UnshiftedWorldPosition(muzzle) ?? muzzle.GlobalPosition;
		bool cast = release.Spell is GodotObject spell && GodotObject.IsInstanceValid(spell)
			&& release.Revalidate?.Invoke(context) != false
			&& release.Caster.Release(release, in context, random, EffectsEnabled, flareOrigin);
		ReportFeedback(cast ? "Cast" : "Fizzled");
		if (CombatTrace.Enabled) CombatTrace.Write(this, "attack.spell_released", ("execution", context.Parent.Sequence),
			("execution_source", context.Parent.SourceInstanceId), ("spell", release.Spell?.DisplayName ?? ""), ("level", release.Context.Power.Level),
			("cast", cast));
		return cast;
	}

	/// <summary>
	/// Spawn every captured projectile whose staggered release time has passed, so a tick that skips several
	/// release times still fires each of them. Cancelling the attack discards the rest.
	/// </summary>
	private void ReleaseDueProjectiles()
	{
		int before = _projectilesReleased;
		var execution = _preparedAttack;
		while (_projectilesReleased < _releaseDirections.Count
			&& _elapsedTime >= _currentAttack.HitWindowStart + _projectilesReleased * _currentAttack.ProjectileStagger)
		{
			SpawnProjectile(_projectilesReleased, _releaseDirections[_projectilesReleased]);
			_projectilesReleased++;
			if (_projectilesReleased == 1) EmitSignalAttackReleased(execution.Definition);
			if (!ReferenceEquals(execution, _preparedAttack)) return;
		}
		if (_projectilesReleased == before) return;
		if (_projectilesReleased == _releaseDirections.Count) Indicator?.Clear();
		else UpdateIndicator(AttackIndicatorStage.Committed);
	}

	/// <summary>
	/// The release's targets: <paramref name="aimed"/>, and for a volley that spreads (<see cref="AttackDefinition.SpreadsOverTargets"/>)
	/// the next hostiles in aiming order up to one per projectile, sorted across the fan so no two projectiles cross.
	/// </summary>
	private void CaptureSpreadTargets(Node3D aimed, Vector3 aimedDirection)
	{
		_releaseTargets.Add(aimed);
		int count = Mathf.Max(1, _currentAttack.ProjectileCount);
		if (!_currentAttack.SpreadsOverTargets || count == 1) return;
		foreach (Node3D candidate in OrderedHostileTargets(_currentAttack.Range, _currentAttack.AimingAngle, overCover: false))
		{
			if (_releaseTargets.Count >= count) break;
			if (candidate != aimed) _releaseTargets.Add(candidate);
		}
		// The fan opens from the clockwise edge (GetProjectileDirections), so order the targets the same way.
		Vector3 from = _actor.GlobalPosition;
		_releaseTargets.Sort((a, b) => SignedAimAngle(a).CompareTo(SignedAimAngle(b)));
		float SignedAimAngle(Node3D target) => aimedDirection.SignedAngleTo((target.GlobalPosition - from) with { Y = 0 }, Vector3.Up);
	}

	/// <summary>
	/// A staggered projectile leaves from the current muzzle; an aim-locked shot keeps its committed origin. Projectile
	/// <paramref name="index"/> homes on its share of the release's targets; one that died since the release is replaced by
	/// the best target left.
	/// </summary>
	private void SpawnProjectile(int index, Vector3 direction)
	{
		Node3D target = null;
		if (_releaseTargets.Count > 0)
		{
			int slot = index * _releaseTargets.Count / _releaseDirections.Count;
			if (!IsProjectileAimLocked && _releaseTargets[slot] != null && !IsValidAimTarget(_releaseTargets[slot]))
				_releaseTargets[slot] = FindReleaseTarget(_currentAttack.Range, _currentAttack.AimingAngle, out _, _currentAttack.Flight.Lobs);
			target = _releaseTargets[slot];
		}
		Vector3 origin = IsProjectileAimLocked ? _projectileAimOrigin : GetProjectileOrigin();
		Projectile projectile = ScenePool.Spawn<Projectile>(CurrentProjectileScene, (GetTree().CurrentScene ?? _actor.GetParent()));
		ApplyProjectileOverrides(projectile);
		projectile.Initialize(
			origin,
			direction,
			_currentAttack.ProjectileSpeed,
			_currentAttack.Range,
			_currentHit.Scaled(_currentAttack.ProjectileDamageScale),
				_actor, _currentAttack.DefenseTraits, _currentAttack.AreaDefenseTraits, _random.Randi(), CurrentExecutionId,
				_preparedAttack.Feedback, new ContactPayload(_preparedAttack.Effects), credit: _preparedAttack.Credit);
		projectile.ConfigureFlight(_currentAttack.Flight, target);

		GameDebug.Combat($"{_actor.Name} spawned projectile flying {direction}");
	}

	private void ApplyProjectileOverrides(Projectile projectile)
	{
		projectile.Impact = _currentAttack.Impact;
		projectile.Element = _currentAttack.Element;
		projectile.ManaOnHit = _currentAttack.ManaOnHit;
		projectile.PierceCount = _currentAttack.ProjectilePierceCount;
	}

	private Vector3 GetProjectileOrigin()
	{
		Node3D muzzle = FindMuzzlePoint();
		if (muzzle != null)
		{
			return VisualMotion?.UnshiftedWorldPosition(muzzle) ?? muzzle.GlobalPosition;
		}

		return _actor.GlobalPosition - _actor.GlobalTransform.Basis.Z * 1.0f + Vector3.Up * 1.2f;
	}

	private IEnumerable<Vector3> GetProjectileDirections(Vector3 aimedDirection)
	{
		int count = Mathf.Max(1, _currentAttack.ProjectileCount);

		if (_currentAttack.ProjectilePattern == ProjectilePattern.Spread && count > 1)
		{
			float startAngle = -_currentAttack.SpreadAngle * 0.5f;
			float step = _currentAttack.SpreadAngle / (count - 1);
			for (int i = 0; i < count; i++)
			{
				yield return RotateHorizontal(aimedDirection, startAngle + step * i);
			}
			yield break;
		}

		yield return aimedDirection;
	}

	private Vector3 RotateHorizontal(Vector3 direction, float degrees)
	{
		return direction.Rotated(Vector3.Up, Mathf.DegToRad(degrees)).Normalized();
	}

	private Node3D FindWeaponInstance()
	{
		var attachmentManager = _actor.GetNodeOrNull<BoneAttachmentManager>("BoneAttachmentManager");
		if (attachmentManager?.AttachmentNodes == null)
		{
			return BakedWeapon;
		}

		AttachmentType[] preferredTypes =
		{
			AttachmentType.OneHandedWeapon,
			AttachmentType.TwoHandedWeapon,
			AttachmentType.OffhandWeapon,
		};

		foreach (var attachmentType in preferredTypes)
		{
			if (!attachmentManager.AttachmentNodes.TryGetValue(attachmentType, out var attachment)
				|| attachment == null
				|| !attachment.Visible
				|| attachment.GetChildCount() == 0)
			{
				continue;
			}

			var child = attachment.GetChild<Node3D>(0);
			if (child != null)
			{
				return child;
			}
		}

		return BakedWeapon;
	}

	private Node3D FindMuzzlePoint()
	{
		Node3D weapon = FindWeaponInstance();
		if (weapon != null)
		{
			var muzzle = weapon.FindChild("Muzzle") as Node3D ?? weapon.FindChild("MuzzlePoint") as Node3D;
			if (muzzle != null) return muzzle;
		}
		return null;
	}

	/// <summary>
	/// The release-time aim target: the opponent nearest the actor's facing inside the aiming cone, range and line
	/// of sight (a lob aims <paramref name="overCover"/>), else, for the player, the nearest such damageable object.
	/// Null aims along the actor's facing.
	/// </summary>
	private Node3D FindReleaseTarget(float range, float aimingAngle, out float fallbackHeight, bool overCover = false)
	{
		fallbackHeight = 1.0f;

		var target = FindHostileTarget(range, aimingAngle, overCover);
		if (target != null || !_actor.IsInGroup(CombatAllegiance.PlayerGroup)) return target;

		fallbackHeight = 0.5f;
		return GetTree().GetNodesInGroup(CombatAllegiance.DamageableGroup).OfType<Node3D>()
			.Where(node => node is IDamageable
				&& IsValidAimTarget(node)
				&& (node is not EnemyBase || CombatAllegiance.AreHostile(_actor, node))
				&& TestLineOfSight(node, range, aimingAngle, overCover))
			.OrderBy(GetAimAngle)
			.ThenBy(node => _actor.GlobalPosition.DistanceTo(node.GlobalPosition))
			.FirstOrDefault();
	}

	private Node3D FindHostileTarget(float range, float aimingAngle, bool overCover) =>
		OrderedHostileTargets(range, aimingAngle, overCover).FirstOrDefault();

	/// <summary>Hostiles in range, cone and sight, nearest to the actor's facing first, then nearest.</summary>
	private IEnumerable<Node3D> OrderedHostileTargets(float range, float aimingAngle, bool overCover)
	{
		CombatAllegiance.CollectHostileCandidates(GetTree(), _actor, _hostileBuffer);
		return _hostileBuffer
			.Where(candidate => IsValidAimTarget(candidate) && TestLineOfSight(candidate, range, aimingAngle, overCover))
			.OrderBy(IsLastResort)
			.ThenBy(GetAimAngle)
			.ThenBy(candidate => _actor.GlobalPosition.DistanceSquaredTo(candidate.GlobalPosition));
	}

	/// <summary>Keep the AI's chosen target when available; never switch targets after accepting an aimed shot.</summary>
	private Node3D FindProjectileAimTarget(float range, float aimingAngle, bool overCover = false)
	{
		if (_actor is EnemyBase enemy && GodotObject.IsInstanceValid(enemy.EnemyBehaviorComponent?.Target))
		{
			var target = enemy.EnemyBehaviorComponent.Target;
			// The strategy already chose this target; wind-up turns toward it even before the body has rotated.
			return CombatAllegiance.AreHostile(_actor, target) && TestLineOfSight(target, range, 180, overCover) ? target : null;
		}
		return FindHostileTarget(range, aimingAngle, overCover);
	}

	/// <summary>One gameplay clock owns tracking, commitment and release; presentation never supplies aim.</summary>
	private void UpdateProjectileAim()
	{
		if (!GodotObject.IsInstanceValid(_projectileAimTarget)) return;
		if (!HasCommittedFacing)
		{
			_projectileAimOrigin = GetProjectileOrigin();
			_projectileAimDirection = GetDirectionToTarget(_projectileAimOrigin, _projectileAimTarget, 1);
			_projectileAimLength = Mathf.Min(_currentAttack.Range,
				_projectileAimOrigin.DistanceTo(GetTargetCenter(_projectileAimTarget, 1)) + .75f);
			if (_elapsedTime >= _currentAttack.HitWindowStart - _currentAttack.ProjectileAimLockDuration)
			{
				HasCommittedFacing = true;
				CommittedFacing = _projectileAimDirection;
				if (CombatTrace.Enabled) CombatTrace.Write(this, "attack.aim_locked", ("execution", _executionSequence),
					("origin", CombatTrace.Vector(_projectileAimOrigin)), ("direction", CombatTrace.Vector(CommittedFacing)),
					("release_in", _currentAttack.HitWindowStart - _elapsedTime));
			}
		}
		Vector3 end = _projectileAimOrigin + _projectileAimDirection * _projectileAimLength;
		// Only incoming shots get warnings. Ordinary depth testing and sight checks avoid revealing shooters through walls.
		bool visible = CombatAllegiance.IsMonsterHostile(_actor)
			&& _projectileAimTarget.IsInGroup(CombatAllegiance.PlayerGroup)
			&& (_actor as EnemyBase)?.Invisibility?.IsInvisible != true
			&& WorldSight.IsClear(_actor.GetWorld3D(), _projectileAimOrigin, end);
		if (visible) UpdateIndicator(HasCommittedFacing ? AttackIndicatorStage.Committed : AttackIndicatorStage.Aiming);
		else Indicator?.Clear();
	}

	private Vector3 GetDirectionToTarget(Vector3 origin, Node3D target, float fallbackHeight)
	{
		Vector3 direction = GetTargetCenter(target, fallbackHeight) - origin;
		direction.Y = 0;
		return direction.LengthSquared() > 0 ? direction.Normalized() : GetActorForward();
	}

	private Vector3 GetTargetCenter(Node3D target, float fallbackHeight)
	{
		var collisionShape = target.GetNodeOrNull<CollisionShape3D>("CollisionShape3D");
		return collisionShape?.GlobalPosition ?? target.GlobalPosition + Vector3.Up * fallbackHeight;
	}

	private bool IsOwnedByActor(Node node)
	{
		return node == _actor || _actor.IsAncestorOf(node) || node.IsAncestorOf(_actor);
	}

	private bool IsValidAimTarget(Node node) => !IsOwnedByActor(node) && IsTargetable(node);

	/// <summary>
	/// A target that still exists in the scene and, when it is an actor or an actor's part, is not dead. Shared with
	/// homing projectiles, which give up a target that fails it.
	/// </summary>
	public static bool IsLivingTarget(Node node)
	{
		if (!GodotObject.IsInstanceValid(node) || !node.IsInsideTree() || node.IsQueuedForDeletion()) return false;
		if (node is EnemyBase enemy) return !enemy.IsDead;
		if (node is Player player) return !player.IsDead;
		if (node is HurtBoxComponent { HealthComponent: { IsDead: true } }) return false;
		if (node.GetParent() is EnemyBase parentEnemy) return !parentEnemy.IsQueuedForDeletion() && !parentEnemy.IsDead;
		if (node.GetParent() is Player parentPlayer) return !parentPlayer.IsQueuedForDeletion() && !parentPlayer.IsDead;
		if (node.GetNodeOrNull<HealthComponent>("HealthComponent") is { IsDead: true }) return false;
		return true;
	}

	/// <summary>
	/// A living target that aim-assist and seeking spells may pick out: an enemy lying in wait
	/// (<see cref="ICombatTarget.IsConcealed"/>), or a part of one, is not given away. Blasts that hit everyone in range still
	/// reach it.
	/// </summary>
	public static bool IsTargetable(Node node) =>
		IsLivingTarget(node) && (node as ICombatTarget ?? node.GetParent() as ICombatTarget) is not { IsConcealed: true };

	/// <inheritdoc cref="ICombatTarget.IsLastResort"/>
	public static bool IsLastResort(Node node) => node is ICombatTarget { IsLastResort: true };

	protected virtual float DefaultAimAssistReach => DefaultMeleeContact?.Reach ?? 0f;

	/// <summary>
	/// Returns the best target to auto-face for a melee swing: the opponent nearest to the actor's
	/// forward direction within the aim-assist cone and range, or null when nothing qualifies. Used
	/// to turn the attacker toward its target so hits do not require pixel-perfect facing.
	/// </summary>
	public Node3D FindMeleeAimAssistTarget(float reach = 0f)
	{
		if (_actor == null) return null;

		float maxRange = Mathf.Max(MeleeAimAssistRange, reach > 0 ? reach : DefaultAimAssistReach);
		float maxRangeSq = maxRange * maxRange;
		Vector3 actorPos = _actor.GlobalPosition;
		Vector3 forward = GetActorForward();
		CombatAllegiance.CollectHostileCandidates(GetTree(), _actor, _hostileBuffer);

		Node3D best = null;
		float bestAngle = float.PositiveInfinity;
		float bestDistSq = float.PositiveInfinity;
		for (int i = 0; i < _hostileBuffer.Count; i++)
		{
			Node3D candidate = _hostileBuffer[i];
			if (!IsValidAimTarget(candidate)) continue;
			Vector3 offset = candidate.GlobalPosition - actorPos;
			offset.Y = 0;
			float distSq = offset.LengthSquared();
			if (distSq > maxRangeSq) continue;
			float angle = forward.HorizontalAngleTo(offset);
			if (angle > MeleeAimAssistAngle) continue;
			bool lastResort = IsLastResort(candidate);
			if (best != null && lastResort != IsLastResort(best))
			{
				if (lastResort) continue;
				bestAngle = float.PositiveInfinity;
			}
			if (angle < bestAngle || (Mathf.IsEqualApprox(angle, bestAngle) && distSq < bestDistSq))
			{
				best = candidate;
				bestAngle = angle;
				bestDistSq = distSq;
			}
		}
		return best;
	}

	private float GetAimAngle(Node3D target) => GetActorForward().HorizontalAngleTo(target.GlobalPosition - _actor.GlobalPosition);

	private Vector3 GetActorForward()
	{
		Vector3 forward = -_actor.GlobalTransform.Basis.Z;
		forward.Y = 0;
		return forward.LengthSquared() > 0 ? forward.Normalized() : Vector3.Forward;
	}

	/// <summary>
	/// Whether <paramref name="target"/> is within range and the aiming cone with nothing solid between; a lob aims
	/// <paramref name="overCover"/>, since it arcs over whatever stands in the way.
	/// </summary>
	private bool TestLineOfSight(Node3D target, float range, float aimingAngle, bool overCover = false)
	{
		if (!IsValidAimTarget(target)) return false;

		float distance = _actor.GlobalPosition.DistanceTo(target.GlobalPosition);
		if (distance > range) return false;

		Vector3 directionToTarget = target.GlobalPosition - _actor.GlobalPosition;
		directionToTarget.Y = 0;
		if (directionToTarget.LengthSquared() == 0) return true;
		directionToTarget = directionToTarget.Normalized();

		float angle = Mathf.RadToDeg(GetActorForward().AngleTo(directionToTarget));
		if (angle > aimingAngle) return false;
		if (overCover) return true;

		return WorldSight.IsClear(_actor.GetWorld3D(), GetProjectileOrigin(), GetTargetCenter(target, 1),
			(collider, _) => collider is Node node && (node == target || target.IsAncestorOf(node) || node.IsAncestorOf(target)));
	}
}