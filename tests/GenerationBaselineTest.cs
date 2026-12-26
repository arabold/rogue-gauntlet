namespace RogueGauntlet.Tests;

using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Verifies actual streams, selected encounter scenes/transforms, floor loot and reward rolls.
/// Comparisons are within a build; they do not freeze historical generator outputs.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public partial class GenerationBaselineTest
{
	/// <summary>A missing corridor floor or wall style must reach Level.GenerationFailed instead of aborting startup with a null reference.</summary>
	[TestCase]
	public async Task MissingCorridorPaletteIsRejectedBeforeRoomsArePlaced()
	{
		var (runner, generator) = await TestFactories.LoadGenerator(new PackedRoomLayout());
		using (runner)
		{
			var realm = generator.Atlas.Realms[0];
			var authored = realm.Corridors;
			foreach (bool missingFloor in new[] { true, false })
			{
				realm.Corridors = new DungeonTileFactory
				{
					Floor = missingFloor ? null : authored.Floor,
					Walls = missingFloor ? authored.Walls : null,
				};
				string message = "";
				try { generator.GenerateMap(); }
				catch (InvalidOperationException error) { message = error.Message; }
				AssertString(message).OverrideFailureMessage($"missing floor: {missingFloor}").Contains("assign the corridor floor material and wall style");
				AssertInt(generator.FloorContent.GetChildCount()).IsEqual(0);
			}
		}
	}

	[TestCase]
	public async Task MissingExitRetriesInsteadOfDeliveringADeadEnd()
	{
		using var pool = (RoomPool)TestFactories.RoomPool().Duplicate();
		pool.Exits = pool.Entrances; // no descent anchor in the would-be exit
		var (runner, generator) = await TestFactories.LoadGenerator(new PackedRoomLayout(), pool);
		using (runner)
		{
			generator.MaxRooms = 1;
			string message = "";
			try { generator.GenerateMap(); }
			catch (InvalidOperationException error) { message = error.Message; }
			AssertString(message).Contains("required stairs");
			AssertBool(generator.Floor.IsFrozen).IsFalse();
		}
	}

	/// <summary>Force a spatial failure after an entrance has already been allocated.</summary>
	private sealed partial class CrowdedFirstLayout : PackedRoomLayout
	{
		public Room RejectedEntrance { get; private set; }

		public override FloorPlan GenerateLayout(MapData map, FloorBuildContext context)
		{
			if (RejectedEntrance is null)
			{
				RejectedEntrance = context.Pool.CreateEntrance(context.Rng).PrimaryRoom;
				throw new RoomFitException("No space for the next room.");
			}
			return base.GenerateLayout(map, context);
		}
	}

	[TestCase]
	public async Task AnExhaustedRoomReleasesThePartialLayoutAndRetriesTheFloor()
	{
		var layout = new CrowdedFirstLayout();
		var (runner, generator) = await TestFactories.LoadGenerator(layout);
		using var cleanup = runner;
		generator.GenerateMap();
		AssertBool(GodotObject.IsInstanceValid(layout.RejectedEntrance)).IsFalse();
		AssertBool(generator.Floor.Arrival != null && generator.Floor.Descent != null).IsTrue();
	}

	[TestCase]
	public void DrawingOneDomainDoesNotAdvanceOtherDomainsOrGlobalRandom()
	{
		var expected = new LevelGenerationContext(42);
		var actual = new LevelGenerationContext(42);
		GD.Seed(1234);
		uint globalExpected = GD.Randi();
		GD.Seed(1234);
		for (int i = 0; i < 100; i++)
		{
			actual.Items.Randi();
			actual.Decoration.Randi();
		}
		AssertBool(actual.Layout.Randi() == expected.Layout.Randi()).IsTrue();
		AssertBool(actual.Encounters.Randi() == expected.Encounters.Randi()).IsTrue();
		AssertBool(GD.Randi() == globalExpected).IsTrue();
	}

	[TestCase]
	public void SourceRewardRollsAreIndependentOfActivationOrder()
	{
		var table = TestFactories.Load<LootTable>("res://scenes/items/loot/loot_chest_common.tres");
		string a = RollReward(table, "chest:a");
		string b = RollReward(table, "monster:b");
		GD.Seed(9876);
		for (int i = 0; i < 100; i++) { GD.Randi(); }
		AssertString(RollReward(table, "monster:b")).IsEqual(b);
		AssertString(RollReward(table, "chest:a")).IsEqual(a);
	}

	[TestCase]
	public async Task RegenerationReproducesLayoutEncountersAndItemsWithoutAdvancingGameplayLoot()
	{
		var (runner, generator) = await TestFactories.LoadGenerator(new PackedRoomLayout());
		using var scope = runner;
		TestFactories.WireLootScenes(generator);
		generator.MapWidth = generator.MapDepth = 40;
		generator.MaxRooms = 12;
		generator.MinChests = generator.MaxChests = 2;
		generator.MinLooseItems = generator.MaxLooseItems = 3;
		generator.DungeonDepth = 4;
		generator.Seed = RunState.GetLevelSeed(12345, 4);
		uint lootCounter = GameSession.Instance.Run.LootRollsConsumed;
		generator.GenerateMap();
		string first = Fingerprint(generator);
		AssertInt(generator.EnemySpawnPoints.Count).IsGreater(0);
		AssertInt(generator.FloorContent.GetChildren().OfType<LootableItem>().Count()).IsGreater(0);
		await TestFactories.AwaitPhysicsFrames(runner, 1);

		for (int i = 0; i < 100; i++) { GD.Randi(); }
		// Creation requests for other sources and unrelated streams must not affect regeneration.
		using var otherReward = generator.CreateSourceLootRng("another-source");
		otherReward.Randi();
		generator.GenerateMap();
		AssertString(Fingerprint(generator)).IsEqual(first);
		AssertBool(GameSession.Instance.Run.LootRollsConsumed == lootCounter).IsTrue();
		await TestFactories.AwaitPhysicsFrames(runner, 1);
	}

	private static string RollReward(LootTable table, string source)
	{
		using var rng = GenerationRandom.Create(42, GenerationRandom.Loot, source);
		FloorPlace place = TestFactories.Load<WorldAtlas>(TestFactories.AtlasPath).Place(4, 1);
		var result = new StringBuilder();
		for (int i = 0; i < 5; i++)
		{
			LootTableItem entry = table.PickEntry(place, rng);
			result.Append(ItemFingerprint(ItemFactory.Create(entry.Item, TestFactories.Load<ItemCreationPolicy>("res://scenes/items/dungeon_item_policy.tres"), place, rng, $"{source}:{i}"))).Append('|');
		}
		return result.ToString();
	}

	private static string Fingerprint(MapGenerator generator)
	{
		var result = new StringBuilder();
		for (int z = 0; z < generator.Map.Height; z++)
		{
			for (int x = 0; x < generator.Map.Width; x++)
			{
				result.Append((int)generator.Map.Tiles[x, z]);
			}
		}
		foreach (SpawnPoint spawn in generator.EnemySpawnPoints)
		{
			result.Append(spawn.PersistentId).Append(spawn.Scenes[0].ResourcePath)
				.Append(spawn.GlobalTransform);
		}
		foreach (Node3D node in generator.FloorContent.GetChildren().OfType<Node3D>())
		{
			if (node is not (Chest or LootableItem)) { continue; }
			result.Append(node.GlobalTransform).Append(node.GetMeta("persistent_id"));
			if (node is LootableItem pickup)
			{
				result.Append(pickup.Quantity).Append(ItemFingerprint(pickup.Item));
			}
		}
		return result.ToString();
	}

	private static string ItemFingerprint(Item item)
	{
		var result = new StringBuilder(item.DefinitionPath).Append(item.InstanceId);
		if (item is FoodItem food) { result.Append(food.IsPoisoned); }
		if (item is not EquipableItem equipment) { return result.ToString(); }
		result.Append(equipment.Quality).Append(equipment.QualityAdjective).Append(equipment.MagnitudeScale);
		foreach (RolledAffix affix in equipment.Affixes)
		{
			result.Append(affix.NameFragment);
			foreach (StatModifier modifier in affix.Modifiers)
			{
				result.Append(modifier.Stat).Append(modifier.Op).Append(modifier.Value);
			}
		}
		return result.ToString();
	}
}