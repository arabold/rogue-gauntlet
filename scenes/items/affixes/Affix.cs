using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>Whether an affix reads before the item name ("Vicious …") or after ("… of the Bear").</summary>
public enum AffixKind
{
	Prefix,
	Suffix,
}

/// <summary>
/// One tier of a magical attribute family, e.g. "of the Titan" in the strength family. Authored as its own
/// <c>.tres</c> so several <see cref="EquipmentRollTable"/>s can list it; the list it sits in decides whether it reads
/// as a prefix or a suffix. Its family's ladder (<see cref="AffixFamily"/>) picks the tier and how far into its ranges
/// a roll lands; the result is recorded as a <see cref="RolledAffix"/> on the item instance.
/// </summary>
[Tool]
[GlobalClass]
public partial class Affix : Resource
{
	/// <summary>Name fragment contributed to the item, e.g. "Vicious" or "of the Bear".</summary>
	[Export] public string NameFragment { get; set; } = "";
	/// <summary>Family this tier belongs to, e.g. "strength". An item holds at most one affix per family.</summary>
	[Export] public string Group { get; set; } = "";
	/// <summary>
	/// Where this tier stands in its family: the band's first depth introduces it on the family's ladder
	/// (<see cref="AffixFamily"/>, which climbs past weaker tiers on its own), and any tags a floor must carry and the
	/// chance a run includes it (<see cref="PlacementProfile"/>); none introduces it at depth 1 everywhere.
	/// </summary>
	[Export] public PlacementProfile Placement { get; set; }

	/// <summary>Relative weight of this tier in its family's share of the floor's affixes (<see cref="AffixFamily.Weight"/>).</summary>
	[Export] public float Weight { get; set; } = 1f;
	[Export] public AffixModifierRange[] Modifiers { get; set; } = [];

	/// <summary>The family key; an affix without a group is its own family.</summary>
	public string Family => string.IsNullOrEmpty(Group) ? NameFragment : Group;

	/// <summary>Rolls this tier as a named affix of <paramref name="kind"/>, <paramref name="position"/> of the way through its ranges.</summary>
	public RolledAffix Roll(AffixKind kind, float position) => new()
	{
		NameFragment = NameFragment,
		Group = Family,
		Kind = kind,
		Modifiers = RollModifiers(position),
	};

	/// <summary>
	/// Concrete modifier values <paramref name="position"/> of the way from each range's weakest value to its strongest,
	/// the larger in size, so a penalty grows harsher as a bonus grows larger; past 1 they grow beyond the range. Whole-number
	/// stats round to whole numbers (+3 Strength); fractions such as critical chance and percentages to whole percents.
	/// </summary>
	public StatModifier[] RollModifiers(float position)
	{
		var modifiers = new List<StatModifier>();
		foreach (AffixModifierRange range in Modifiers)
		{
			if (range == null) continue;
			bool weakestFirst = Mathf.Abs(range.MinValue) <= Mathf.Abs(range.MaxValue);
			var modifier = new StatModifier { Stat = range.Stat, Op = range.Op };
			modifier.Value = modifier.Round(weakestFirst ? Mathf.Lerp(range.MinValue, range.MaxValue, position)
				: Mathf.Lerp(range.MaxValue, range.MinValue, position));
			modifiers.Add(modifier);
		}
		return modifiers.ToArray();
	}
}
