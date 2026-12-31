using Godot;

public enum ProjectilePattern
{
	Single,
	Spread,
}

/// <summary>
/// Defines designer-authored data and timing for a specific attack (melee, ranged, or special).
/// </summary>
[Tool]
[GlobalClass]
public partial class AttackDefinition : Resource
{
	[Export] public SoundCueProfile WindUpCue { get; set; }
	[Export] public SoundCueProfile ReleaseCue { get; set; }

	/// <summary>
	/// Melee only: seconds before contact at which the release cue plays, so a swing is heard before the hit that ends it.
	/// Zero plays it as contact starts.
	/// </summary>
	[Export(PropertyHint.Range, "0,0.5,0.01,suffix:s")] public float ReleaseCueLead { get; set; }

	/// <summary>
	/// Melee only: how a landed blow looks and sounds when the attack matters more than what it strikes, a charging bull's
	/// crash or a bite; null leaves it to the target's <see cref="ImpactSurfaceProfile"/>.
	/// </summary>
	[Export] public LandedBlow LandedBlow { get; set; }

	/// <summary>
	/// Melee only: a mace, club, shield or fist, which crushes rather than cuts, so it spills less and leaves no cut flash. The
	/// hero's follows the weapon in hand. Presentation only.
	/// </summary>
	[Export] public bool Blunt { get; set; }

	/// <summary>Poise damage of an attack that does not author its own, matching the property default.</summary>
	public const float DefaultPoiseDamage = 10f;

	/// <summary>Optional style override; an empty value uses the weapon's authored style.</summary>
	[Export] public StringName AttackStyle { get; set; } = "";

	/// <summary>
	/// Time in seconds from the start of the attack animation when the hit window opens or projectile spawns.
	/// </summary>
	[Export] public float HitWindowStart { get; set; } = 0.15f;

	/// <summary>
	/// Time in seconds from the start of the attack animation when the hit window closes (melee only).
	/// </summary>
	[Export] public float HitWindowEnd { get; set; } = 0.35f;

	/// <summary>Defensive traits (dodgeable, guardable, parryable) for this attack.</summary>
	[Export] public AttackDefenseTraits DefenseTraits { get; set; } = AttackDefenseTraits.Dodgeable | AttackDefenseTraits.Guardable | AttackDefenseTraits.Parryable;

	/// <summary>
	/// Defensive traits of the splash around a projectile's impact. An area is never Dodgeable: only leaving it avoids it.
	/// </summary>
	[Export] public AttackDefenseTraits AreaDefenseTraits { get; set; } = AttackDefenseTraits.None;

	/// <summary>
	/// Threat label derived from <see cref="DefenseTraits"/>. Monster Heavy (BreaksGuard) and Unblockable (neither
	/// Guardable nor Parryable) melee shows its footprint through the actor's shared attack indicator.
	/// </summary>
	public AttackThreatTier ThreatTier => DefenseTraits.ThreatTier();

	public AttackImpact Impact => new(PoiseDamage, Knockback);

	public ProjectileFlight Flight => new(HomingTurnRate, HomingDelay, LaunchSpeedScale, LaunchRampDuration, ProjectileArcHeight);

	/// <summary>
	/// The element of this attack's contacts, blows and projectiles alike: a ghost's cold touch, a demon's burning blade.
	/// It passes armor and meets the defender's resistance instead (<see cref="ResistanceRules"/>); None is physical.
	/// </summary>
	[Export] public DamageElement Element { get; set; }

	/// <summary>Stable gameplay volume; null uses the weapon or actor default contact profile.</summary>
	[Export] public MeleeAttackProfile MeleeContact { get; set; }
	/// <summary>
	/// What the attack does to what it damages besides its own damage, poise and push, applied once the damage lands:
	/// venom, a burn, a web. Its push and stagger entries add to the contact's own.
	/// </summary>
	[Export] public Effect[] Effects { get; set; } = [];

	/// <summary>
	/// Is this attack a ranged projectile attack?
	/// </summary>
	[Export] public bool IsRanged { get; set; } = false;

	/// <summary>
	/// The projectile scene to instantiate (ranged only).
	/// </summary>
	[Export] public PackedScene ProjectileScene { get; set; }
	/// <summary>Optional source presentation profile; absent uses the defender's authored fallback.</summary>
	[Export] public CombatFeedbackProfile FeedbackProfile { get; set; }

