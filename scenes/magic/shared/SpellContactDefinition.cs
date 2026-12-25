using Godot;

/// <summary>
/// What every spell's contacts share, whatever the spell's shape: the element they deal and the entries they carry.
/// Targeted, area, lingering and ward definitions extend it, so resistances, effects and the darts' color read one set
/// of values.
/// </summary>
[Tool]
[GlobalClass]
public abstract partial class SpellContactDefinition : Resource
{
	/// <summary>The spell's name, as its wand, staff, crystal and scroll show it.</summary>
	[Export] public string SpellName { get; set; } = "Spell";

	/// <summary>The element of every contact the spell lands; None is physical.</summary>
	[Export] public DamageElement Element { get; set; }

	/// <summary>Whether ground-borne contacts (stomps, tremors, floor patches) skip flying enemies (<see cref="NavigationLayer.Air"/>).</summary>
	[Export] public bool GroundBorne { get; set; }

	/// <summary>
	/// What each contact does besides damage, from the one effect list: a stagger wears poise, a push throws the monster
	/// back, a chill slows, a freeze stuns, a burn burns. Each entry grows by its own level ladder
	/// (<see cref="Effect.AmountByLevel"/>). An aimed spell carries them on its direct hits only, a ward on its reflected hit.
	/// </summary>
	[Export] public Effect[] Effects { get; set; } = [];

	/// <summary>The damage multiplier at spell <paramref name="level"/> (1 for definitions without a ladder).</summary>
	public virtual float DamageScaleAt(int level) => 1f;

	/// <summary>The entries a contact at <paramref name="level"/> carries.</summary>
	public ContactPayload PayloadAt(int level) => new(Effects ?? [], level);

	/// <summary>The entries a contact carrying <paramref name="power"/> delivers.</summary>
	public ContactPayload PayloadAt(in SpellPower power) => PayloadAt(Effects, in power);

	/// <summary>Explicit <paramref name="effects"/> delivered at <paramref name="power"/> (used by standing ground with overridden effects).</summary>
	public static ContactPayload PayloadAt(Effect[] effects, in SpellPower power) =>
		new(effects ?? [], power.Level, power.EffectScale);

	/// <summary>Whether the spell has a name to show.</summary>
	protected bool IsNamed => !string.IsNullOrWhiteSpace(SpellName);

	/// <summary>Valid entries, each with a valid amount at every level.</summary>
	protected bool IsValidPayload => Effect.AreValid(Effects);
}
