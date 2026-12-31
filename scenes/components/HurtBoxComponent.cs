using Godot;
[System.Flags]
public enum DamageSourceFlags
{
	None = 0,
	Player = 1,
	Enemy = 2,
	Environment = 4,
	Boss = 8,
	Trap = 16,
	All = Player | Enemy | Environment | Boss | Trap
}

/// <summary>
/// Defines the area that can be hit or receive damage.
/// </summary>
[GlobalClass]
public partial class HurtBoxComponent : Area3D, IDamageable, ICombatDamageable
{
	public event CombatContactFeedbackHandler ContactResolved;
	private readonly System.Collections.Generic.Dictionary<CollisionShape3D, MeshInstance3D> _debugMeshes = [];
	private bool _debugDrawEnabled;
	/// <summary>A hit took health. Status ticks and fully prevented hits stay silent.</summary>
	[Signal] public delegate void ImpactLostHealthEventHandler();
	/// <summary>Every resolved contact: its <see cref="DamageOutcome"/>, final damage and <see cref="DamageEmphasis"/> flags.</summary>
	[Signal] public delegate void DamageResolvedEventHandler(int outcome, float amount, int emphasis);
	[Signal]
	public delegate void DamageTakenEventHandler(float amount, Vector3 attackDirection);
	/// <summary>Presentation hook after an unprotected damaging contact; carries a <see cref="HitReaction"/>.</summary>
	[Signal] public delegate void HitReactedEventHandler(int reaction);

	[Export] public HealthComponent HealthComponent { get; set; }
	[Export] public BuffController Buffs { get; set; }
	[Export] public MovementComponent MovementComponent { get; set; }
	/// <summary>
	/// Optional hit-reaction meter. Unassigned keeps the poise-free rule (Diablo II's hit recovery): a hit interrupts the
	/// actor only if it deals at least <see cref="InterruptThreshold"/> of its max health, and not again within
	/// <see cref="InterruptImmunity"/>; smaller hits only make it flinch.
	/// </summary>
	[Export] public PoiseComponent Poise { get; set; }
	/// <summary>Without poise, the share of max health one hit must deal to interrupt this actor; 0 lets every hit interrupt.</summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float InterruptThreshold { get; set; } = 0.1f;
	/// <summary>Without poise, seconds after an interruption during which further hits only make the actor flinch, so it gets its next action off.</summary>
	[Export(PropertyHint.Range, "0,5,0.05")] public float InterruptImmunity { get; set; } = 1f;
	/// <summary>Without poise, seconds an interrupted actor reels in place (a short stagger), like Diablo II's hit recovery.</summary>
	[Export(PropertyHint.Range, "0,2,0.05")] public float HitRecovery { get; set; } = 0.3f;
	private ulong _interruptibleFromFrame;
	/// <summary>
	/// Optional facing arcs and sneak-attack rules. Unassigned, every contact counts as frontal; the actor's own state still
	/// makes it Vulnerable (<see cref="IsVulnerable"/>).
	/// </summary>
	[Export] public HitVulnerabilityProfile Vulnerability { get; set; }

	/// <summary>
	/// Whether the actor's own state lands every hit on it half again harder: marked (the Vulnerable state), stunned,
	/// staggered or held by a status (frozen, downed, transforming). A hit from behind or on an unaware actor counts too,
	/// but that depends on the attacker, so only a contact can tell.
	/// </summary>
	public bool IsVulnerable => Buffs?.HasState(ActorState.Vulnerable) == true || Buffs?.HasState(ActorState.Stunned) == true
		|| MovementComponent?.ActionGate is { IsStaggered: true } or { IsStatusLocked: true };
	/// <summary>Runtime awareness of the owning actor, registered by its root like a defense evaluator. Null means never unaware.</summary>
	public ICombatAwareness Awareness { get; set; }
	[Export] public PackedScene HitEffect { get; set; }
	[Export] public CombatFeedbackProfile FeedbackProfile { get; set; }
	[Export] public ImpactSurfaceProfile ImpactSurface { get; set; }
	[Export]
	public bool DebugDrawEnabled
	{
		get => _debugDrawEnabled;
		set { _debugDrawEnabled = value; if (IsNodeReady()) RefreshDebugDraw(); }
	}