	/// <summary>
	/// Optional effect spawned at the muzzle when projectiles are released.
	/// </summary>
	[Export] public PackedScene MuzzleEffectScene { get; set; }

	/// <summary>
	/// Optional effect spawned at the actor origin when projectiles are released.
	/// </summary>
	[Export] public PackedScene CastEffectScene { get; set; }

	/// <summary>
	/// Pattern used when spawning one or more projectiles.
	/// </summary>
	[Export] public ProjectilePattern ProjectilePattern { get; set; } = ProjectilePattern.Single;

	/// <summary>
	/// Number of projectiles to spawn for this ranged attack.
	/// </summary>
	[Export] public int ProjectileCount { get; set; } = 1;

	/// <summary>
	/// Total arc used by spread patterns, centered on the aimed direction.
	/// </summary>
	[Export] public float SpreadAngle { get; set; } = 30.0f;

	/// <summary>
	/// Damage multiplier applied to each projectile spawned by this attack.
	/// </summary>
	[Export] public float ProjectileDamageScale { get; set; } = 1.0f;

	/// <summary>
	/// Monsters each projectile passes through, striking each once in full as a direct hit, before the next one stops it;
	/// walls and props always stop it. A piercing bolt's answer to a line of monsters in a corridor.
	/// </summary>
	[Export(PropertyHint.Range, "0,10,1")] public int ProjectilePierceCount { get; set; }

	/// <summary>
	/// Mana each projectile restores to an attacker with a pool (<see cref="IManaOwner"/>) when it damages what it hits:
	/// a wand's or staff's missiles build the mana its spells spend. A miss, a dodge or a block restores nothing.
	/// </summary>
	[Export(PropertyHint.Range, "0,20,0.05,or_greater")] public float ManaOnHit { get; set; }

	/// <summary>
	/// Speed of the spawned projectile (ranged only).
	/// </summary>
	[Export] public float ProjectileSpeed { get; set; } = 15.0f;

	/// <summary>Seconds before release to freeze an aimed shot. Zero keeps ordinary release-time aiming.</summary>
	[Export(PropertyHint.Range, "0,2,0.01")] public float ProjectileAimLockDuration { get; set; }

	/// <summary>
	/// Maximum range of the attack or spawned projectile.
	/// </summary>
	[Export] public float Range { get; set; } = 20.0f;

	/// <summary>
	/// Maximum angle from the actor's forward direction where ranged attacks can auto-aim at a target.
	/// </summary>
	[Export] public float AimingAngle { get; set; } = 60.0f;

	/// <summary>
	/// Seconds between successive projectiles of one release, so a spread leaves as a volley. Zero releases them
	/// together. Ranged attacks only; the last projectile must leave within the prepared duration.
	/// </summary>
	[ExportGroup("Flight")]
	[Export(PropertyHint.Range, "0,0.25,0.01")] public float ProjectileStagger { get; set; }

	/// <summary>
	/// Degrees per second each projectile turns toward the target captured at release. Zero flies straight.
	/// Ranged attacks only.
	/// </summary>
	[Export(PropertyHint.Range, "0,1440,1")] public float HomingTurnRate { get; set; }

	/// <summary>Seconds of straight flight before homing starts, so a spread visibly opens first.</summary>
	[Export(PropertyHint.Range, "0,0.5,0.01")] public float HomingDelay { get; set; }

	/// <summary>
	/// Each projectile of the release homes on its own target: the release takes up to <see cref="ProjectileCount"/>
	/// distinct targets in aiming order and deals them out in turn, so a volley spreads over a crowd and a lone target
	/// takes it all. Off, every projectile homes on the one aimed target. Homing, unlocked, unlobbed attacks only.
	/// </summary>
	[Export] public bool SpreadsOverTargets { get; set; }

	/// <summary>Fraction of <see cref="ProjectileSpeed"/> at release; one launches at full speed.</summary>
	[Export(PropertyHint.Range, "0.1,1,0.05")] public float LaunchSpeedScale { get; set; } = 1;

	/// <summary>Seconds to ramp from the launch speed to full speed; zero flies at full speed from release.</summary>
	[Export(PropertyHint.Range, "0,0.5,0.01")] public float LaunchRampDuration { get; set; }

