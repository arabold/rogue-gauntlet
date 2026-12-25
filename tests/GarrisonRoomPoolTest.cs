namespace RogueGauntlet.Tests;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>The production room pool: every type drawable, seeded replay, and the actual first three floors it builds.</summary>
[TestSuite, RequireGodotRuntime]
public partial class GarrisonRoomPoolTest
{
	private const string Preset = TestFactories.RoomPoolPath;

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

	/// <summary>Every room type in the pool can be drawn: some realm's view holds it, only realms it is tagged for do, and its weight is positive.</summary>
	[TestCase]
	public void EveryPooledRoomTypeIsDrawnByTheRealmsItBelongsTo()
	{
		var pool = TestFactories.RoomPool();
		var drawn = new HashSet<RoomDefinition>();
		foreach (var realm in TestFactories.Looks)
		{
			var realmPool = pool.ForLook(realm);
			AssertBool(realmPool.Rooms.Length > 0).OverrideFailureMessage($"{realm}: no room types").IsTrue();
			foreach (var type in realmPool.Rooms)
			{
				AssertBool(type.Looks.Contains(realm)).OverrideFailureMessage($"{realm} draws {type.Id}, which is not tagged for it").IsTrue();
				AssertFloat(type.Weight).OverrideFailureMessage($"{realm}: {type.Id} can never be drawn").IsGreater(0);
				drawn.Add(type);
			}
		}
		AssertArray(pool.Rooms.Where(type => !drawn.Contains(type)).Select(type => type.Id).ToArray()).IsEmpty();
	}