	[Export] public float Armor { get; set; } = 0;
	/// <summary>The least a physical hit deals through armor; a smaller hit deals itself (<see cref="ArmorRules"/>).</summary>
	[Export(PropertyHint.Range, "0,25,0.5")] public float MinimumDamage { get; set; } = 5f;
	[Export] public bool Invulnerable { get; set; } = false;

	public override void _Ready()
	{
		RefreshDebugDraw();
		if (MovementComponent != null)
			this.SubscribeUntilExit(
				MovementComponent,
				movement => movement.WallSlammed += OnWallSlammed,
				movement => movement.WallSlammed -= OnWallSlammed);
	}

	private void OnWallSlammed(float stoppedDistance)
	{
		if (stoppedDistance <= 0f || Invulnerable || Poise?.IsAvailable != true || HealthComponent?.IsDead == true
			|| MovementComponent?.ActionGate?.IsStatusLocked == true) return;
		float poiseDamage = stoppedDistance * Poise.Definition.ResistedPushPoise;
		if (poiseDamage <= 0f) return;
		if (Poise.Apply(poiseDamage))
		{
			EmitSignalHitReacted((int)HitReaction.Staggered);
			CombatTrace.Write(this, "poise.wall_slam", ("stopped_distance", stoppedDistance), ("poise", poiseDamage));
		}
	}

	/// <summary>
	/// Each element's resistance by <see cref="DamageElement"/> (<see cref="ResistanceRules"/>): a fraction of its damage
	/// and of its effects' doses withheld; negative is a weakness. The actor's stats set them; physical and arcane stay 0.
	/// </summary>
	private readonly float[] _resistances = new float[System.Enum.GetValues<DamageElement>().Length];

	/// <summary>The resistance to <paramref name="element"/>; physical damage and arcane have none.</summary>
	public float Resistance(DamageElement element) => _resistances[(int)element];

	/// <summary>
	/// Sets the resistance to <paramref name="element"/>, within <see cref="ResistanceRules"/>' limits; ignored for an
	/// element nothing resists.
	/// </summary>
	public void SetResistance(DamageElement element, float resistance)
	{
		if (ResistanceRules.Stat(element) != null) _resistances[(int)element] = ResistanceRules.Clamp(resistance);
	}

	public override void _ExitTree() => ClearDebugDraw();

	private readonly System.Collections.Generic.List<IDefenseEvaluator> _defenseEvaluators = new();
	private ICombatShield _shield;
	/// <summary>Replace the active magic guard; each actor has at most one.</summary>
	public void InstallShield(ICombatShield shield)
	{
		var previous = _shield; _shield = null; previous?.End(); _shield = shield;
	}
	public void RemoveShield(ICombatShield shield)
	{
		if (ReferenceEquals(_shield, shield)) _shield = null;
	}

	public void RegisterDefenseEvaluator(IDefenseEvaluator evaluator)
	{
		if (evaluator != null && !_defenseEvaluators.Contains(evaluator))
		{
			_defenseEvaluators.Add(evaluator);
		}
	}

	public void UnregisterDefenseEvaluator(IDefenseEvaluator evaluator)
	{
		if (evaluator != null)
		{
			_defenseEvaluators.Remove(evaluator);
		}
	}


	/// <summary>
	/// Bitmask defining which factions/sources are allowed to damage this hurtbox.
	/// </summary>
	[Export] public DamageSourceFlags DamageFilter { get; set; } = DamageSourceFlags.Player | DamageSourceFlags.Boss | DamageSourceFlags.Environment;

	/// <summary>Preserves the common damage contract while publishing the resolved contact outcome.</summary>
	public void TakeDamage(float amount, Vector3 attackDirection, Node attacker = null, DamageSourceFlags attackerFaction = DamageSourceFlags.None)
	{
		ResolveDamage(amount, attackDirection, attacker, attackerFaction);
	}

	public DamageResolution ResolveDamage(in DamageContext contact)
	{
		return ResolveDamageInternal(contact, contact.Random);
	}

	/// <summary>Resolve defense separately from geometric contact; melee supplies its actor-owned RNG.</summary>
	public DamageResolution ResolveDamage(float amount, Vector3 attackDirection, Node attacker = null,
		DamageSourceFlags attackerFaction = DamageSourceFlags.None, RandomNumberGenerator random = null)
	{
		var context = new DamageContext
		{
			Amount = amount,
			IncomingDirection = attackDirection,
			SourceNode = attacker,
			OwnerNode = attacker,
			Credit = DamageCredit.Of(attacker),
			Faction = attackerFaction != DamageSourceFlags.None ? attackerFaction : GetDamageSource(attacker),
			DefenseTraits = AttackDefenseTraits.None,
			DeliveryKind = DamageDeliveryKind.DirectMelee,
			// Unauthored sources (traps, scripted hits) carry poise in proportion to their damage.
			PoiseDamage = amount
		};
		return ResolveDamageInternal(context, random);
	}