	/// <summary>
	/// Metres a lobbed projectile rises above its straight path at mid-flight. A lob flies over cover and allies to where
	/// its target stood at release, marks that spot for the whole flight, and strikes everyone within its projectile's
	/// impact radius there with the attack's on-hit statuses: stepping aside escapes it, ducking behind a crate does not.
	/// Zero flies straight. Single, unhoming ranged shots only.
	/// </summary>
	[Export(PropertyHint.Range, "0,10,0.1,suffix:m")] public float ProjectileArcHeight { get; set; }

	/// <summary>Poise removed from a defender with a <see cref="PoiseComponent"/> by each unprotected contact.</summary>
	[ExportGroup("Impact")]
	[Export] public float PoiseDamage { get; set; } = DefaultPoiseDamage;

	/// <summary>
	/// Metres a contact pushes its defender when it interrupts or staggers it, whatever the defender's speed; a negative
	/// value pulls the defender that far toward the attacker instead. Zero holds the defender in place, as Diablo II's hit
	/// recovery does: knockback belongs to heavy weapons, special attacks and signature monster attacks, never to every hit.
	/// </summary>
	[Export(PropertyHint.Range, "-10,10,0.1,suffix:m")] public float Knockback { get; set; }

	/// <summary>
	/// Normalized execution time at which ordinary hits stop interrupting this attack. Only a poise break
	/// can interrupt an armored attacker. Equal start and end values mean no hyper-armor.
	/// </summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float HyperArmorStart { get; set; }

	/// <summary>Normalized execution time at which hyper-armor ends.</summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float HyperArmorEnd { get; set; }

	/// <summary>
	/// Share of the wind-up after which the attack commits: it is hyper-armored from there until its contact ends, on top
	/// of any authored window, so ordinary hits no longer stop it and only a poise break does. Zero never commits. Authored
	/// per monster attack, usually half; the hero's attacks never commit.
	/// </summary>
	[Export(PropertyHint.Range, "0,1,0.05")] public float Commit { get; set; }

	/// <summary>
	/// False makes the hyper-armor window unstoppable, for a boss's or elite's committed attack: hits there drain no poise,
	/// so nothing staggers the attacker out of it, and a monster never drops it to guard or dodge. True keeps ordinary
	/// hyper-armor, where poise still drains at the actor's armored scale and a break interrupts.
	/// </summary>
	[Export] public bool Interruptible { get; set; } = true;

	/// <summary>Seconds the attacker's execution clock pauses after its first damaging or blocked contact.</summary>
	[Export(PropertyHint.Range, "0,0.25,0.005")] public float HitStopDuration { get; set; }

	/// <summary>
	/// Melee only: seconds before contact starts at which the attack commits its facing. Zero commits at
	/// contact. A positive lead lets a target step out of a committed swing.
	/// </summary>
	[ExportGroup("Tracking")]
	[Export(PropertyHint.Range, "0,2,0.01")] public float FacingLockLead { get; set; }

	/// <summary>
	/// Melee only: aims where a moving target will be when contact starts (<see cref="TargetLead"/>), so running on is no
	/// way out; stopping, turning or dodging is.
	/// </summary>
	[Export] public bool LeadsTarget { get; set; }

	/// <summary>Maximum degrees per second an AI attacker turns toward its target before facing commits. Zero is unlimited.</summary>
	[Export(PropertyHint.Range, "0,1440,1")] public float WindUpTurnRate { get; set; }

	/// <summary>
	/// Melee only: metres the attacker runs along its committed facing through the contact window, carrying its contact
	/// with it, as the minotaur's charge does. The warning shows the whole run. Zero keeps the attacker in place; an
	/// attack that travels needs the controller's <see cref="AttackController.Movement"/>.
	/// </summary>
	[ExportGroup("Travel")]
	[Export(PropertyHint.Range, "0,30,0.1,suffix:m")] public float TravelDistance { get; set; }
	/// <summary>
	/// The run throws what it hits to the side it stands on, clearing its lane, instead of straight away; it ends at
	/// whatever stands in its way and cannot be thrown (<see cref="MovementComponent.ResistsKnockback"/>), as at a wall.
	/// </summary>
	[Export] public bool ThrowsAside { get; set; }
	/// <summary>Hides the floor warning on normal-threat travelling attacks such as fast animal lunges.</summary>
	[Export] public bool SuppressWarning { get; set; }
	/// <summary>A run that meets a wall or solid prop head-on ends there; it staggers the attacker this long.</summary>
	[Export(PropertyHint.Range, "0,5,0.05,suffix:s")] public float WallImpactStagger { get; set; }
	/// <summary>Optional: what is seen, felt and heard where a run meets a wall.</summary>
	[Export] public GroundImpact WallImpact { get; set; }

