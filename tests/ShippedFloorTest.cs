namespace RogueGauntlet.Tests;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>The game as shipped: every pooled room type can be drawn, and the first realm's floors place their monsters and loot soundly.</summary>
[TestSuite, RequireGodotRuntime]
public class ShippedFloorTest
{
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

	/// <summary>
	/// One floor of each kind: an ordinary floor, the nest floor, which also replays exactly, and the gatekeeper floor.
	/// Connectivity is <see cref="GeneratedFloorSweepTest"/>'s job, nests and gatekeepers <see cref="RealmEncounterTest"/>'s.
	/// </summary>
	[TestCase]
	public async Task EachKindOfFloorPlacesItsPacksAndLootSoundly()
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var scope = runner;
		var generator = level.MapGenerator;
		AssertString(generator.Rooms.ResourcePath).IsEqual(TestFactories.RoomPoolPath);
		var realm = generator.Atlas.Realms[0];
		string failure = "";
		level.GenerationFailed += error => failure = error;
		foreach (int floor in new[] { 1, RealmEncounterProfile.NestFloor, realm.FloorCount })
		{
			uint depth = generator.Atlas.DepthOf(realm, floor);
			level.ConfigureGeneration(new RunState(23), depth, null, null);
			level.Generate();
			AssertString(failure).OverrideFailureMessage($"depth={depth}: {failure}").IsEmpty();
			var failures = PackFailures(level).Concat(SpawnFailures(generator)).Concat(LootFailures(generator)).ToArray();
			AssertArray(failures).OverrideFailureMessage($"depth={depth}:\n  {string.Join("\n  ", failures)}").IsEmpty();
			if (floor == RealmEncounterProfile.NestFloor)
			{
				string first = Fingerprint(generator);
				level.Generate();
				AssertString(Fingerprint(generator)).IsEqual(first);
			}
			await TestFactories.AwaitPhysicsFrames(runner, 1);
		}
	}

	/// <summary>A floor's leftover budget can add a pack that costs more than its last planned one; the cheapest go all the same.</summary>
	[TestCase]
	public void NestsReplaceTheCheapestPacksWhateverTheirOrder()
	{
		(EncounterPack, int)[] Packs(params float[] costs) => [.. costs.Select((cost, index) => (new EncounterPack([], false, [], Cost: cost), index))];

		AssertThat(MapGenerator.ReplacedByNests(Packs(5, 1, 3, 2), 2).Order()).ContainsExactly(1, 3);
		AssertThat(MapGenerator.ReplacedByNests(Packs(5, 1, 3), 2)).ContainsExactly(1);
		AssertThat(MapGenerator.ReplacedByNests(Packs(5), 2)).IsEmpty();
	}

	private static bool IsBuried(SpawnPoint spawn) => spawn.Scenes[0].ResourcePath.EndsWith("_buried.tscn");

	/// <summary>
	/// Every pack the floor draws stands on it, except those its nests replace, and stands together: in one
	/// room, near its first member; buried members lie at the graves all over that room. A pack may lose members its room
	/// has no space for.
	/// </summary>
	private static IEnumerable<string> PackFailures(Level level)
	{
		var generator = level.MapGenerator;
		var floor = generator.Floor;
		using var rng = GenerationRandom.Create(generator.Seed, GenerationRandom.Monsters);
		var drawn = generator.MobFactory.CreatePacks(generator.CurrentPlace, level.ThreatProfile, rng, floor.Sites)
			.Select((pack, index) => (Pack: pack, Id: $"depth:{generator.DungeonDepth}:pack:{index}")).ToList();
		var roaming = drawn.Where(entry => !entry.Pack.InWater && entry.Pack.LairRoomId < 0).ToArray();
		var placed = generator.EnemySpawnPoints.Where(spawn => spawn.PersistentId.Contains(":pack:") && !floor.IsNest(spawn))
			.ToLookup(TestFactories.PackOf);
		// Only nests replace packs, at most half of the roaming ones, and none that costs more than one that stayed.
		var stayed = roaming.ToLookup(entry => placed.Contains(entry.Id));
		var dropped = stayed[false].ToHashSet();
		int replaced = Mathf.Min(generator.EnemySpawnPoints.Count(floor.IsNest), roaming.Length / 2);
		if (dropped.Count != replaced) yield return $"depth {generator.DungeonDepth}: {dropped.Count} roaming packs are missing, but its nests replace {replaced}";
		if (dropped.Count > 0 && stayed[true].Any() && dropped.Max(entry => entry.Pack.Cost) > stayed[true].Min(entry => entry.Pack.Cost))
			yield return $"depth {generator.DungeonDepth}: a nest replaced a pack that costs more than one that stayed";
		foreach (var entry in drawn.Where(entry => !dropped.Contains(entry)))
		{
			var members = placed[entry.Id].ToArray();
			if (members.Length == 0 || members.Length > entry.Pack.Members.Length)
			{
				yield return $"{entry.Id}: {members.Length} of {entry.Pack.Members.Length} members placed";
				continue;
			}
			Vector3 lead = members[0].GlobalPosition;
			foreach (var member in members)
			{
				if (floor.RoomIdAt(member.GlobalPosition) != floor.RoomIdAt(lead)) yield return $"{member.PersistentId}: outside its pack's room";
				if (!IsBuried(member) && member.GlobalPosition.HorizontalDistanceTo(lead) > MapGenerator.PackRadius + .01f)
					yield return $"{member.PersistentId}: too far from its pack";
			}
		}
	}

	/// <summary>
	/// Every monster is reachable, off props and decoration, and clear of the arrival and stairs. A nest is a prop itself, a
	/// buried monster shares its grave's tile, and the gatekeeper keeps its own site.
	/// </summary>
	private static IEnumerable<string> SpawnFailures(MapGenerator generator)
	{
		var floor = generator.Floor;
		foreach (var spawn in generator.EnemySpawnPoints)
		{
			if (!floor.IsReachable(spawn.GlobalPosition)) yield return $"{spawn.PersistentId}: unreachable";
			if (spawn == floor.GatekeeperSpawn || floor.IsNest(spawn)) continue;
			Vector2I tile = floor.Map.WorldToTile(spawn.GlobalPosition);
			if (!IsBuried(spawn) && floor.IsOccupied(tile.X, tile.Y)) yield return $"{spawn.PersistentId}: on a prop";
			// An escort may stand near the gatekeeper it guards.
			Vector3? gatekeeper = spawn.PersistentId.Contains(":escort:") ? floor.GatekeeperSpawn.GlobalPosition : null;
			if (floor.IsInSpawnClearance(spawn.GlobalPosition, gatekeeper)) yield return $"{spawn.PersistentId}: too close to the arrival or stairs";
		}
	}

	/// <summary>Pickups and traps lie on reachable floor; a chest blocks its own cells, so it needs reachable floor beside it.</summary>
	private static IEnumerable<string> LootFailures(MapGenerator generator)
	{
		foreach (var node in generator.FloorContent.FindChildren("*", "", true, false).OfType<Node3D>())
		{
			bool chest = node.HasMeta("persistent_id") && node.GetMeta("persistent_id").AsString().Contains(":chest:");
			if ((chest || node is LootableItem or PressurePlate) && !TestFactories.IsLootReachable(generator.Floor, node))
				yield return $"{node.Name} at {node.GlobalPosition}: unreachable";
		}
	}

	/// <summary>The floor's tiles, monsters and furnishing.</summary>
	private static string Fingerprint(MapGenerator generator) => string.Join("|", generator.Map.Tiles.Cast<MapTile>())
		+ string.Join("|", generator.EnemySpawnPoints.Select(spawn => $"{spawn.PersistentId}:{spawn.Scenes[0].ResourcePath}:{spawn.GlobalTransform}"))
		+ string.Join("|", generator.FloorContent.GetChildren().OfType<Room>()
			.SelectMany(room => room.GetNode("Props").GetChildren().OfType<Node3D>()).Select(prop => $"{prop.GetMeta("prop_id")}:{prop.GlobalTransform}"));
}