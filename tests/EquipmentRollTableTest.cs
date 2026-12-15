namespace RogueGauntlet.Tests;

using System.Collections.Generic;
using System.Linq;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// <see cref="EquipmentRollTable"/> rules: adjectives come from the quality's list, affixes respect their introduction depth,
/// an item holds one affix per family and at most half its count, rounded up, of each kind. Needs the Godot runtime
/// because tables and affixes are Resources and the RNG is Godot's <c>RandomNumberGenerator</c>.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class EquipmentRollTableTest
{
	private static Affix MakeAffix(string name, string group, int minDepth = 1) => new()
	{
		NameFragment = name,
		Group = group,
		Placement = minDepth > 1 ? TestFactories.DeepBand(minDepth) : null,
		Modifiers = [new AffixModifierRange { Stat = StatType.Armor, Op = ModifierOp.Flat, MinValue = 1, MaxValue = 1 }],
	};

	[TestCase]
	public void AdjectivesComeFromTheQualityListAndOnlyPoorAndSuperiorGetOne()
	{
		var table = new EquipmentRollTable { PoorAdjectives = ["cracked"], SuperiorAdjectives = ["shiny", "polished"] };
		var rng = new RandomNumberGenerator { Seed = 1 };

		AssertString(table.RollAdjective(ItemQuality.Poor, rng)).IsEqual("cracked");
		AssertBool(table.SuperiorAdjectives.Contains(table.RollAdjective(ItemQuality.Superior, rng))).IsTrue();
		AssertString(table.RollAdjective(ItemQuality.Normal, rng)).IsEqual("");
		AssertString(table.RollAdjective(ItemQuality.Magic, rng)).IsEqual("");
	}

	[TestCase]
	public void AffixesNeverRollBeforeTheirIntroductionDepth()
	{
		var table = new EquipmentRollTable
		{
			Prefixes = [MakeAffix("Shallow", "a"), MakeAffix("Deep", "b", minDepth: 20)],
			Suffixes = [MakeAffix("of Shallows", "c")],
		};
		var rng = new RandomNumberGenerator { Seed = 42 };
		var place = TestFactories.DeepPlace(5);

		for (int i = 0; i < 200; i++)
		{
			AssertBool(table.RollAffixes(place, 2, rng).Any(affix => affix.NameFragment == "Deep")).IsFalse();
		}
	}

	[TestCase]
	public void ItemsHoldOneAffixPerFamilyAndRespectKindCaps()
	{
		var table = new EquipmentRollTable
		{
			Prefixes = [MakeAffix("Sturdy", "plating"), MakeAffix("Fortified", "plating"), MakeAffix("Keen", "keenness"),
				MakeAffix("Deadly", "keenness"), MakeAffix("Warded", "warding"), MakeAffix("Rooted", "earth_resistance")],
			Suffixes = [MakeAffix("of the Ox", "strength"), MakeAffix("of the Titan", "strength"), MakeAffix("of the Fox", "dexterity"),
				MakeAffix("of the Owl", "intelligence"), // an element suffix shares its prefix's family, so an item holds one or the other
				MakeAffix("of the Golem", "earth_resistance")],
		};
		var rng = new RandomNumberGenerator { Seed = 7 };
		var place = TestFactories.DeepPlace(24);

		for (int i = 0; i < 300; i++)
		{
			int count = 1 + i % 4;
			RolledAffix[] rolled = table.RollAffixes(place, count, rng);
			int cap = (count + 1) / 2;
			AssertInt(rolled.Length).IsEqual(count);
			AssertInt(rolled.Select(affix => affix.Group).Distinct().Count()).IsEqual(rolled.Length);
			AssertInt(rolled.Count(affix => affix.Kind == AffixKind.Prefix)).IsLessEqual(cap);
			AssertInt(rolled.Count(affix => affix.Kind == AffixKind.Suffix)).IsLessEqual(cap);
		}
	}

	/// <summary>
	/// A family's tiers form one ladder its rolls climb with depth: it rolls its first tier's weakest value where it appears,
	/// never a tier before that tier is introduced, a little more on every floor instead of in steps as tiers arrive, and
	/// past its last tier's range deep down. A penalty climbs the same way, from its mildest value to its harshest.
	/// </summary>
	[TestCase]
	public void AffixFamiliesClimbTheirLadderWithDepth()
	{
		Affix Tier(string name, int introduction, float min, float max) => new()
		{
			NameFragment = name,
			Group = "strength",
			Placement = introduction > 1 ? TestFactories.DeepBand(introduction) : null,
			Modifiers = [new AffixModifierRange { Stat = StatType.Strength, MinValue = min, MaxValue = max }],
		};
		var table = new EquipmentRollTable { Suffixes = [Tier("of the Ox", 1, 1, 2), Tier("of the Titan", 8, 3, 4), Tier("of the Giant", 16, 5, 7)] };
		var rng = new RandomNumberGenerator { Seed = 5 };
		RolledAffix[] Rolls(uint depth)
		{
			var place = TestFactories.DeepPlace(depth);
			return [.. Enumerable.Range(0, 200).Select(_ => table.RollAffixes(place, 1, rng)[0])];
		}
		static float Mean(RolledAffix[] rolls) => rolls.Average(affix => affix.Modifiers[0].Value);

		AssertBool(Rolls(1).All(affix => affix.NameFragment == "of the Ox" && affix.Modifiers[0].Value == 1)).IsTrue();
		AssertBool(Rolls(7).Any(affix => affix.NameFragment != "of the Ox")).IsFalse();
		AssertBool(Rolls(15).Any(affix => affix.NameFragment == "of the Giant")).IsFalse();
		var means = new Dictionary<uint, float>();
		float previous = 0;
		foreach (uint depth in new uint[] { 1, 4, 7, 8, 12, 15, 16, 20, 30 })
		{
			float mean = means[depth] = Mean(Rolls(depth));
			// Whole points hold a value for a few floors, but it never falls back.
			AssertFloat(mean).OverrideFailureMessage($"depth {depth}: {mean:0.00} after {previous:0.00}").IsGreaterEqual(previous);
			previous = mean;
		}
		// A tier's arrival moves the odds by one floor's worth, not half the family at once, and each tier lifts the family.
		AssertFloat(means[8] - means[7]).IsLess(.5f);
		AssertFloat(means[16] - means[15]).IsLess(.5f);
		AssertFloat(means[30]).IsGreater(means[16]);
		AssertFloat(means[16]).IsGreater(means[8]);
		AssertFloat(means[8]).IsGreater(means[1]);
		AssertBool(Rolls(40).Any(affix => affix.Modifiers[0].Value > 7)).IsTrue();

		var penalty = new Affix { NameFragment = "of Frailty", Modifiers = [new AffixModifierRange { Stat = StatType.Strength, MinValue = -3, MaxValue = -1 }] };
		AssertFloat(penalty.RollModifiers(0)[0].Value).IsEqual(-1f);
		AssertFloat(penalty.RollModifiers(1)[0].Value).IsEqual(-3f);
	}

	[TestCase]
	public void FractionalAffixesRoundToWholePercentsInsteadOfZero()
	{
		var keen = new Affix
		{
			NameFragment = "Keen",
			Modifiers = [new AffixModifierRange { Stat = StatType.CritChance, MinValue = 0.02f, MaxValue = 0.04f }],
		};
		var percents = new System.Collections.Generic.HashSet<float>();
		for (int i = 0; i <= 10; i++)
		{
			float percent = keen.Roll(AffixKind.Prefix, i / 10f).Modifiers[0].Value * 100f;
			AssertFloat(percent).IsEqualApprox(Mathf.Round(percent), 0.0001f);
			percents.Add(Mathf.Round(percent));
		}
		// Whole percents across the range, never whole points (which would round every roll to 0).
		AssertArray(percents.Order().ToArray()).ContainsExactly(2f, 3f, 4f);
	}

	[TestCase]
	public void AuthoredTablesAreValidAndEveryAffixHasAFamily()
	{
		foreach (string name in new[] { "ring", "amulet", "metal_weapon", "wooden_weapon", "shield" })
		{
			var table = TestFactories.Load<EquipmentRollTable>($"res://scenes/items/quality/tables/{name}.tres");
			AssertArray(table.Validate()).OverrideFailureMessage($"{name} is invalid").IsEmpty();
			AssertInt(table.PoorAdjectives.Length).IsGreater(0);
			AssertInt(table.SuperiorAdjectives.Length).IsGreater(0);
			AssertInt(table.Prefixes.Length).IsGreater(0);
			AssertInt(table.Suffixes.Length).IsGreater(0);
			AssertBool(table.Prefixes.Concat(table.Suffixes).All(affix => !string.IsNullOrEmpty(affix.Group))).IsTrue();
		}
	}
}