	public bool Travels => TravelDistance > 0;

	/// <summary>Whether the normalized execution progress lies inside the authored hyper-armor interval.</summary>
	public bool IsHyperArmoredAt(float progress) => HyperArmorEnd > HyperArmorStart && progress >= HyperArmorStart && progress < HyperArmorEnd;

	/// <summary>
	/// Poise damage, hit-stop, wind-up turn rate, travel and wall stagger are nonnegative and finite, knockback is finite
	/// (negative pulls), only melee travels, and the commit share lies in [0, 1].
	/// </summary>
	public bool HasValidImpactValues =>
		float.IsFinite(PoiseDamage) && PoiseDamage >= 0
		&& float.IsFinite(Commit) && Commit >= 0 && Commit <= 1
		&& float.IsFinite(Knockback)
		&& float.IsFinite(HitStopDuration) && HitStopDuration >= 0
		&& float.IsFinite(WindUpTurnRate) && WindUpTurnRate >= 0
		&& float.IsFinite(TravelDistance) && TravelDistance >= 0 && (!Travels || !IsRanged)
		&& float.IsFinite(WallImpactStagger) && WallImpactStagger >= 0;

	public bool HasValidArmorWindow => HyperArmorStart >= 0 && HyperArmorStart <= HyperArmorEnd && HyperArmorEnd <= 1;

	/// <summary>A positive lead is melee-only and no longer than the prepared contact start (seconds), when one is known.</summary>
	public bool HasValidFacingLock(float? contactStart) => float.IsFinite(FacingLockLead) && FacingLockLead >= 0
		&& (FacingLockLead == 0 || (!IsRanged && (contactStart == null || FacingLockLead <= contactStart)));

	/// <summary>
	/// Impact and tracking rules shared by attack preparation and <see cref="MonsterSceneValidator"/>, against
	/// the prepared contact start in seconds.
	/// </summary>
	public bool HasValidImpact(float contactStart) => HasValidImpactValues && HasValidArmorWindow && HasValidFacingLock(contactStart);

	/// <summary>
	/// Flight values are finite and nonnegative, the launch speed is a fraction of full speed, staggered, homing or piercing
	/// flight belongs to a ranged attack, a lob is one unhoming, unpiercing shot, a volley spreads over targets only while it
	/// homes without an aim lock, and, when the prepared release time and duration are known, the last staggered projectile
	/// leaves before the attack ends. Shared with <see cref="MonsterSceneValidator"/>.
	/// </summary>
	public bool HasValidFlight(float? contactStart = null, double? duration = null)
	{
		if (SpreadsOverTargets && (HomingTurnRate <= 0 || ProjectileAimLockDuration > 0)) return false;
		if (!float.IsFinite(ProjectileStagger) || ProjectileStagger < 0
			|| !float.IsFinite(HomingTurnRate) || HomingTurnRate < 0
			|| !float.IsFinite(HomingDelay) || HomingDelay < 0
			|| !float.IsFinite(LaunchSpeedScale) || LaunchSpeedScale <= 0 || LaunchSpeedScale > 1
			|| !float.IsFinite(LaunchRampDuration) || LaunchRampDuration < 0
			|| !float.IsFinite(ProjectileArcHeight) || ProjectileArcHeight < 0 || ProjectilePierceCount < 0) return false;
		if (ProjectileArcHeight > 0 && (!IsRanged || HomingTurnRate > 0 || ProjectileCount > 1 || ProjectilePierceCount > 0
			|| ProjectilePattern != ProjectilePattern.Single)) return false;
		if (ProjectilePierceCount > 0 && !IsRanged) return false;
		if (ProjectileStagger == 0 && HomingTurnRate == 0) return true;
		if (!IsRanged) return false;
		return contactStart == null || duration == null
			|| contactStart + Mathf.Max(0, ProjectileCount - 1) * ProjectileStagger <= duration;
	}
}