	private DamageResolution ResolveDamageInternal(in DamageContext contact, RandomNumberGenerator random)
	{
		var snapshot = contact;
		float armorReduction = 0;
		HitReaction? reaction = null;
		var zone = HitZone.Front;
		bool unaware = false, exposed = false;
		float resistance = 0;
		float hitStopScale = 1;
		bool reactionSuppressed = false;
		bool lethal = false;
		float healthLost = 0;
		DamageResolution Resolved(DamageOutcome outcome, float amount = 0)
		{
			if (CombatTrace.Enabled) CombatTrace.Write(this, "damage.resolved", ("source", CombatTrace.Identity(snapshot.SourceNode)),
				("owner", CombatTrace.Identity(snapshot.OwnerNode)), ("cause", snapshot.Credit.Cause.ToString()),
				("source_id", snapshot.Credit.SourceId), ("means", snapshot.Credit.MeansId),
				("target_id", this.GetAncestorOrNull<EnemyBase>()?.Definition?.Id), ("execution", snapshot.ExecutionId.Sequence),
				("execution_source", snapshot.ExecutionId.SourceInstanceId), ("parent_execution", snapshot.Parent.Sequence),
				("parent_source", snapshot.Parent.SourceInstanceId), ("delivery", snapshot.DeliveryKind.ToString()),
				("traits", snapshot.DefenseTraits.ToString()), ("incoming", CombatTrace.Vector(snapshot.IncomingDirection)),
				("raw_damage", snapshot.Amount * (1 + snapshot.Bonuses.Total)), ("armor", Armor), ("resistance", resistance),
				("armor_reduction", armorReduction), ("poise_damage", snapshot.PoiseDamage), ("reaction", reaction?.ToString() ?? "None"),
				("poise", Poise?.Current), ("zone", zone.ToString()), ("exposed", exposed), ("unaware", unaware), ("critical", snapshot.Critical),
				("outcome", outcome.ToString()), ("damage", amount), ("health", HealthComponent?.CurrentHealth));
			var emphasis = outcome != DamageOutcome.Damaged ? DamageEmphasis.None
				: (snapshot.Critical ? DamageEmphasis.Critical : 0) | (exposed ? DamageEmphasis.Vulnerable : 0)
					| ResistanceRules.Emphasis(resistance);
			EmitSignalDamageResolved((int)outcome, amount, (int)emphasis);
			var feedback = new CombatContactFeedback(snapshot, this, outcome, amount, healthLost, emphasis, reaction,
				reactionSuppressed, lethal || HealthComponent?.IsDead == true,
				armorReduction > 0 ? armorReduction / (armorReduction + amount) : 0, ContactPoint(snapshot), snapshot.IncomingDirection,
				snapshot.Feedback ?? FeedbackProfile?.Capture() ?? default);
			PublishContactResolved(in feedback);
			return new DamageResolution(outcome, amount, hitStopScale);
		}
		var attackerFaction = contact.Faction != DamageSourceFlags.None ? contact.Faction : GetDamageSource(contact.OwnerNode ?? contact.SourceNode);
		if ((DamageFilter & attackerFaction) == 0) return Resolved(DamageOutcome.Filtered);
		if (HealthComponent != null && HealthComponent.IsDead) return Resolved(DamageOutcome.Filtered);


		DefenseEvaluation defenseEval = default;
		if (contact.DefenseTraits != AttackDefenseTraits.None)
		{
			for (int i = 0; i < _defenseEvaluators.Count; i++)
			{
				if (_defenseEvaluators[i].TryEvaluate(in contact, out defenseEval))
				{
					if (defenseEval.Outcome == DamageOutcome.Dodged)
					{
						return Resolved(DamageOutcome.Dodged, 0f);
					}
					if (defenseEval.Outcome == DamageOutcome.Parried)
					{
						return Resolved(DamageOutcome.Parried, 0f);
					}
					if (defenseEval.Outcome is DamageOutcome.Blocked or DamageOutcome.GuardBroken)
					{
						break;
					}
				}
			}
		}

		// Blocked and guard-broken contacts both carry the guard's reduced amount; the guard owns their reaction.
		bool isDefended = defenseEval.Outcome is DamageOutcome.Blocked or DamageOutcome.GuardBroken;
		bool pushes = !isDefended && float.IsFinite(contact.ForcedPush) && contact.ForcedPush != 0;
		bool pulls = !isDefended && contact.Pull != null;
		if (Invulnerable) return isDefended ? Resolved(defenseEval.Outcome, 0f) : Resolved(DamageOutcome.Invulnerable, 0f);

		float incomingAmount = isDefended ? defenseEval.Amount : contact.Amount;
		float poiseDamage = contact.PoiseDamage;
		// Read awareness before this contact can alert the defender.
		unaware = !isDefended && Awareness?.IsUnaware == true;
		if (!isDefended && Vulnerability != null && contact.DeliveryKind is DamageDeliveryKind.DirectMelee or DamageDeliveryKind.Projectile)
		{
			zone = HitZones.Classify(Facing, contact.IncomingDirection, Vulnerability.FrontHalfAngle, Vulnerability.RearHalfAngle);
			if (zone == HitZone.Rear) poiseDamage *= Vulnerability.RearPoiseMultiplier;
			if (unaware && Vulnerability.UnawareBreaksPoise) poiseDamage = float.PositiveInfinity;
			if (zone == HitZone.Rear || unaware) hitStopScale = Vulnerability.EmphasisHitStopScale;
		}
		// The one damage bonus: a Vulnerable defender takes half again from every hit, ticks included, never more. Its own
		// state (IsVulnerable), a hit from behind or an unaware defender counts.
		exposed = !isDefended && (zone == HitZone.Rear || unaware || IsVulnerable);
		if (exposed) incomingAmount *= StateEffect.VulnerableDamageScale;
		// A push the defender resists wears down its poise instead; a frozen defender reacts to nothing, so keeps it.
		if (pushes && MovementComponent?.ResistsKnockback == true && Poise?.IsAvailable == true)
			poiseDamage += Mathf.Abs(contact.ForcedPush) * Poise.Definition.ResistedPushPoise;
		// The bolt or physical strike and both weapon bonuses share the guarded, exposed amount. Only the
		// physical portion rolls armor. Combine them before absorption, reaction and on-hit effects.
		float baseAmount = incomingAmount;
		// An element's resistance scales its damage (ResistanceRules); a tick's dose already took it, so it takes no more.
		if (contact.DeliveryKind != DamageDeliveryKind.Status)
		{
			resistance = Resistance(contact.Element);
			incomingAmount *= ResistanceRules.Share(resistance);
		}
		// Armor blocks a roll of physical blows only (ArmorRules): elemental damage (missiles, spells, burning) passes it.
		float armor = contact.BypassArmor || contact.Element != DamageElement.None ? 0 : Armor;
		float finalDamage = ArmorRules.Mitigate(incomingAmount, armor, MinimumDamage, random);
		armorReduction = Mathf.Max(0, incomingAmount) - finalDamage;
		if (contact.Bonuses.Total > 0)
		{
			var (main, offhand) = contact.Bonuses;
			float withheld = main.Fraction * Resistance(main.Element) + offhand.Fraction * Resistance(offhand.Element);
			finalDamage += baseAmount * (contact.Bonuses.Total - withheld);
			// Weak, Resisted and Immune describe the whole hit, not a single immune component.
			resistance = (resistance + withheld) / (1 + contact.Bonuses.Total);
		}
		if (unaware) Awareness.NoticeAttacker(contact.OwnerNode);
		// An aware monster that takes a hit it survives turns on whoever struck it (a possessed ally among them).
		Node attacker = contact.OwnerNode;
		void NoticeHit()
		{
			if (!unaware && !isDefended && !lethal) Awareness?.NoticeHostileAttack(attacker);
		}
		// Captured before absorption: the final hit can drain the ward and remove it.
		var shield = _shield;
		finalDamage = Mathf.Max(0, finalDamage - (shield?.Absorb(finalDamage) ?? 0));

		if (finalDamage <= 0)
		{
			if (pushes) MovementComponent?.PushForced(contact.ForcedPushDirection, contact.ForcedPush);
			if (pulls)
			{
				// A ward takes the damage, not the chain around the body: what holds the target there lands with it.
				Pull(contact);
				ApplyEffects(contact, attackerFaction, random, 0);
			}
			NoticeHit();
			if (isDefended) return Resolved(defenseEval.Outcome);
			// An attack without damage of its own lands its effects, unless a ward stands in its way.
			if (!pulls && contact.Amount <= 0 && shield == null && Buffs != null && !contact.Payload.IsEmpty)
			{
				ApplyEffects(contact, attackerFaction, random, 0);
				return Resolved(DamageOutcome.Affected);
			}
			// An element the defender resists outright reads as immunity, not as a ward's absorption.
			return Resolved(resistance >= ResistanceRules.Immune ? DamageOutcome.Invulnerable : DamageOutcome.Absorbed);
		}

		// Death can clear a status during TakeDamage; preserve the contact's reaction rules.
		bool statusLocked = MovementComponent?.ActionGate?.IsStatusLocked == true;
		EmitSignalDamageTaken(finalDamage, contact.IncomingDirection);
		// A lethal blow the death guard caught (a golem collapsing) lands like a kill: no reaction, push or statuses.
		float beforeHit = HealthComponent?.CurrentHealth ?? 0;
		// Where the body stands, not this box around its middle: a curse marks the floor there.
		Vector3 impact = contact.Payment == null ? default : (GetParent() as Node3D ?? this).GlobalPosition;
		lethal = HealthComponent?.TakeDamage(finalDamage, in contact) == true;
		healthLost = Mathf.Max(0, beforeHit - Mathf.Max(0, HealthComponent?.CurrentHealth ?? 0));
		if (healthLost > 0 && !contact.Credit.IsKnown) ReportUncredited(contact.SourceNode);
		if (contact.DeliveryKind != DamageDeliveryKind.Status && HealthComponent?.CurrentHealth < beforeHit)
			EmitSignalImpactLostHealth();
		if (contact.Payment != null && HealthComponent?.CurrentHealth < beforeHit && contact.OwnerNode is Player hero
			&& GetParent()?.IsInGroup(CombatAllegiance.EnemyGroup) == true)
			contact.Payment.RecordHit(hero, contact.AttackId, impact);
		NoticeHit();

		bool caught = lethal && HealthComponent?.IsDead != true;
		reactionSuppressed = defenseEval.SuppressHitStun || contact.SuppressHitReaction || caught;
		// A held body (frozen, webbed, goo, paralyzed) cannot react, but the hit still shows on it.
		if (!reactionSuppressed && !statusLocked)
			reaction = ReactToHit(contact, poiseDamage, finalDamage, pushes && !lethal);
		else if (pushes && !lethal)
			MovementComponent?.PushForced(contact.ForcedPushDirection, contact.ForcedPush);
		if (pulls && !lethal) Pull(contact);
		if (!isDefended && !lethal) ApplyEffects(contact, attackerFaction, random, finalDamage);

		return isDefended ? Resolved(defenseEval.Outcome, finalDamage) : Resolved(DamageOutcome.Damaged, finalDamage);
	}

