namespace RogueGauntlet.Tests;

using System.Linq;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The Forsaken Warden rewards like a Diablo II boss, with its own realm's tier at a better quality: every drop is a
/// never-cursed tier-1 weapon, through its own loot table and the gatekeeper creation policy wired on its loot component.
/// The gatekeeper ladder never rolls below Magic and introduces Rare at the ordinary ladder's depth, so the Warden's
/// drops are Magic or, now and then, Rare, and deeper gatekeepers grow their Rare share.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class GatekeeperRewardTest
{
	[TestCase]
	public void TheWardenDropsATierOneWeaponOfMagicOrBetterThatIsNeverCursed()
	{
		var definition = TestFactories.Load<MonsterDefinition>("res://scenes/enemies/forsaken_warden/forsaken_warden_definition.tres");
		ItemCreationPolicy policy = definition.Loot?.CreationPolicy;
		AssertObject(policy).IsNotNull();

		FloorPlace place = TestFactories.Load<WorldAtlas>(TestFactories.AtlasPath).Place(TestFactories.GarrisonGatekeeperDepth, 1);
		using var rng = GenerationRandom.Create(42, "warden-reward");
		for (int i = 0; i < 200; i++)
		{
			var weapon = ItemFactory.Create(definition.Loot.Table.PickEntry(place, rng).Item, policy, place, rng) as Weapon;
			AssertObject(weapon).IsNotNull();
			AssertInt(weapon.Tier).IsEqual(1);
			AssertBool(weapon.Quality >= ItemQuality.Magic).IsTrue();
			AssertBool(weapon.IsCursed).IsFalse();
		}
	}

	/// <summary>Every gatekeeper's drop suits the hero's class about four times in five, and now and then another class.</summary>
	[TestCase]
	public void GatekeepersMostlyDropWeaponsTheHerosClassFavors()
	{
		var atlas = TestFactories.Load<WorldAtlas>(TestFactories.AtlasPath);
		var tables = new (string Path, uint Depth)[] { ("forsaken_warden/forsaken_warden", 5), ("minotaur/minotaur", 10),
			("gelatinous_cube/gelatinous_cube", 15), ("golem/stone_golem", 20), ("vampire_overlord/vampire_overlord", 23), ("demon/demon", 25) };
		var loot = tables.Select(entry => (Table: TestFactories.Load<LootTable>($"res://scenes/enemies/{entry.Path}_loot.tres"), entry.Path, entry.Depth)).ToList();
		foreach (string id in new[] { "barbarian", "knight", "mage", "rogue" })
		{
			var kit = TestFactories.Load<CharacterClass>($"res://scenes/player/classes/class_{id}.tres").Kit;
			foreach (var (table, path, depth) in loot)
			{
				var place = atlas.Place(depth, 1, kit);
				using var rng = GenerationRandom.Create(42, path);
				float share = Enumerable.Range(0, 1000).Count(_ => kit.FavoredGear.HasFlag(GearFamilies.Of(table.PickEntry(place, rng).Item))) / 1000f;
				AssertFloat(share).OverrideFailureMessage($"{id}, {path}: {share:P0}").IsBetween(.75f, .85f);
			}
		}
	}

	[TestCase]
	public void GatekeeperRareSharesFollowTheOrdinaryLadderIntroduction()
	{
		var gatekeeper = TestFactories.Load<QualityLadder>("res://scenes/items/quality/quality_ladder_gatekeeper.tres");
		var ordinary = TestFactories.Load<QualityLadder>("res://scenes/items/quality/quality_ladder.tres");
		var atlas = TestFactories.Load<WorldAtlas>(TestFactories.AtlasPath);
		uint rareDepth = ordinary.Level(ItemQuality.Rare).Placement.FirstDepthIn(atlas);
		float RareShare(uint depth) => gatekeeper.Level(ItemQuality.Rare).WeightAt(atlas.Place(depth, 1))
			/ gatekeeper.Levels.Sum(level => level.WeightAt(atlas.Place(depth, 1)));

		AssertFloat(RareShare(rareDepth - 1)).IsEqual(0f);
		AssertFloat(RareShare(rareDepth)).IsGreater(0f);
		AssertFloat(RareShare(12)).IsGreater(RareShare(6));
		AssertFloat(RareShare(24)).IsGreater(RareShare(12));
		for (uint depth = 1; depth <= 24; depth++)
		{
			foreach (var quality in new[] { ItemQuality.Poor, ItemQuality.Normal, ItemQuality.Superior })
				AssertFloat(gatekeeper.Level(quality).WeightAt(atlas.Place(depth, 1))).IsEqual(0f);
		}
	}
}
