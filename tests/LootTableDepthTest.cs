namespace RogueGauntlet.Tests;

using Godot;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Depth-banding tests for <see cref="LootTable"/>/<see cref="LootTableItem"/>: entries must only be picked where their
/// placement's band admits the floor, or their tier's gear band in a <see cref="LootPool"/> that drops by tier, and
/// quantity must scale with depth. These need the Godot runtime because both types are Resources and the RNG is Godot's
/// <c>RandomNumberGenerator</c>.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class LootTableDepthTest
{
	private static FloorPlace At(uint depth) => TestFactories.DeepPlace(depth);

	/// <summary>An entry banded from depth <paramref name="from"/> to <paramref name="until"/>, 0 leaving a side open.</summary>
	private static LootTableItem MakeItem(int from, int until, float weight = 1f) => new()
	{
		Item = new Item(),
		Weight = weight,
		Placement = from == 0 && until == 0 ? null : TestFactories.DeepBand(from, until),
	};

	private static LootTableItem MakeEquipment(int tier)
	{
		var item = new EquipableItem();
		item.Set(EquipableItem.PropertyName.Tier, tier);
		return new LootTableItem { Item = item };
	}

	[TestCase]
	public void ChestRerollsEqualSmallerAndRepeatedPacks()
	{
		var place = At(3);
		var pack = TestFactories.Load<Backpack>("res://scenes/items/backpacks/backpack_reinforced.tres");
		var apple = TestFactories.Load<Item>("res://scenes/items/food/food/food_apple_red.tres");
		var packs = new LootTableGroup { Weight = 1000, Pool = new LootPool { Items = [new() { Item = pack }] } };
		var food = new LootTableGroup { Pool = new LootPool { Items = [new() { Item = apple }] } };
		var table = new LootTable { Groups = [packs, food] };
		Item[] Open(int capacity)
		{
			using var rng = GenerationRandom.Create(42, "reroll");
			return [.. LootTableComponent.GenerateOutcome(table, null, 1, 2, 2, place, rng, "chest", capacity).Select(drop => drop.Item)];
		}

		AssertBool(Open(20) is [Backpack { Capacity: 25 }, FoodItem]).IsTrue();
		AssertBool(Open(25) is [FoodItem, FoodItem]).IsTrue();
		AssertBool(Open(30) is [FoodItem, FoodItem]).IsTrue();
		table.Groups = [packs];
		AssertInt(Open(30).Length).IsEqual(0);
	}

	/// <summary>
	/// Gold and secret chests can turn up every pack the Quartermaster sells, but only on floors before he first stocks
	/// it: a lucky find comes early, never as a second copy of what the shelf already offers.
	/// </summary>
	[TestCase]
	public void ChestBackpacksCanTurnUpBeforeTheirFirstShop()
	{
		var atlas = TestFactories.Load<WorldAtlas>(TestFactories.AtlasPath);
		var shop = TestFactories.Load<ShopProfile>("res://scenes/shops/quartermaster_profile.tres");
		FloorPlace[] places = [.. Enumerable.Range(1, (int)atlas.LastDepth).Select(depth => atlas.Place((uint)depth, 42))];
		Backpack[] packs = [.. shop.Stock.SelectMany(stock => stock.Pool.Items).Select(entry => entry.Item).OfType<Backpack>()];
		AssertArray(packs).IsNotEmpty();
		foreach (string rarity in new[] { "uncommon", "rare" })
		{
			var table = TestFactories.Load<LootTable>($"res://scenes/items/loot/loot_chest_{rarity}.tres");
			foreach (Backpack pack in packs)
			{
				uint shelved = places.First(place => shop.Stock.Any(stock => stock.Pool.Candidates(place)
					.Any(candidate => candidate.Entry.Item == pack))).Depth;
				uint[] found = [.. places.Where(place => table.Entries.Any(entry => entry.Item == pack && entry.IsEligibleAt(place)))
					.Select(place => place.Depth)];
				AssertArray(found).OverrideFailureMessage($"{rarity} chests never drop {pack.Name}").IsNotEmpty();
				AssertBool(found.All(depth => depth < shelved))
					.OverrideFailureMessage($"{rarity} chests drop {pack.Name} at depth {found.DefaultIfEmpty().Max()}, once the shop sells it from {shelved}").IsTrue();
			}
		}
	}

	[TestCase]
	public void TieredPoolsDropEquipmentInItsTiersBand()
	{
		// Two three-floor realms without overlap: tier 1 drops at depths 1–3, tier 2 from 4 on, and tier 3 never.
		var atlas = new WorldAtlas { Realms = [TestFactories.Realm("first", floors: 3), TestFactories.Realm("second", floors: 3)], GearOverlapFloors = 0 };
		var first = MakeEquipment(1);
		var second = MakeEquipment(2);
		var third = MakeEquipment(3);
		var untiered = MakeEquipment(0);
		var supply = new LootTableItem { Item = new Item(), Placement = new PlacementProfile { FromTier = 2, FromFloor = 2 } };
		var pool = new LootPool { Items = [first, second, third, untiered, supply], DropsByTier = true };
		var table = new LootTable { Groups = [new LootTableGroup { Weight = 1, Pool = pool }] };
		using var rng = GenerationRandom.Create(42, "tier-band-test");
		foreach ((uint depth, LootTableItem[] expected) in new (uint, LootTableItem[])[]
		{
			(1, [first, untiered]), (3, [first, untiered]), (4, [second, untiered]), (30, [second, untiered, supply]),
		})
		{
			var place = atlas.Place(depth, 1);
			var picked = Enumerable.Range(0, 200).Select(_ => table.PickEntry(place, rng)).ToHashSet();
			AssertBool(picked.SetEquals(expected)).OverrideFailureMessage($"depth {depth}").IsTrue();
		}

		// Outside a pool that drops by tier, equipment keeps its own (here open) placement, like a boss's flat reward table.
		AssertObject(new LootTable { Items = [second] }.PickEntry(atlas.Place(1, 1), rng)).IsEqual(second);

		// A realm past the last tier, as the Sanctum is, brings none of its own: the last tier keeps dropping through it.
		var longer = new WorldAtlas { Realms = [.. atlas.Realms, TestFactories.Realm("third", floors: 3)], GearTiers = 2, GearOverlapFloors = 0 };
		AssertObject(longer.GearBand(2)).IsEqual(new Vector2I(4, 0));
		AssertObject(longer.GearBand(3)).IsEqual(Vector2I.Zero);
	}

	/// <summary>
	/// The run's deal spreads each tier's pieces of one kind over its realm's first four floors, the first on the first
	/// floor, in an order that differs between runs; each piece then drops to the end of its band, weighted up on its
	/// debut depth and the next.
	/// </summary>
	[TestCase]
	public void TheRunsDealSpreadsEachKindsDebutsOverItsRealm()
	{
		var atlas = new WorldAtlas { Realms = [TestFactories.Realm("first"), TestFactories.Realm("second")], GearOverlapFloors = 0 };
		LootTableItem Piece(string name, ValidSlots slots)
		{
			var item = new EquipableItem { ResourceName = name, ValidSlots = slots };
			item.Set(EquipableItem.PropertyName.Tier, 1);
			return new LootTableItem { Item = item };
		}
		var blades = Enumerable.Range(0, 8).Select(i => Piece($"blade{i}", ValidSlots.WeaponHand)).ToArray();
		var helmet = Piece("helmet", ValidSlots.Head);
		var pool = new LootPool { Items = [.. blades, helmet], DropsByTier = true, DebutWeight = 3 };
		var deals = new HashSet<string>();
		for (ulong run = 1; run <= 12; run++)
		{
			var offers = Enumerable.Range(1, 6).Select(depth => pool.Candidates(atlas.Place((uint)depth, run))).ToArray();
			uint DebutOf(LootTableItem entry) => (uint)System.Array.FindIndex(offers, offer => offer.Any(candidate => candidate.Entry == entry)) + 1;
			var debuts = blades.Select(DebutOf).ToArray();
			AssertArray(debuts.Order().ToArray()).OverrideFailureMessage($"run {run}").IsEqual(new uint[] { 1, 1, 2, 2, 3, 3, 4, 4 });
			AssertInt((int)DebutOf(helmet)).IsEqual(1);
			foreach (var (blade, debut) in blades.Zip(debuts))
				for (uint depth = 1; depth <= 6; depth++)
				{
					float weight = offers[depth - 1].FirstOrDefault(candidate => candidate.Entry == blade).Weight;
					float expected = depth < debut || depth > 5 ? 0 : depth <= debut + 1 ? 3 : 1;
					AssertFloat(weight).OverrideFailureMessage($"run {run}, debut {debut}, depth {depth}").IsEqual(expected);
				}
			deals.Add(string.Join(",", debuts));
		}
		AssertInt(deals.Count).IsGreater(6);
	}

	/// <summary>
	/// No class finds its own starting gear: the weapon and armor pools, and so chests, monsters and shelves, skip the
	/// run's starting equipment, which they hold for every other class. Each starting piece's kind is dealt without it, so
	/// another piece of that kind still turns up on the realm's first floor, and the Warden still drops one of its kind.
	/// </summary>
	[TestCase]
	public void NoClassFindsItsOwnStartingGear()
	{
		var atlas = TestFactories.Load<WorldAtlas>(TestFactories.AtlasPath);
		LootPool[] pools = [TestFactories.Load<LootPool>("res://scenes/items/loot/pools/weapons.tres"),
			TestFactories.Load<LootPool>("res://scenes/items/loot/pools/armor.tres")];
		var warden = TestFactories.Load<LootTable>("res://scenes/enemies/forsaken_warden/forsaken_warden_loot.tres");
		static bool SameKind(Item item, EquipableItem piece) => item != piece && item is EquipableItem other
			&& other.Tier == piece.Tier && other.GetType() == piece.GetType() && other.ValidSlots == piece.ValidSlots;
		foreach (string id in new[] { "barbarian", "knight", "mage", "rogue" })
		{
			var hero = TestFactories.Load<CharacterClass>($"res://scenes/player/classes/class_{id}.tres");
			var kit = hero.Kit.StartingGear;
			EquipableItem[] gear = [.. hero.StartingItems.Select(slot => slot?.Item).OfType<EquipableItem>()];
			Item[] bossDrops = [.. warden.Entries.Where(entry => entry.IsEligibleAt(atlas.Place(5, 1, hero.Kit))).Select(entry => entry.Item)];
			AssertBool(bossDrops.Any(item => kit.Contains(item.ResourcePath))).OverrideFailureMessage(id).IsFalse();
			foreach (var piece in gear.Where(piece => warden.Entries.Any(entry => entry.Item == piece)))
				AssertBool(bossDrops.Any(item => SameKind(item, piece))).OverrideFailureMessage($"{id}: Warden {piece.Name}").IsTrue();
			for (ulong run = 1; run <= 4; run++)
			{
				var withoutKit = new HashSet<Item>();
				for (uint depth = 1; depth <= 8; depth++)
				{
					Item[] offered = [.. pools.SelectMany(pool => pool.Candidates(atlas.Place(depth, run, hero.Kit))).Select(candidate => candidate.Entry.Item)];
					AssertBool(offered.Any(item => kit.Contains(item.ResourcePath))).OverrideFailureMessage($"{id}, run {run}, depth {depth}").IsFalse();
					if (depth == 1)
						foreach (var piece in gear)
							AssertBool(offered.Any(item => SameKind(item, piece))).OverrideFailureMessage($"{id}, run {run}: {piece.Name}").IsTrue();
					withoutKit.UnionWith(pools.SelectMany(pool => pool.Candidates(atlas.Place(depth, run))).Select(candidate => candidate.Entry.Item));
				}
				AssertBool(gear.All(withoutKit.Contains)).OverrideFailureMessage($"{id}, run {run}").IsTrue();
			}
		}
	}

	/// <summary>
	/// Every class finds more of the gear it fights in than a run without a class does, and the other classes' gear,
	/// spell crystals and bolts included, still turns up, only less often.
	/// </summary>
	[TestCase]
	public void LootLeansTowardsTheHerosClass()
	{
		var atlas = TestFactories.Load<WorldAtlas>(TestFactories.AtlasPath);
		var chest = TestFactories.Load<LootTable>("res://scenes/items/loot/loot_chest_common.tres");
		var warden = TestFactories.Load<LootTable>("res://scenes/enemies/forsaken_warden/forsaken_warden_loot.tres");
		foreach (string id in new[] { "barbarian", "knight", "mage", "rogue" })
		{
			var kit = TestFactories.Load<CharacterClass>($"res://scenes/player/classes/class_{id}.tres").Kit;
			foreach (var (table, depth) in new[] { (chest, 3u), (chest, 13u), (warden, 5u) })
			{
				var (favored, other) = Count(table, depth, kit);
				var (plainFavored, plainOther) = Count(table, depth, kit with { FavoredGear = GearFamily.None });
				string context = $"{id}, depth {depth}: {favored} of {favored + other}, without a lean {plainFavored} of {plainFavored + plainOther}";
				AssertFloat(favored / (float)(favored + other)).OverrideFailureMessage(context)
					.IsGreater(plainFavored / (float)(plainFavored + plainOther) + 0.08f);
				AssertInt(other).OverrideFailureMessage(context).IsGreater(0);
			}

			(int Favored, int Other) Count(LootTable table, uint depth, HeroKit hero)
			{
				var place = atlas.Place(depth, 1, hero);
				using var rng = GenerationRandom.Create(42, "lean");
				var families = Enumerable.Range(0, 3000).Select(_ => GearFamilies.Of(table.PickEntry(place, rng)?.Item))
					.Where(family => family != GearFamily.None).ToList();
				int favored = families.Count(family => kit.FavoredGear.HasFlag(family));
				return (favored, families.Count - favored);
			}
		}
	}

	/// <summary>
	/// Where a floor offers only the other classes' pieces of a mixed category, the category keeps its share of the drops
	/// and a reward that should suit the hero still drops something.
	/// </summary>
	[TestCase]
	public void AFloorWithoutTheHerosGearStillDropsTheOthers()
	{
		var place = TestFactories.Load<WorldAtlas>(TestFactories.AtlasPath)
			.Place(1, 1, HeroKit.None with { FavoredGear = GearFamily.HeavyArmor });
		var light = new LootTableItem { Item = new Armor { Weight = ArmorWeight.Light, ValidSlots = ValidSlots.Chest } };
		var heavy = new LootTableItem { Item = new Armor { Weight = ArmorWeight.Heavy, ValidSlots = ValidSlots.Chest } };
		heavy.Item.Set(EquipableItem.PropertyName.Tier, 5);
		var armor = new LootTableGroup { Pool = new LootPool { Items = [light, heavy], DropsByTier = true } };
		var trinkets = new LootTableGroup { Pool = new LootPool { Items = [new LootTableItem { Item = new Item() }] } };
		using var rng = GenerationRandom.Create(42, "off-class");

		var mixed = new LootTable { Groups = [armor, trinkets] };
		int drops = Enumerable.Range(0, 4000).Count(_ => mixed.PickEntry(place, rng) == light);
		AssertFloat(drops / 4000f).IsBetween(.47f, .53f);

		var reward = new LootTable { Groups = [armor], FavoredChance = 1 };
		AssertObject(reward.PickEntry(place, rng)).IsEqual(light);
	}

	[TestCase]
	public void TieredPoolsRejectEquipmentPlacements()
	{
		var placed = MakeEquipment(1);
		placed.Placement = new PlacementProfile { FromTier = 1 };
		var pool = new LootPool { Items = [placed, MakeEquipment(3), MakeEquipment(0), MakeItem(5, 0)], DropsByTier = true };
		AssertArray(pool.Validate()).HasSize(1);
	}

	[TestCase]
	public void PickEntryNeverReturnsAnOutOfBandEntry()
	{
		var shallow = MakeItem(0, 3);
		var deep = MakeItem(7, 0);
		var table = new LootTable { Items = [shallow, deep] };
		var rng = new RandomNumberGenerator();
		rng.Seed = 1234;

		var place = At(2);
		for (int i = 0; i < 200; i++)
		{
			LootTableItem picked = table.PickEntry(place, rng);
			AssertObject(picked).IsEqual(shallow);
		}
	}

	[TestCase]
	public void PickEntryReturnsNullWhenNothingIsEligible()
	{
		var deepOnly = MakeItem(10, 0);
		var table = new LootTable { Items = [deepOnly] };
		var rng = new RandomNumberGenerator();

		AssertObject(table.PickEntry(At(1), rng)).IsNull();
	}

	[TestCase]
	public void QuantityAtScalesLinearlyWithDepth()
	{
		var item = MakeItem(0, 0);
		item.Quantity = 5;
		item.QuantityPerDepth = 2f;

		AssertInt(item.QuantityAt(0)).IsEqual(5);
		AssertInt(item.QuantityAt(3)).IsEqual(11);
	}

	[TestCase]
	public void QuantitySpreadVariesPilesWithinItsBand()
	{
		var item = MakeItem(0, 0);
		item.Quantity = 20;
		item.QuantityPerDepth = 5f;
		item.QuantitySpread = 0.4f;
		using var rng = GenerationRandom.Create(7, "spread-test");

		var piles = System.Linq.Enumerable.Range(0, 400).Select(_ => item.RollQuantity(4, rng)).ToArray();
		AssertInt(piles.Min()).IsGreaterEqual(24);
		AssertInt(piles.Max()).IsLessEqual(56);
		AssertInt(piles.Distinct().Count()).IsGreater(10);
	}

	[TestCase]
	public void ZeroBoundsMeanUnbounded()
	{
		var item = MakeItem(0, 0);

		AssertBool(item.IsEligibleAt(At(1))).IsTrue();
		AssertBool(item.IsEligibleAt(At(1000))).IsTrue();
	}

	[TestCase]
	public void MoreWeaponVarietiesDoNotDisplaceTheSupplyBudget()
	{
		var supply = MakeItem(1, 0);
		var weapon = MakeItem(1, 0);
		var variants = System.Linq.Enumerable.Range(0, 20).Select(_ => MakeItem(1, 0)).ToArray();
		var original = new LootTable { Groups = [new LootTableGroup { Weight = 75, Pool = new LootPool { Items = [supply] } }, new LootTableGroup { Weight = 25, Pool = new LootPool { Items = [weapon] } }] };
		var expanded = new LootTable { Groups = [new LootTableGroup { Weight = 75, Pool = new LootPool { Items = [supply] } }, new LootTableGroup { Weight = 25, Pool = new LootPool { Items = variants } }] };
		using var first = GenerationRandom.Create(42, "budget-test");
		using var second = GenerationRandom.Create(42, "budget-test");
		var place = At(1);
		int supplies = 0;
		for (int i = 0; i < 4000; i++)
		{
			bool wasSupply = original.PickEntry(place, first) == supply;
			AssertBool(expanded.PickEntry(place, second) == supply).IsEqual(wasSupply);
			if (wasSupply) { supplies++; }
		}
		AssertBool(supplies > 2800 && supplies < 3200).IsTrue();
	}

	[TestCase]
	public void GroupSelectionSkipsIneligibleAndZeroWeightCategories()
	{
		var shallow = MakeItem(1, 3);
		var deep = MakeItem(10, 0);
		var table = new LootTable { Groups = [new LootTableGroup { Weight = 1, Pool = new LootPool { Items = [shallow] } }, new LootTableGroup { Weight = 999, Pool = new LootPool { Items = [deep] } }] };
		using var rng = GenerationRandom.Create(42, "group-depth-test");
		var place = At(1);
		for (int i = 0; i < 100; i++) { AssertObject(table.PickEntry(place, rng)).IsEqual(shallow); }
		table.Groups[0].Weight = 0;
		AssertObject(table.PickEntry(place, rng)).IsNull();
	}

}