	/// <summary>How far out toward the hurtbox's edge a blow shows; the box stands a little proud of the body.</summary>
	private const float ContactDepth = .85f;
	/// <summary>The height above its feet at which an attacker's blow lands, when the target is tall enough.</summary>
	private const float StrikeHeight = 1.1f;
	private CollisionShape3D _contactShape;

	/// <summary>
	/// Where on this body the contact landed: on the side it came from, at the height of the projectile or the attacker's
	/// arms, so a big body does not hide it.
	/// </summary>
	private Vector3 ContactPoint(in DamageContext contact)
	{
		if (!IsInstanceValid(_contactShape))
			_contactShape = System.Linq.Enumerable.FirstOrDefault(System.Linq.Enumerable.OfType<CollisionShape3D>(GetChildren()));
		if (_contactShape?.Shape is not { } shape) return GlobalPosition;
		Vector3 half = shape switch
		{
			SphereShape3D sphere => Vector3.One * sphere.Radius,
			CapsuleShape3D capsule => new(capsule.Radius, capsule.Height / 2, capsule.Radius),
			CylinderShape3D cylinder => new(cylinder.Radius, cylinder.Height / 2, cylinder.Radius),
			BoxShape3D box => box.Size / 2,
			_ => Vector3.Zero
		};
		Vector3 center = _contactShape.GlobalPosition;
		if (half.X <= 0 || half.Y <= 0 || half.Z <= 0) return center;
		Basis basis = _contactShape.GlobalBasis;
		// The body as an ellipsoid: how far its surface lies from the centre along a world direction.
		float Extent(Vector3 direction) => 1 / Mathf.Max(.0001f, (basis.Inverse() * direction / half).Length());
		float height = contact.SourceNode is Projectile projectile && IsInstanceValid(projectile) ? projectile.GlobalPosition.Y
			: contact.OwnerNode is Node3D owner && IsInstanceValid(owner) && owner.IsInsideTree() ? owner.GlobalPosition.Y + StrikeHeight
			: center.Y;
		float reach = Extent(Vector3.Up) * .6f;
		var point = new Vector3(center.X, Mathf.Clamp(height, center.Y - reach, center.Y + reach), center.Z);
		Vector3 incoming = contact.IncomingDirection.Horizontal();
		if (incoming.LengthSquared() < .0001f) return point;
		incoming = incoming.Normalized();
		return point - incoming * (Extent(incoming) * ContactDepth);
	}