	[TestCase]
	public async Task ThreeDepthsKeepConnectedGeometryEncountersAndReachableSpawns()
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var scope = runner;
		var generator = level.MapGenerator;
		AssertString(generator.Rooms.ResourcePath).IsEqual(Preset);
		var encounters = (EncounterCatalog)generator.MobFactory;
		var garrison = generator.Atlas.Realms[0];
		string failure = "";
		level.GenerationFailed += error => failure = error;
		const ulong runSeed = 23;
		// One floor of each kind: an ordinary floor, the nest floor and the gatekeeper floor.
		foreach (int floor in new[] { 1, RealmEncounterProfile.NestFloor, garrison.FloorCount })
		{
			uint depth = generator.Atlas.DepthOf(garrison, floor);
			bool nestFloor = floor == RealmEncounterProfile.NestFloor, gatekeeperFloor = floor == garrison.FloorCount;
			level.ConfigureGeneration(new RunState(runSeed), depth, null, null);
			failure = "";
			level.Generate();
			AssertString(failure).OverrideFailureMessage($"seed={runSeed} depth={depth}: {failure}").IsEmpty();
			AssertArray(TestFactories.ConnectivityFailures(generator).ToArray()).OverrideFailureMessage($"seed={runSeed} depth={depth}").IsEmpty();
			// Every pack's members are placed, and stand together in one room around the pack's first member;
			// buried ones lie at the graves all over that room.
			static bool IsBuried(SpawnPoint spawn) => spawn.Scenes[0].ResourcePath.EndsWith("_buried.tscn");
			using var encounterRng = GenerationRandom.Create(generator.Seed, GenerationRandom.Monsters);
			var packs = encounters.CreatePacks(generator.CurrentPlace, level.ThreatProfile, encounterRng, generator.Floor.Sites);
			int replaced = gatekeeperFloor ? 1 : nestFloor ? MapGenerator.NestsPerFloor : 0;
			// The gatekeeper brings its escort into the place of the ordinary pack it takes; residents keep theirs.
			int escort = gatekeeperFloor ? EncounterCatalog.EscortOf(generator.Floor.Encounter.Gatekeeper).Length : 0;
			AssertInt(generator.EnemySpawnPoints.Count).OverrideFailureMessage($"seed={runSeed} depth={depth}: spawns {string.Join(" ", generator.EnemySpawnPoints.Select(spawn => spawn.PersistentId))}; packs {string.Join(" ", packs.Select(pack => $"{pack.LairRoomId}:{pack.Members.Length}"))}").IsEqual(replaced + escort + packs.Where(pack => pack.LairRoomId >= 0).Sum(pack => pack.Members.Length)
				+ packs.Where(pack => pack.LairRoomId < 0).Skip(replaced).Sum(pack => pack.Members.Length));
			var ordinary = generator.EnemySpawnPoints.Where(spawn => spawn.PersistentId.Contains(":pack:") && !generator.Floor.IsNest(spawn));
			foreach (var pack in ordinary.GroupBy(spawn => spawn.PersistentId[..spawn.PersistentId.LastIndexOf(':')]))
			{
				Vector3 lead = pack.First().GlobalPosition;
				AssertBool(pack.All(spawn => (IsBuried(spawn) || spawn.GlobalPosition.HorizontalDistanceTo(lead) <= MapGenerator.PackRadius + .01f)
					&& generator.Floor.RoomIdAt(spawn.GlobalPosition) == generator.Floor.RoomIdAt(lead))).OverrideFailureMessage(pack.Key).IsTrue();
			}
			// Monsters keep the rules their pack's anchor keeps: off props and decoration, clear of the arrival and stairs.
			// A nest is a prop itself, so its own tile counts as occupied once it stands there, and a buried monster shares its grave's.
			foreach (var spawn in generator.EnemySpawnPoints.Where(spawn => spawn != generator.Floor.GatekeeperSpawn && !generator.Floor.IsNest(spawn)))
			{
				Vector2I tile = generator.Floor.Map.WorldToTile(spawn.GlobalPosition);
				AssertBool((!IsBuried(spawn) && generator.Floor.IsOccupied(tile.X, tile.Y)) || generator.Floor.IsInSpawnClearance(spawn.GlobalPosition,
					spawn.PersistentId.Contains(":escort:") ? generator.Floor.GatekeeperSpawn.GlobalPosition : null))
					.OverrideFailureMessage($"seed={runSeed} {spawn.PersistentId}").IsFalse();
			}
			AssertInt(generator.EnemySpawnPoints.Count(generator.Floor.IsNest)).IsEqual(nestFloor ? MapGenerator.NestsPerFloor : 0);
			AssertBool(level.Floor.Rooms.Any(room => room.WayOut?.IsSealed == true)).IsEqual(gatekeeperFloor);
			if (gatekeeperFloor) AssertInt(generator.EnemySpawnPoints.Count(spawn => spawn.PersistentId == level.Encounters.GatekeeperId)).IsEqual(1);
			AssertBool(generator.EnemySpawnPoints.All(spawn => generator.Floor.IsReachable(spawn.GlobalPosition))).IsTrue();
			AssertString(UnreachableLoot(generator)).OverrideFailureMessage($"seed={runSeed} depth={depth}").IsEmpty();
			// The shipped floor replays exactly, furnishing included; checked once, on the nest floor with its packs and nests.
			if (nestFloor)
			{
				string first = Fingerprint(generator);
				level.Generate();
				AssertString(Fingerprint(generator)).IsEqual(first);
			}
			await TestFactories.AwaitPhysicsFrames(runner, 1);
		}
	}

	/// <summary>Pickups and traps lie on reachable floor; a chest blocks its own cells, so it needs reachable floor beside it.</summary>
	private static string UnreachableLoot(MapGenerator generator)
	{
		foreach (var node in generator.FloorContent.FindChildren("*", "", true, false).OfType<Node3D>())
		{
			bool chest = node.HasMeta("persistent_id") && node.GetMeta("persistent_id").AsString().Contains(":chest:");
			if ((chest || node is LootableItem or PressurePlate) && !TestFactories.IsLootReachable(generator.Floor, node))
				return $"{node.Name} at {node.GlobalPosition}";
		}
		return "";
	}

	private static string Fingerprint(MapGenerator generator) => string.Join("|", generator.Map.Tiles.Cast<MapTile>())
		+ string.Join("|", generator.EnemySpawnPoints.Select(spawn => $"{spawn.PersistentId}:{spawn.Scenes[0].ResourcePath}:{spawn.GlobalTransform}"))
		+ string.Join("|", generator.FloorContent.GetChildren().OfType<Room>()
			.SelectMany(room => room.GetNode("Props").GetChildren().OfType<Node3D>()).Select(prop => $"{prop.GetMeta("prop_id")}:{prop.GlobalTransform}"));
}