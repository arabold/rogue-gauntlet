using Godot;
using System;

[Flags]
public enum AttackDefenseTraits
{
	None = 0,
	Dodgeable = 1,
	Guardable = 2,
	Parryable = 4,
	/// <summary>An unparried contact against a raised guard breaks it and staggers the defender.</summary>
	BreaksGuard = 8
}

/// <summary>
/// Readable threat label derived from an attack's <see cref="AttackDefenseTraits"/>: Unblockable attacks can be
/// neither guarded nor parried, Heavy attacks break guard, everything else is Normal. Drives telegraphs and
/// the minimum readable wind-up; the traits remain the single source of what a defense can do.
/// </summary>
public enum AttackThreatTier { Normal, Heavy, Unblockable }

public static class AttackThreatRules
{
	public static AttackThreatTier ThreatTier(this AttackDefenseTraits traits) =>
		(traits & (AttackDefenseTraits.Guardable | AttackDefenseTraits.Parryable)) == 0 ? AttackThreatTier.Unblockable
		: (traits & AttackDefenseTraits.BreaksGuard) != 0 ? AttackThreatTier.Heavy : AttackThreatTier.Normal;

	/// <summary>A guard both stops the contact and survives it.</summary>
	public static bool IsSafeToGuard(this AttackDefenseTraits traits) =>
		(traits & AttackDefenseTraits.Guardable) != 0 && (traits & AttackDefenseTraits.BreaksGuard) == 0;

	/// <summary>Seconds from attack start to contact a monster attack of this tier needs so a player can read and answer it.</summary>
	public static float MinimumWindUp(this AttackThreatTier tier) => tier switch
	{
		AttackThreatTier.Heavy => .5f,
		AttackThreatTier.Unblockable => .6f,
		_ => .25f
	};
}

/// <summary>
/// How hard a contact hits beyond its damage: poise removed and the push of an interruption or stagger
/// (<paramref name="Knockback"/>). A contact's own push is <see cref="DamageContext.ForcedPush"/>, filled by its
/// <see cref="PushEffect"/> entries or a trap's computed shove.
/// </summary>
public readonly record struct AttackImpact(float PoiseDamage, float Knockback)
{
	public static readonly AttackImpact Default = new(AttackDefinition.DefaultPoiseDamage, 0);
}

/// <summary>Drags the defender toward the attacker until <paramref name="Gap"/> metres remain, at <paramref name="Speed"/> metres a second.</summary>
public readonly record struct ContactPull(float Gap, float Speed);

public enum DamageDeliveryKind
{
	DirectMelee,
	Projectile,
	AreaImpact,
	Hazard,
	/// <summary>
	/// A lasting effect's tick (a burn, venom, poison) or an instant loss of health: it lands like any hit, wards and
	/// Vulnerable included, but sets nothing off, neither a ward's reflection nor an effect.
	/// </summary>
	Status
}

/// <summary>
/// Optional elemental identity for protection and resistance; ordinary damage has none. Elemental damage is magic:
/// armor does not absorb it, wards do. Fire, Earth, Air, Water and Poison can be resisted; Arcane never is
/// (<see cref="ResistanceRules"/>).
/// </summary>
public enum DamageElement { None, Fire, Earth, Air, Water, Arcane, Poison }

public readonly record struct AttackIdentity(ulong SourceInstanceId, ulong Sequence);