	private static readonly System.Collections.Generic.HashSet<string> UncreditedReported = [];

	/// <summary>Names a source that hurts without a <see cref="DamageCredit"/> once per session in debug builds, so the gap gets closed.</summary>
	private static void ReportUncredited(Node source)
	{
		if (!OS.IsDebugBuild()) return;
		string kind = GodotObject.IsInstanceValid(source) ? source.GetType().Name : "no source";
		if (UncreditedReported.Add(kind)) GD.PushWarning($"A hit from {kind} took health without a DamageCredit; it is recorded as Unknown.");
	}

	/// <summary>Drag the actor to where the attacker stands now, not where it threw from.</summary>
	private void Pull(in DamageContext contact)
	{
		if (contact.Pull is not { } pull || contact.OwnerNode is not Node3D owner || !GodotObject.IsInstanceValid(owner)) return;
		var toward = (owner.GlobalPosition - GlobalPosition).Horizontal();
		MovementComponent?.PullForced(toward, toward.Length() - pull.Gap, pull.Speed);
	}

	/// <summary>
	/// Apply the contact's entries only after it has survived defenses, armor, wards and death, whatever delivered
	/// it, each rolling its chance on the contact's stream and dosed by the defender's resistance to its element, which
	/// can resist it outright. Lasting ones belong to the defender, lit by the contact's hit and credited to its
	/// attacker, so they outlive the spell or blow that set them.
	/// </summary>
	private void ApplyEffects(in DamageContext contact, DamageSourceFlags attackerFaction, RandomNumberGenerator random, float finalDamage)
	{
		if (Buffs == null || contact.Payload.IsEmpty) return;
		var context = new EffectContext(contact.Payload.Level, contact.Amount, contact.OwnerNode, attackerFaction, random,
			PowerScale: contact.Payload.EffectScale, Dealt: finalDamage, Credit: contact.Credit);
		Effect.ApplyDosed(Buffs.Target, this, in context, contact.Payload.Effects, contact.Element, contact.ExecutionId);
	}

