using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The words and affixes one kind of equipment can roll, as plain authored arrays: rings, amulets, metal weapons,
/// wooden weapons, shields. Each definition references one table. Poor and Superior items pick a word; Magic and
/// Rare items pick affix families, whose ladders choose the tier and value by depth (<see cref="AffixFamily"/>), where
/// the array an affix sits in decides whether it reads as a prefix or a suffix.
/// </summary>
[Tool]
[GlobalClass]
public partial class EquipmentRollTable : Resource
{
	/// <summary>Words for Poor items, e.g. "damaged", "cracked"; one is picked at random.</summary>
	[Export] public string[] PoorAdjectives { get; set; } = [];
	/// <summary>Words for Superior items, e.g. "polished", "shiny"; one is picked at random.</summary>
	[Export] public string[] SuperiorAdjectives { get; set; } = [];
	[Export] public Affix[] Prefixes { get; set; } = [];
	[Export] public Affix[] Suffixes { get; set; } = [];

	/// <summary>A random adjective for Poor or Superior items; "" for every other quality or an empty list.</summary>
	public string RollAdjective(ItemQuality quality, RandomNumberGenerator rng)
	{
		string[] words = quality switch
		{
			ItemQuality.Poor => PoorAdjectives,
			ItemQuality.Superior => SuperiorAdjectives,
			_ => null,
		};
		return words is { Length: > 0 } ? words[rng.RandiRange(0, words.Length - 1)] ?? "" : "";
	}

	/// <summary>
	/// Rolls up to <paramref name="count"/> affixes eligible on the floor at <paramref name="place"/>: at most one per
	/// family and at most half the count, rounded up, of each kind. Stops early when nothing eligible remains.
	/// </summary>
	public RolledAffix[] RollAffixes(FloorPlace place, int count, RandomNumberGenerator rng, Weapon weapon = null)
	{
		var (prefixes, suffixes) = (AffixFamily.Open(Prefixes, place), AffixFamily.Open(Suffixes, place));
		var rolled = new List<RolledAffix>();
		for (int i = 0; i < count; i++)
		{
			RolledAffix next = RollNext(prefixes, suffixes, rolled, KindCap(count), rng, weapon);
			if (next == null) { break; }
			rolled.Add(next);
		}
		return rolled.ToArray();
	}

	/// <summary>
	/// One more affix for an item that already holds <paramref name="existing"/>, under the same family and kind rules
	/// for the grown count; null when nothing fits. Used by enchantment.
	/// </summary>
	public RolledAffix RollAdditional(FloorPlace place, IReadOnlyList<RolledAffix> existing, RandomNumberGenerator rng, Weapon weapon = null) =>
		RollNext(AffixFamily.Open(Prefixes, place), AffixFamily.Open(Suffixes, place), existing, KindCap(existing.Count + 1), rng, weapon);

	/// <summary>Authoring problems: missing entries, duplicate affixes, an affix listed as both prefix and suffix, or one whose band ends.</summary>
	public string[] Validate()
	{
		var problems = new List<string>();
		Affix[] all = (Prefixes ?? []).Concat(Suffixes ?? []).ToArray();
		if (all.Any(affix => affix == null)) { problems.Add("A prefix or suffix entry is empty."); }
		foreach (var duplicate in all.Where(affix => affix != null).GroupBy(affix => affix).Where(group => group.Count() > 1))
		{
			problems.Add($"'{duplicate.Key.NameFragment}' is listed more than once.");
		}
		if ((PoorAdjectives ?? []).Concat(SuperiorAdjectives ?? []).Any(string.IsNullOrWhiteSpace)) { problems.Add("A word is empty."); }
		foreach (Affix ended in all.Where(affix => affix?.Placement?.UntilTier > 0))
		{
			problems.Add($"'{ended.NameFragment}' ends its band; its family's ladder retires it (AffixFamily), so give it only where it starts.");
		}
		return problems.ToArray();
	}

	private static int KindCap(int count) => (count + 1) / 2;

	private static RolledAffix RollNext(List<AffixFamily> prefixFamilies, List<AffixFamily> suffixFamilies,
		IReadOnlyCollection<RolledAffix> rolled, int kindCap, RandomNumberGenerator rng, Weapon weapon)
	{
		var held = rolled.Select(affix => affix.Group).ToHashSet();
		// Check before picking, so neither a drop nor an enchantment wastes a roll on an incompatible element.
		bool hasElement = rolled.Any(affix => affix.Modifiers.Any(m => WeaponElement.ForStat(m.Stat) != DamageElement.None));
		bool Eligible(AffixFamily family)
		{
			if (held.Contains(family.Key)) return false;
			var element = family.WeaponDamage;
			return element == DamageElement.None || (!hasElement && weapon is not MagicStaff
				&& (weapon == null || weapon.InnateElement == DamageElement.None || weapon.InnateElement == element));
		}
		List<AffixFamily> Open(List<AffixFamily> families, AffixKind kind) => rolled.Count(affix => affix.Kind == kind) >= kindCap ? []
			: [.. families.Where(Eligible)];

		List<AffixFamily> prefixes = Open(prefixFamilies, AffixKind.Prefix);
		List<AffixFamily> suffixes = Open(suffixFamilies, AffixKind.Suffix);
		if (prefixes.Count == 0 && suffixes.Count == 0) { return null; }

		// With both kinds open, a fair coin picks the kind first.
		bool prefix = suffixes.Count == 0 || prefixes.Count > 0 && rng.RandiRange(0, 1) == 0;
		List<AffixFamily> open = prefix ? prefixes : suffixes;
		AffixFamily family = Weighted.Pick(open, family => family.Weight, rng) ?? open[0];
		return family.Roll(prefix ? AffixKind.Prefix : AffixKind.Suffix, rng);
	}
}