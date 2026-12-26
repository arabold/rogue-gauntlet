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
	private const string BuriedZombie = "res://scenes/enemies/undead/zombie_walker_buried.tscn";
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
		// Weights alone decide the draw here: the slot rule would always take the stronger pair first. Two monster slots
		// hold one pair or skeletons only, so a floor fields the pair exactly when its first draw is the pair.
		using var threat = (ThreatProfile)TestFactories.Load<ThreatProfile>(TestFactories.ThreatProfilePath).Duplicate();
		threat.SlotShare = 0;
		threat.MaximumMonsters = 2;
		var graveyard = new HashSet<WorldTag> { TestFactories.RoomTag("graves") };
		var noRoom = new HashSet<WorldTag> { TestFactories.RoomTag("barracks") };
		int pairsWithRoom = 0, pairsWithoutRoom = 0;
		int Pairs(List<EncounterPack> packs) => packs.Count(pack => pack.Members[0].ResourcePath == Ghoul);
		for (ulong seed = 1; seed <= 24; seed++)
		{
			using var rng = GenerationRandom.Create(seed, GenerationRandom.Monsters);
			ulong start = rng.State;
			var without = realm.CreatePacks(place, threat, rng, new FloorSites(0, noRoom, []));
			rng.State = start;
			var expected = equalOdds.CreatePacks(place, threat, rng, new FloorSites(0, graveyard, []));
			AssertString(Fingerprint(without)).OverrideFailureMessage($"Floor for seed {seed}").IsEqual(Fingerprint(expected));
			rng.State = start;
			var with = realm.CreatePacks(place, threat, rng, new FloorSites(0, graveyard, []));
			rng.State = start;
			AssertString(Fingerprint(realm.CreatePacks(place, threat, rng))).IsEqual(Fingerprint(with));
			pairsWithRoom += Pairs(with);
			pairsWithoutRoom += Pairs(without);
		}
		AssertInt(pairsWithoutRoom).IsGreater(0);
		AssertInt(pairsWithRoom).IsGreater(pairsWithoutRoom);
	}

	private static string Fingerprint(IEnumerable<EncounterPack> packs) =>
		string.Join("|", packs.Select(pack => string.Join(",", pack.Members.Select(member => member.ResourcePath))));

	/// <summary>
	/// Residents take only lairs they suit, one pack per lair; a floor without such a lair never draws them, and a pack
	/// that roams carries no room preference.
	/// </summary>
	[TestCase]
	public void ResidentsTakeOnlyLairsTheySuitOneEach()
	{
		var test = TestFactories.Realm("test");
		var place = new WorldAtlas { Realms = [test] }.Place(4, 1);
		MonsterPack Pack(string id, string[] members, PackResidence residence) =>
			new() { Id = id, Members = members, Residence = residence, Placements = [new PlacementProfile { Requires = [test.Tag], Weight = 1 }] };
		var pair = Pack("pair", [Ghoul, Zombie], PackResidence.Resides);
		var roaming = Pack("roaming", [Ghoul], PackResidence.Roams);
		using var catalog = new EncounterCatalog { Packs = [pair, roaming, Pack("skeleton", [Skeleton], PackResidence.Prefers)] };
		var threat = TestFactories.Load<ThreatProfile>(TestFactories.ThreatProfilePath);
		AssertArray(EncounterCatalog.ResidenceTags(pair)).ContainsExactly(TestFactories.RoomTag("graves"), TestFactories.RoomTag("crypt"));
		var graves = new WorldTag[] { TestFactories.RoomTag("graves") };
		Lair[] lairs = [.. Enumerable.Range(0, 12).Select(room => new Lair(room, room % 3 == 1 ? [TestFactories.RoomTag("barracks")] : graves))];
		var noLairs = new FloorSites(0, new HashSet<WorldTag>(graves), [new Lair(0, [TestFactories.RoomTag("barracks")])]);
		int housed = 0;
		for (ulong seed = 1; seed <= 6; seed++)
		{
			using var rng = GenerationRandom.Create(seed, GenerationRandom.Monsters);
			var packs = catalog.CreatePacks(place, threat, rng, new FloorSites(0, new HashSet<WorldTag>(graves), lairs));
			var residents = packs.Where(pack => pack.LairRoomId >= 0).ToArray();
			AssertBool(residents.All(pack => pack.Members[0].ResourcePath == Ghoul && pack.Members.Length == 2)).IsTrue();
			AssertBool(residents.All(pack => lairs[pack.LairRoomId].Tags.SequenceEqual(graves))).IsTrue();
			AssertInt(residents.Select(pack => pack.LairRoomId).Distinct().Count()).IsEqual(residents.Length);
			housed += residents.Length;
			AssertBool(packs.Where(pack => pack.LairRoomId < 0).All(pack => pack.Members.Length == 1)).IsTrue();
			AssertBool(packs.Where(pack => pack.Members[0].ResourcePath == Ghoul && pack.LairRoomId < 0).All(pack => pack.SpawnProfiles.Length == 0)).IsTrue();
			AssertBool(catalog.CreatePacks(place, threat, rng, noLairs).Concat(catalog.CreatePacks(place, threat, rng))
				.All(pack => pack.LairRoomId < 0 && pack.Members.Length == 1)).IsTrue();
		}
		AssertInt(housed).IsGreater(0);
	}

	/// <summary>
	/// The undead reside: on the first Garrison floor that draws them, every ghoul and zombie walker stands in the
	/// graveyard or crypt it lives in, and replaying the floor without a cleared one keeps every other spawn where it was.
	/// </summary>
	[TestCase]
	public async Task UndeadResideInGraveyardsAndCryptsAndReplayClearedSpawns()
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var cleanup = runner;
		bool replayed = false;
		for (ulong seed = 20; seed <= 60 && !replayed; seed++)
		{
			uint depth = seed % 2 == 0 ? 3u : 4u;
			TestFactories.Regenerate(level, seed, depth);
			await TestFactories.AwaitPhysicsFrames(runner, 1);
			var spawns = level.MapGenerator.EnemySpawnPoints;
			var undead = spawns.Where(spawn => spawn.Scenes[0].ResourcePath is Ghoul or Zombie or BuriedZombie).ToArray();
			if (undead.Length == 0) continue;
			foreach (var spawn in undead)
			{
				int room = level.Floor.RoomIdAt(spawn.GlobalPosition);
				AssertBool(room >= 0 && level.Floor.Rooms[room].TypeId is "graveyard" or "crypt" or "ossuary")
					.OverrideFailureMessage($"{spawn.PersistentId} stands outside a graveyard, crypt or ossuary").IsTrue();
				AssertBool(level.Floor.Lairs.TryGetValue(room, out string pack) && spawn.PersistentId.StartsWith(pack + ":")).IsTrue();
			}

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
		AssertBool(replayed).IsTrue();
	}
}