	/// <summary>The actor's facing: its movement's look direction, or the hurtbox's own forward without one.</summary>
	private Vector3 Facing => MovementComponent?.LookAtDirection ?? -GlobalTransform.Basis.Z;

	/// <summary>Without poise: a hit big enough for <see cref="InterruptThreshold"/>, once the last interruption's immunity has passed.</summary>
	private bool Interrupts(float damage) => Engine.GetPhysicsFrames() >= _interruptibleFromFrame
		&& damage >= InterruptThreshold * (HealthComponent?.MaxHealth ?? 0);

	/// <summary>
	/// Poise decides whether an unprotected hit flinches or staggers. Without poise, a big enough hit interrupts the
	/// current action unless the gate reports hyper-armor, and the actor reels in place for <see cref="HitRecovery"/>.
	/// A break's knockback pushes (a negative one pulls) on an interruption or stagger. The contact's own push follows
	/// unless hyper-armor or knockback resistance holds (<see cref="MovementComponent.PushForced"/>), and one that lands
	/// interrupts a flinch. A running stagger is pushed but never cut short.
	/// </summary>
	private HitReaction ReactToHit(in DamageContext contact, float poiseDamage, float damage, bool pushes)
	{
		var gate = MovementComponent?.ActionGate;
		HitReaction reaction;
		if (Poise?.IsAvailable == true)
			reaction = Poise.Apply(poiseDamage) ? HitReaction.Staggered : HitReaction.Flinch;
		else if (gate?.IsHyperArmored == true || !Interrupts(damage))
			reaction = HitReaction.Flinch;
		else
		{
			if (gate != null && (HitRecovery <= 0 || !gate.TryStagger(HitRecovery))) gate.CancelCurrent(ActionInterruptReason.HitStun);
			_interruptibleFromFrame = Engine.GetPhysicsFrames() + (ulong)Mathf.CeilToInt(InterruptImmunity * Engine.PhysicsTicksPerSecond);
			reaction = HitReaction.Interrupted;
		}
		if (reaction != HitReaction.Flinch && contact.Knockback != 0)
			MovementComponent?.Push(contact.IncomingDirection, contact.Knockback);
		bool shoved = pushes && MovementComponent?.PushForced(contact.ForcedPushDirection, contact.ForcedPush) == true;
		if (shoved && reaction == HitReaction.Flinch && gate?.IsStaggered != true)
		{
			gate?.CancelCurrent(ActionInterruptReason.HitStun);
			reaction = HitReaction.Interrupted;
		}
		EmitSignalHitReacted((int)reaction);
		return reaction;
	}


