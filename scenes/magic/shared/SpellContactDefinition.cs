using System.Linq;
using Godot;

/// <summary>
/// The entries a spell's contact carries at one level and their <paramref name="Dose"/> (0 keeps each entry's own):
/// poise for a stagger, metres for a push, seconds of a chill, a freeze or a burn. It rides on the contact, so every
/// delivery applies it alike once damage lands (<see cref="Effect.CarryAll"/>).
/// </summary>
public readonly record struct ContactPayload(Effect[] Effects, float Dose = 0)
{
	/// <summary><paramref name="contact"/> carrying this payload; its other fields stay as they are.</summary>
	public DamageContext Carry(in DamageContext contact) => Effect.CarryAll(Effects, contact, Dose, contact.Random);

	/// <summary>
	/// The tooltip line, for a contact of <paramref name="hit"/> (none for a ward's reflection) landing
	/// <paramref name="hits"/> times on one monster; null for none.
	/// </summary>
	public string Describe(AttackStats hit = default, int hits = 1) =>
		Effect.DescribeAll(Effects, Dose, hit, hits).ToArray() is { Length: > 0 } lines ? string.Join(". ", lines) : null;
}

/// <summary>
/// What every spell's contacts share, whatever the spell's shape: the element they deal and the entries they carry.
/// Targeted, area, lingering and ward definitions extend it, so resistances, effects and the darts' color read one set
/// of values.
/// </summary>
[GlobalClass]
public abstract partial class SpellContactDefinition : Resource
{
	/// <summary>The element of every contact the spell lands; None is physical.</summary>
	[Export] public DamageElement Element { get; set; }

	/// <summary>
	/// What each contact does besides damage, from the one effect list: a stagger wears poise, a push throws the monster
	/// back, a chill slows, a freeze stuns, a burn burns. An aimed spell carries them on its direct hits only, a ward on
	/// its reflected hit.
	/// </summary>
	[Export] public Effect[] Effects { get; set; } = [];

	/// <summary>The entries' dose at each level (poise, metres, seconds); empty keeps each entry's own.</summary>
	[Export] public float[] DoseByLevel { get; set; } = [];

	/// <summary>The entries a contact at <paramref name="level"/> carries, at that level's dose.</summary>
	public ContactPayload PayloadAt(int level) =>
		new(Effects ?? [], SpellLevels.DoseAt(DoseByLevel, level));

	/// <summary>Valid entries, and a finite dose at level index <paramref name="index"/> when doses are authored.</summary>
	protected bool IsValidPayload(int index) => Effect.AreValid(Effects) && SpellLevels.IsValidDose(DoseByLevel, index);
}