public readonly record struct DamageContext
{
	public AttackIdentity ExecutionId { get; init; }
	public WeaponCurseReceipt Payment { get; init; }
	/// <summary>
	/// The attack execution that released this contact's projectile or spell; default for an attack's own contact or one
	/// no attack released. Traces credit the contact to it.
	/// </summary>
	public AttackIdentity Parent { get; init; }
	/// <summary>The attack the contact counts for: the one that released its projectile or spell, or else its own.</summary>
	public AttackIdentity AttackId => Parent == default ? ExecutionId : Parent;
	public Node SourceNode { get; init; }
	public Node OwnerNode { get; init; }
	/// <summary>Who caused the contact and with what, for records; it outlives <see cref="OwnerNode"/>, which acts and is alive.</summary>
	public DamageCredit Credit { get; init; }
	public DamageSourceFlags Faction { get; init; }
	public float Amount { get; init; }
	public RandomNumberGenerator Random { get; init; }
	public Vector3 IncomingDirection { get; init; }
	/// <summary>The way the weapon itself moves as it lands, across the body in a slash; zero when unknown. Presentation only.</summary>
	public Vector3 SwingDirection { get; init; }
	public AttackDefenseTraits DefenseTraits { get; init; }
	public DamageDeliveryKind DeliveryKind { get; init; }
	public DamageElement Element { get; init; }
	/// <summary>Weapon bonuses are relative to Amount, independent of the delivery element (e.g. a frost bolt).</summary>
	public WeaponBonuses Bonuses { get; init; }
	/// <summary>Poise removed from a defender with poise; see <see cref="PoiseComponent"/>.</summary>
	public float PoiseDamage { get; init; }
	/// <summary>Metres the defender is pushed when the contact interrupts or staggers it; a negative value pulls.</summary>
	public float Knockback { get; init; }
	/// <summary>
	/// Metres an unblocked contact pushes its defender, even if armor absorbs the damage; a negative push pulls it toward
	/// the attacker. One that lands interrupts a flinch. Hyper-armor holds against it, and a defender that resists
	/// knockback takes it as poise instead (<see cref="PoiseDefinition.ResistedPushPoise"/>).
	/// </summary>
	public float ForcedPush { get; init; }
	/// <summary>Whether <see cref="ForcedPush"/> also ends a committed swing (<see cref="PushEffect.BreaksCommitment"/>).</summary>
	public bool PushBreaksCommitment { get; init; }
	/// <summary>
	/// An unblocked contact drags its defender to the attacker from wherever it struck, through hyper-armor and a ward that
	/// takes its damage; only a defender that resists knockback holds its ground. Filled by a <see cref="PullEffect"/>.
	/// </summary>
	public ContactPull? Pull { get; init; }
	/// <summary>Where <see cref="ForcedPush"/> throws the defender, for a contact that throws aside instead of back; null follows
	/// <see cref="IncomingDirection"/>.</summary>
	public Vector3? PushDirection { get; init; }
	/// <summary>Where <see cref="ForcedPush"/> throws the defender.</summary>
	public Vector3 ForcedPushDirection => PushDirection ?? IncomingDirection;
	/// <summary>Reflection cannot trigger another guard reflection.</summary>
	public bool IsReflected { get; init; }
	/// <summary>Periodic status damage can bypass armor and avoid interrupting actions.</summary>
	public bool BypassArmor { get; init; }
	public bool SuppressHitReaction { get; init; }
	/// <summary>Ongoing field damage has no new impact, even when it uses area defenses.</summary>
	public bool IsLingering { get; init; }
	/// <summary>A lasting effect's or field's repeated damage rather than a blow of its own.</summary>
	public bool IsTick => IsLingering || DeliveryKind == DamageDeliveryKind.Status;
	/// <summary>What a magic shot that deals plain physical damage looks like, such as a death coil; None for a solid object. Only looks and sounds follow it.</summary>
	public DamageElement MagicLook { get; init; }
	/// <summary>The element of the spell or shot itself, dealt or only shown; None for a solid blow.</summary>
	public DamageElement SpellElement => ShownElement(Element, MagicLook);
	/// <summary>The element a shot shows: the one it deals, or else the one it only looks like.</summary>
	public static DamageElement ShownElement(DamageElement dealt, DamageElement look) => dealt != DamageElement.None ? dealt : look;
	/// <summary>A solid object struck the body, so its material shows. Ticks and spells do not: a fireball spills no blood.</summary>
	public bool IsSolidStrike => !IsTick && (SpellElement == DamageElement.None || DeliveryKind == DamageDeliveryKind.DirectMelee);
	/// <summary>The attack crushes rather than cuts (<see cref="AttackDefinition.Blunt"/>). Presentation only.</summary>
	public bool Blunt { get; init; }
	/// <summary>The attacker's critical roll succeeded; <see cref="Amount"/> already includes it. Presentation only.</summary>
	public bool Critical { get; init; }
	/// <summary>The contact travelled through the ground, a tremor's wave: the struck body is thrown off its feet. Presentation only.</summary>
	public bool GroundBorne { get; init; }
	/// <summary>
	/// The entries the contact applies once its damage lands, or once it does if it deals none (a burn, a chill, a freeze, venom), whatever delivers it; a
	/// splash carries none. Push and stagger among them already filled <see cref="ForcedPush"/> and
	/// <see cref="PoiseDamage"/> (<see cref="ContactPayload.Carry"/>).
	/// </summary>
	public ContactPayload Payload { get; init; }
	/// <summary>Optional source presentation snapshot; null delegates to the defender's authored fallback.</summary>
	public CombatFeedbackSettings? Feedback { get; init; }
	/// <summary>The attack's own look and sound for a landed blow (<see cref="AttackDefinition.LandedBlow"/>); null leaves both to the defender's surface. Presentation only.</summary>
	public LandedBlow LandedBlow { get; init; }

	/// <summary>Both impact values at once, so contact builders copy an attack's impact in one assignment.</summary>
	public AttackImpact Impact
	{
		get => new(PoiseDamage, Knockback);
		init { PoiseDamage = value.PoiseDamage; Knockback = value.Knockback; }
	}
}