	private void PublishContactResolved(in CombatContactFeedback feedback)
	{
		if (ContactResolved == null && feedback.Outcome == DamageOutcome.Damaged && !feedback.ReactionSuppressed)
			SpawnHitEffect(feedback.Context.IncomingDirection);
		if (ContactResolved != null)
		{
			foreach (CombatContactFeedbackHandler handler in ContactResolved.GetInvocationList())
			{
				try { handler(in feedback); }
				catch (System.Exception error)
				{
					ContactResolved -= handler;
					GD.PushWarning($"Combat contact presentation listener disabled: {error.Message}");
				}
			}
		}
		SignalBus.EmitCombatContactResolved(in feedback);
	}

	/// <summary>Keep the authored generic hit burst for damageable props without an actor feedback component.</summary>
	private void SpawnHitEffect(Vector3 attackDirection)
	{
		if (HitEffect == null || !IsInsideTree()) return;
		var particles = ScenePool.Spawn<GpuParticles3D>(HitEffect, this);
		particles.Position = attackDirection.Normalized() * 0.5f;
		particles.ResetPhysicsInterpolation();
		particles.OneShot = true;
		particles.Restart();
		particles.Emitting = true;
	}

	private void RefreshDebugDraw()
	{
		if (!DebugDrawEnabled) { ClearDebugDraw(); return; }
		foreach (Node child in GetChildren())
		{
			if (child is not CollisionShape3D shape || shape.Shape == null || _debugMeshes.ContainsKey(shape)) continue;
			var mesh = new MeshInstance3D
			{
				Name = "HurtboxDebugMesh",
				Mesh = shape.Shape.GetDebugMesh(),
				CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
				MaterialOverride = new StandardMaterial3D
				{
					ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
					AlbedoColor = new Color(0.1f, 0.8f, 1f, 0.28f),
					Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
					CullMode = BaseMaterial3D.CullModeEnum.Disabled,
					NoDepthTest = true
				}
			};
			shape.AddChild(mesh);
			_debugMeshes.Add(shape, mesh);
		}
	}

	private void ClearDebugDraw()
	{
		foreach (MeshInstance3D mesh in _debugMeshes.Values)
			if (GodotObject.IsInstanceValid(mesh)) mesh.QueueFree();
		_debugMeshes.Clear();
	}

	public static DamageSourceFlags GetDamageSource(Node attacker)
	{
		if (attacker == null)
		{
			return DamageSourceFlags.Environment;
		}

		if (!GodotObject.IsInstanceValid(attacker))
		{
			return DamageSourceFlags.None;
		}

		if (CombatAllegiance.IsPlayerAllied(attacker))
		{
			return DamageSourceFlags.Player;
		}

		if (attacker.IsInGroup(CombatAllegiance.BossGroup))
		{
			return DamageSourceFlags.Boss;
		}

		if (attacker.IsInGroup(CombatAllegiance.EnemyGroup))
		{
			return DamageSourceFlags.Enemy;
		}

		if (attacker.IsInGroup(CombatAllegiance.TrapGroup))
		{
			return DamageSourceFlags.Trap;
		}

		return DamageSourceFlags.Environment;
	}
}