namespace RogueGauntlet.Tests;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite, RequireGodotRuntime]
public class MonsterSpawnProfileTest
{
	private const string Ghoul = "res://scenes/enemies/undead/ghoul.tscn";
	private const string Zombie = "res://scenes/enemies/undead/zombie_walker.tscn";
	private const string Skeleton = "res://scenes/enemies/skeleton/skeleton_minion.tscn";

	[TestCase]
	public void ASharedMissingHabitatScalesThePackOnce()
	{
		var test = TestFactories.Realm("test");
		var place = new WorldAtlas { Realms = [test] }.Place(4, 1);
		MonsterPack Pack(string id, string[] members, float weight) =>
			new() { Id = id, Members = members, Placements = [new PlacementProfile { Requires = [test.Tag], Weight = weight }] };
		using var realm = new EncounterCatalog { Packs = [Pack("pair", [Ghoul, Zombie], 4), Pack("skeleton", [Skeleton], 1)] };
		using var equalOdds = new EncounterCatalog { Packs = [Pack("pair", [Ghoul, Zombie], 1), Pack("skeleton", [Skeleton], 1)] };
		// Weights alone decide the draw here: the slot rule would always take the stronger pair first.
		using var threat = (ThreatProfile)TestFactories.Load<ThreatProfile>(TestFactories.ThreatProfilePath).Duplicate();
		threat.SlotShare = 0;
		var graveyard = new HashSet<WorldTag> { TestFactories.RoomTag("graves") };
		var noRoom = new HashSet<WorldTag> { TestFactories.RoomTag("barracks") };
		int pairsWithRoom = 0, pairsWithoutRoom = 0;
		for (ulong seed = 1; seed <= 24; seed++)
		{
			using var rng = GenerationRandom.Create(seed, GenerationRandom.Monsters);
			ulong start = rng.State;
			string without = realm.CreatePacks(place, threat, rng, landRoomTags: noRoom)[0].Members[0].ResourcePath;
			rng.State = start;
			string expected = equalOdds.CreatePacks(place, threat, rng, landRoomTags: graveyard)[0].Members[0].ResourcePath;
			AssertString(without).OverrideFailureMessage($"First draw for seed {seed}").IsEqual(expected);
			rng.State = start;
			string with = realm.CreatePacks(place, threat, rng, landRoomTags: graveyard)[0].Members[0].ResourcePath;
			rng.State = start;
			AssertString(realm.CreatePacks(place, threat, rng)[0].Members[0].ResourcePath).IsEqual(with);
			if (with == Ghoul) pairsWithRoom++;
			if (without == Ghoul) pairsWithoutRoom++;
		}
		AssertInt(pairsWithoutRoom).IsGreater(0);
		AssertInt(pairsWithRoom).IsGreater(pairsWithoutRoom);
	}

	[TestCase]
	public async Task UndeadPacksPreferTheirRoomsAndReplayClearedSpawns()
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var cleanup = runner;
		int preferred = 0, total = 0;
		bool replayed = false;
		for (ulong seed = 20; seed <= 27; seed++)
		{
			uint depth = seed % 2 == 0 ? 3u : 4u;
			TestFactories.Regenerate(level, seed, depth);
			await TestFactories.AwaitPhysicsFrames(runner, 1);
			var spawns = level.MapGenerator.EnemySpawnPoints;
			var undead = spawns.Where(spawn => spawn.Scenes[0].ResourcePath is Ghoul or Zombie).ToArray();
			total += undead.Length;
			foreach (var spawn in undead)
				if (IsUndeadHabitat(level.Floor, spawn.GlobalPosition)) preferred++;

			if (replayed || undead.Length == 0) continue;
			var original = spawns.Select(spawn => (spawn.PersistentId, spawn.GlobalPosition, spawn.Scenes[0].ResourcePath)).ToArray();
			string cleared = undead[0].PersistentId;
			var run = level.Run;
			run.MarkCleared(cleared);
			level.ConfigureGeneration(run, depth, null, null);
			level.Generate();
			AssertBool(original.SequenceEqual(level.MapGenerator.EnemySpawnPoints
				.Select(spawn => (spawn.PersistentId, spawn.GlobalPosition, spawn.Scenes[0].ResourcePath)))).IsTrue();
			await TestFactories.AwaitPhysicsFrames(runner, 1);
			AssertBool(level.FindChildren("*", "", true, false).OfType<EnemyBase>()
				.Any(enemy => enemy.GetMeta("persistent_id", "").AsString() == cleared)).IsFalse();
			replayed = true;
		}
		AssertInt(preferred * 2).OverrideFailureMessage($"Only {preferred} of {total} undead in a graveyard or crypt").IsGreater(total);
		AssertBool(replayed).IsTrue();

		// Isolate the authored pair on a floor with suitable rooms, independent of which other packs draw first.
		using var pairOnly = new EncounterCatalog { Packs = [.. ((EncounterCatalog)level.MapGenerator.MobFactory).Packs.Where(pack => pack.Members.Contains(Ghoul))] };
		level.MapGenerator.MobFactory = pairOnly;
		TestFactories.Regenerate(level, 23, 4);
		await TestFactories.AwaitPhysicsFrames(runner, 1);
		var spawnsWithPair = level.MapGenerator.EnemySpawnPoints;
		var ghoul = spawnsWithPair.First(spawn => spawn.Scenes[0].ResourcePath == Ghoul);
		var walker = spawnsWithPair.Single(spawn => spawn.PersistentId == ghoul.PersistentId[..^1] + "1" && spawn.Scenes[0].ResourcePath == Zombie);
		AssertBool(IsUndeadHabitat(level.Floor, ghoul.GlobalPosition)).IsTrue();
		AssertInt(level.Floor.RoomIdAt(walker.GlobalPosition)).IsEqual(level.Floor.RoomIdAt(ghoul.GlobalPosition));
	}

	private static bool IsUndeadHabitat(GeneratedFloor floor, Vector3 point)
	{
		int room = floor.RoomIdAt(point);
		return room >= 0 && floor.Rooms[room].TypeId is "graveyard" or "crypt";
	}
}