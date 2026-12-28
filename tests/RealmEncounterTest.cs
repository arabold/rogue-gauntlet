namespace RogueGauntlet.Tests;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>Real authored content, finite spawning, progression and regenerated cleared-state checks.</summary>
[TestSuite, RequireGodotRuntime]
public class RealmEncounterTest
{
	[TestCase]
	public void BudgetsAreDeterministicScopedAndKeepMonsterLimits()
	{
		var (catalog, atlas, threat) = World();
		// Every floor with a cast of its own spends its budget the same way, on its own packs and those returning to it.
		bool limitReached = false;
		var definitions = new Dictionary<string, EncounterCatalog.MonsterFacts>();
		for (uint depth = 1; depth <= atlas.LastDepthOf(atlas.Realms[^1]); depth++)
		{
			var place = atlas.Place(depth, 1);
			if (catalog.HasCastAt(place)) limitReached |= AssertBudgetSpent(catalog, place, threat, definitions);
		}
		// Some limited monster spawns on a floor, up to its limit: limits thin a monster out without removing it.
		AssertBool(limitReached).IsTrue();
	}

	/// <summary>The authored catalog, atlas and threat profile.</summary>
	private static (EncounterCatalog Catalog, WorldAtlas Atlas, ThreatProfile Threat) World() =>
		(TestFactories.Load<EncounterCatalog>(TestFactories.EncounterCatalogPath), TestFactories.Load<WorldAtlas>(TestFactories.AtlasPath),
			TestFactories.Load<ThreatProfile>(TestFactories.ThreatProfilePath));

	/// <summary>The packs a floor at <paramref name="place"/> may draw: those at home there and those returning to it.</summary>
	private static MonsterPack[] PoolAt(EncounterCatalog catalog, FloorPlace place) =>
		catalog.Packs.Where(pack => pack.Placements.Where((placement, index) =>
			placement.Admits(place, pack.PlacementKey(index)) || placement.AfterwardsAt(place, pack.PlacementKey(index)) > 0
				&& (placement.InOwnRealm(place) || catalog.MayReturn(pack, place.Depth))).Any()).ToArray();

	/// <summary>
	/// A copy of <paramref name="pack"/> whose placements end with their windows, without a fade that could reach the next
	/// realm, so no realm's monsters return.
	/// </summary>
	private static MonsterPack WithoutReturns(MonsterPack pack)
	{
		var copy = (MonsterPack)pack.Duplicate();
		copy.Placements = [.. pack.Placements.Select(placement =>
		{
			var ended = (PlacementProfile)placement.Duplicate();
			ended.AfterwardsWeight = 0;
			ended.FadeFloors = 0;
			return ended;
		})];
		return copy;
	}

	/// <summary>Whether <paramref name="pack"/> is placed in the realm <paramref name="realmId"/>.</summary>
	private static bool PlacedIn(MonsterPack pack, string realmId) =>
		pack.Placements.Any(placement => placement.Requires.Any(tag => tag.Kind == WorldTagKind.Realm && tag.Id == realmId));

	/// <summary>
	/// Checks eight seeded floors at <paramref name="place"/>: each spends its budget on whole packs, never fields more
	/// than the threat profile's <see cref="ThreatProfile.MaximumMonsters"/> nor more of a monster than its
	/// <see cref="MonsterDefinition.MaximumPerFloor"/>. Returns whether a limited monster spawned.
	/// <paramref name="definitions"/> caches each member scene's definition across depths, so each scene loads once.
	/// </summary>
	private static bool AssertBudgetSpent(EncounterCatalog catalog, FloorPlace place, ThreatProfile threat,
		Dictionary<string, EncounterCatalog.MonsterFacts> definitions)
	{
		uint depth = place.Depth;
		var pool = PoolAt(catalog, place);
		foreach (string path in pool.SelectMany(pack => pack.Members).Distinct().Where(path => !definitions.ContainsKey(path)))
			definitions[path] = EncounterCatalog.MonsterFacts.Of(EncounterCatalog.DefinitionOf(TestFactories.Load<PackedScene>(path)));
		foreach (string path in pool.SelectMany(pack => pack.Members).Distinct().SelectMany(path => definitions[path].Escort).Distinct().Where(path => !definitions.ContainsKey(path)).ToArray())
			definitions[path] = EncounterCatalog.MonsterFacts.Of(EncounterCatalog.DefinitionOf(TestFactories.Load<PackedScene>(path)));
		string[] Party(MonsterPack pack) => [.. pack.Members.SelectMany(path => definitions[path].Escort.Prepend(path))];
		// Without pools to lurk in or lairs to live in, the floor draws no water packs and no residents, nor a rare monster
		// this run deals to other floors.
		var costs = pool.Where(pack => pack.Members.All(path => catalog.MeetsThisRun(path, definitions[path], place)) && pack.Residence != PackResidence.Resides && !EncounterCatalog.LivesInWater(pack.Members.Select(path => definitions[path])))
			.ToDictionary(pack => pack, pack => EncounterCatalog.Cost(pack, depth, threat));
		float budget = EncounterCatalog.FloorBudget(place, threat);
		bool limited = false;
		for (ulong seed = 1; seed <= 8; seed++)
		{
			using var a = GenerationRandom.Create(seed, GenerationRandom.Monsters);
			using var b = GenerationRandom.Create(seed, GenerationRandom.Monsters);
			var first = Members(catalog.CreatePacks(place, threat, a));
			var second = Members(catalog.CreatePacks(place, threat, b));
			AssertString(Fingerprint(first)).IsEqual(Fingerprint(second));
			var spawned = first.SelectMany(pack => pack).GroupBy(path => definitions[path]).ToDictionary(kind => kind.Key, kind => kind.Count());
			foreach (var (definition, count) in spawned.Where(pair => pair.Key.MaximumPerFloor > 0))
			{
				AssertInt(count).OverrideFailureMessage($"{definition.Id} at depth {depth}, seed {seed}")
					.IsLessEqual(definition.MaximumPerFloor);
				limited = true;
			}
			// The floor spends its budget on whole packs until no eligible pack still fits within the monsters' limits and
			// the monster slots left.
			float spent = first.Sum(pack => costs.First(pair => Party(pair.Key).SequenceEqual(pack)).Value);
			int slots = threat.MaximumMonsters - first.Sum(pack => pack.Length);
			var byId = spawned.ToDictionary(pair => pair.Key.Id, pair => pair.Value);
			float cheapest = costs.Where(pair => Party(pair.Key).Length <= slots
					&& EncounterCatalog.WithinLimits(Party(pair.Key).Select(path => definitions[path]), byId))
				.Select(pair => pair.Value).DefaultIfEmpty(float.PositiveInfinity).Min();
			AssertBool(first.Length > 0 && spent <= budget + 1e-4f).IsTrue();
			AssertInt(slots).IsGreaterEqual(0);
			AssertBool(budget - spent < cheapest).IsTrue();
		}
		return limited;
	}

	/// <summary>
	/// A Skeleton Mage brings two Skeleton Minions into every pack it leads, right behind it.
	/// </summary>
	[TestCase]
	public void MagesBringTwoMinions()
	{
		const string Mage = "res://scenes/enemies/skeleton/skeleton_mage.tscn";
		var (catalog, atlas, threat) = World();
		var warband = catalog.Packs.Single(pack => pack.Members.Contains(Mage) && PlacedIn(pack, "garrison"));
		string[] party = [.. warband.Members.SelectMany(path => path == Mage ? [Mage, TestFactories.MinionScene, TestFactories.MinionScene] : new[] { path })];
		var place = atlas.Place(atlas.DepthOf(atlas.Realms[0], 4), 1);
		AssertArray(EncounterCatalog.EscortOf(TestFactories.Load<PackedScene>(Mage)).Select(scene => scene.ResourcePath).ToArray())
			.ContainsExactly(TestFactories.MinionScene, TestFactories.MinionScene);
		// Alone in the pool and cheap, the warband is every draw; its real price may exceed a Garrison floor.
		using var cheapWarband = (MonsterPack)warband.Duplicate();
		cheapWarband.ThreatLevel = 1;
		using var warbandOnly = new EncounterCatalog { Packs = [cheapWarband] };
		using var rng = GenerationRandom.Create(1, GenerationRandom.Monsters);
		var packs = Members(warbandOnly.CreatePacks(place, threat, rng));
		AssertInt(packs.Length).IsGreater(0);
		foreach (var pack in packs) AssertArray(pack).ContainsExactly(party);
	}

	/// <summary>
	/// A pack keeps returning below the realm that introduces it: later realms field earlier realms' monsters, less often
	/// than their own, while a catalog whose placements end with their windows fields only each realm's own.
	/// </summary>
	[TestCase]
	public void PacksReturnOnLaterRealmsLessOftenThanTheRealmsOwn()
	{
		var (catalog, atlas, threat) = World();
		var place = atlas.Place(atlas.DepthOf(atlas.Realms.Single(realm => realm.Id == "sewer"), 3), 1);
		var earlier = catalog.Packs.Where(pack => PlacedIn(pack, "garrison") || PlacedIn(pack, "prison")).SelectMany(pack => pack.Members).ToHashSet();
		var own = catalog.Packs.Where(pack => PlacedIn(pack, "sewer")).SelectMany(pack => pack.Members).ToHashSet();
		using var closed = new EncounterCatalog { Packs = [.. catalog.Packs.Select(WithoutReturns)] };
		int returning = 0, native = 0;
		for (ulong seed = 1; seed <= 6; seed++)
		{
			using var rng = GenerationRandom.Create(seed, GenerationRandom.Monsters);
			var packs = Members(catalog.CreatePacks(place, threat, rng));
			returning += packs.Count(pack => pack.All(earlier.Contains) && !pack.All(own.Contains));
			native += packs.Count(pack => pack.All(own.Contains));
			using var direct = GenerationRandom.Create(seed, GenerationRandom.Monsters);
			AssertBool(Members(closed.CreatePacks(place, threat, direct)).SelectMany(pack => pack).All(own.Contains)).IsTrue();
		}
		AssertInt(returning).IsGreater(0);
		AssertInt(native).IsGreater(returning);
	}

	/// <summary>
	/// Returning packs together hold at most the catalog's returning share of a floor's draw weight, however much the realms
	/// above bring, and keep their own weights below it.
	/// </summary>
	[TestCase]
	public void ReturningPacksHoldAtMostTheirShareOfAFloor()
	{
		const string Rat = "res://scenes/enemies/rat/rat.tscn", Skeleton = "res://scenes/enemies/skeleton/skeleton_minion.tscn";
		Realm above = TestFactories.Realm("above", floors: 1), here = TestFactories.Realm("here", floors: 1);
		var place = new WorldAtlas { Realms = [above, here] }.Place(2, 1);
		MonsterPack Pack(string id, string member, Realm realm, float weight) =>
			new() { Id = id, Members = [member], Placements = [new PlacementProfile { Requires = [realm.Tag], Weight = weight, AfterwardsWeight = 1 }] };
		float ReturningShareOfDraws(float returningWeight)
		{
			using var catalog = new EncounterCatalog { Packs = [Pack("old", Rat, above, returningWeight), Pack("own", Skeleton, here, 1)] };
			int returning = 0;
			for (ulong seed = 1; seed <= Draws; seed++)
			{
				using var rng = GenerationRandom.Create(seed, GenerationRandom.Monsters);
				if (catalog.CreateEnemy(place, rng).ResourcePath == Rat) returning++;
			}
			return returning / (float)Draws;
		}
		// A hundred times the floor's own weight still holds only a quarter; a tenth keeps its natural share of about 9%.
		AssertFloat(ReturningShareOfDraws(100)).IsBetween(.12f, .38f);
		AssertFloat(ReturningShareOfDraws(.1f)).IsLess(.2f);
	}

	private const int Draws = 120;

	/// <summary>
	/// A pack fading below its window is at home on the rest of its realm's floors, at its full faded weight, and returns
	/// under the returning share once the fade crosses into a later realm.
	/// </summary>
	[TestCase]
	public void PacksFadeAtHomeInTheirRealmAndReturnBelowIt()
	{
		const string Rat = "res://scenes/enemies/rat/rat.tscn", Skeleton = "res://scenes/enemies/skeleton/skeleton_minion.tscn";
		Realm above = TestFactories.Realm("above", floors: 2), here = TestFactories.Realm("here", floors: 1);
		var atlas = new WorldAtlas { Realms = [above, here] };
		// The rats' window is the realm's first floor; their fade keeps their whole weight for two floors after it.
		using var catalog = new EncounterCatalog
		{
			Packs =
			[
				new() { Id = "rats", Members = [Rat], Placements = [new PlacementProfile { Requires = [above.Tag], LastFloor = 1, Weight = 100, AfterwardsWeight = 1, FadeFloors = 2 }] },
				new() { Id = "late", Members = [Skeleton], Placements = [new PlacementProfile { Requires = [above.Tag], FirstFloor = 2 }] },
				new() { Id = "own", Members = [Skeleton], Placements = [new PlacementProfile { Requires = [here.Tag] }] },
			],
		};
		float RatShare(uint depth)
		{
			int rats = 0;
			for (ulong seed = 1; seed <= Draws; seed++)
			{
				using var rng = GenerationRandom.Create(seed, GenerationRandom.Monsters);
				if (catalog.CreateEnemy(atlas.Place(depth, 1), rng).ResourcePath == Rat) rats++;
			}
			return rats / (float)Draws;
		}
		AssertFloat(RatShare(2)).IsGreater(.9f);
		AssertFloat(RatShare(3)).IsBetween(.12f, .38f);
	}

	/// <summary>
	/// A returning pack the hero has outgrown stays behind, while a stronger one of the same monster still comes, and a weak
	/// pack at home is never cut.
	/// </summary>
	[TestCase]
	public void OutgrownPacksStopReturning()
	{
		const string Rat = "res://scenes/enemies/rat/rat.tscn", Skeleton = "res://scenes/enemies/skeleton/skeleton_minion.tscn";
		Realm above = TestFactories.Realm("above", floors: 10), here = TestFactories.Realm("here", floors: 1);
		var atlas = new WorldAtlas { Realms = [above, here] };
		int Rats(float threatLevel, uint depth)
		{
			using var catalog = new EncounterCatalog
			{
				Packs =
				[
					new() { Id = "rats", Members = [Rat], ThreatLevel = threatLevel, Placements = [new PlacementProfile { Requires = [above.Tag], Weight = 100, AfterwardsWeight = 1 }] },
					new() { Id = "own", Members = [Skeleton], Placements = [new PlacementProfile { Requires = [here.Tag] }] },
				],
			};
			return Enumerable.Range(1, 40).Count(seed =>
			{
				using var rng = GenerationRandom.Create((ulong)seed, GenerationRandom.Monsters);
				return catalog.CreateEnemy(atlas.Place(depth, 1), rng).ResourcePath == Rat;
			});
		}
		AssertInt(Rats(-10, 11)).IsEqual(0);
		AssertInt(Rats(10, 11)).IsGreater(0);
		AssertInt(Rats(-10, 10)).IsEqual(40);
	}

	/// <summary>
	/// A returning pack stays out of every realm below the one its band ends in, however strong it still is there.
	/// </summary>
	[TestCase]
	public void PacksReturnOnlyDownToTheirLastRealm()
	{
		Realm home = TestFactories.Realm("home", floors: 1), below = TestFactories.Realm("below", floors: 1), beyond = TestFactories.Realm("beyond", floors: 1);
		var atlas = new WorldAtlas { Realms = [home, below, beyond] };
		var placement = new PlacementProfile { Requires = [home.Tag], AfterwardsWeight = 1, UntilTier = 2 };
		AssertFloat(placement.AfterwardsAt(atlas.Place(2, 1), "test")).IsGreater(0);
		AssertFloat(placement.AfterwardsAt(atlas.Place(3, 1), "test")).IsEqual(0);
	}

	/// <summary>
	/// Over whole runs, a monster limited to some floors of a run and a number per floor never exceeds either across all
	/// its packs, and still shows up in most runs; the leprechaun turns up below its own realms too.
	/// </summary>
	[TestCase]
	public void RareMonstersStayRareAcrossARun()
	{
		var (catalog, atlas, threat) = World();
		var definitions = catalog.Packs.SelectMany(pack => pack.Members).Distinct()
			.ToDictionary(path => path, path => EncounterCatalog.DefinitionOf(TestFactories.Load<PackedScene>(path)));
		var rare = definitions.Where(pair => pair.Value.FloorsPerRun > 0).ToDictionary(pair => pair.Key, pair => pair.Value);
		AssertBool(rare.Count > 0).IsTrue();
		const int Runs = 12;
		var met = new HashSet<string>();
		var thiefDepths = new HashSet<uint>();
		for (ulong run = 1; run <= Runs; run++)
		{
			var floors = rare.Keys.ToDictionary(path => path, _ => 0);
			for (uint depth = 1; depth <= atlas.LastDepth; depth++)
			{
				using var rng = GenerationRandom.Create(GenerationRandom.DeriveSeed(run, "test", $"{depth}"), GenerationRandom.Monsters);
				foreach (var kind in Members(catalog.CreatePacks(atlas.Place(depth, run), threat, rng)).SelectMany(pack => pack).Where(rare.ContainsKey).GroupBy(path => path))
				{
					floors[kind.Key]++;
					met.Add(kind.Key);
					AssertInt(kind.Count()).OverrideFailureMessage($"{kind.Key} at depth {depth} of run {run}").IsLessEqual(rare[kind.Key].MaximumPerFloor);
					if (kind.Key == "res://scenes/enemies/kobold/leprechaun.tscn") thiefDepths.Add(depth);
				}
			}
			foreach (var (path, count) in floors)
				AssertInt(count).OverrideFailureMessage($"{path} in run {run}").IsLessEqual(rare[path].FloorsPerRun);
		}
		AssertArray(rare.Keys.Except(met).ToArray()).IsEmpty();
		AssertBool(thiefDepths.Any(depth => depth > atlas.LastDepthOf(atlas.Realms[3]))).IsTrue();
	}

	/// <summary>
	/// Cheap packs cannot take the slots the budget means for stronger ones: a floor opens with the stronger pack however
	/// heavily the cheap one is weighted.
	/// </summary>
	[TestCase]
	public void StrongerPacksTakeTheSlotsBeforeCheapOnes()
	{
		const string Rat = "res://scenes/enemies/rat/rat.tscn", Warrior = "res://scenes/enemies/skeleton/skeleton_warrior.tscn";
		var test = TestFactories.Realm("test");
		var place = new WorldAtlas { Realms = [test] }.Place(4, 1);
		MonsterPack Pack(string id, string member, float threatLevel, float weight) =>
			new() { Id = id, Members = [member], ThreatLevel = threatLevel, Placements = [new PlacementProfile { Requires = [test.Tag], Weight = weight }] };
		using var catalog = new EncounterCatalog { Packs = [Pack("rat", Rat, -6, 100), Pack("warrior", Warrior, 2, 1)] };
		var threat = TestFactories.Load<ThreatProfile>(TestFactories.ThreatProfilePath);
		for (ulong seed = 1; seed <= 8; seed++)
		{
			using var rng = GenerationRandom.Create(seed, GenerationRandom.Monsters);
			AssertString(catalog.CreatePacks(place, threat, rng)[0].Members[0].ResourcePath).IsEqual(Warrior);
		}
	}

	/// <summary>
	/// A pack too expensive to share the floor's budget with much else comes about as often as its weight says, and first:
	/// cheaper packs drawn before it never price it out.
	/// </summary>
	[TestCase]
	public void ExpensivePacksComeByTheirWeightNotTheirCost()
	{
		const string Warrior = "res://scenes/enemies/skeleton/skeleton_warrior.tscn", Mage = "res://scenes/enemies/skeleton/skeleton_mage.tscn";
		var test = TestFactories.Realm("test");
		var place = new WorldAtlas { Realms = [test] }.Place(4, 1);
		MonsterPack Pack(string id, string[] members, float threatLevel, float weight) =>
			new() { Id = id, Members = members, ThreatLevel = threatLevel, Placements = [new PlacementProfile { Requires = [test.Tag], Weight = weight }] };
		var warband = Pack("warband", [Warrior, Warrior, Mage], 13, 1);
		using var catalog = new EncounterCatalog { Packs = [warband, Pack("warrior", [Warrior], 2, 3)] };
		var threat = TestFactories.Load<ThreatProfile>(TestFactories.ThreatProfilePath);
		float budget = EncounterCatalog.FloorBudget(place, threat), cost = EncounterCatalog.Cost(warband, place.Depth, threat);
		// A few lone warriors before it leave too little for the warband.
		AssertFloat(cost).IsBetween(budget / 2, budget);
		int floors = 0;
		for (ulong seed = 1; seed <= 40; seed++)
		{
			using var rng = GenerationRandom.Create(seed, GenerationRandom.Monsters);
			var packs = catalog.CreatePacks(place, threat, rng);
			int index = packs.FindIndex(pack => pack.Members.Length == 5);
			AssertBool(index <= 0).OverrideFailureMessage($"The warband comes after a cheaper pack, seed {seed}").IsTrue();
			if (index == 0) floors++;
		}
		// A quarter of the draws are the warband's, and a floor draws about ten before its plan covers the budget; were
		// the cheap packs drawn first to price it out, it would come only among the first two, on under half the floors.
		AssertInt(floors).IsGreater(24);
	}

	private const string Gargoyle = "res://scenes/enemies/gargoyle/gargoyle.tscn";
	private const string Tentacle = "res://scenes/enemies/tentacle/sewer_tentacle.tscn";

	private static readonly string[] GarrisonCast =
	[
		"res://scenes/enemies/rat/rat.tscn", "res://scenes/enemies/skeleton/skeleton_minion.tscn", "res://scenes/enemies/skeleton/skeleton_warrior.tscn",
		"res://scenes/enemies/skeleton/skeleton_crossbow.tscn", "res://scenes/enemies/skeleton/skeleton_mage.tscn", "res://scenes/enemies/spider/giant_spider.tscn", "res://scenes/enemies/spider/spiderling.tscn",
	];

	/// <summary>
	/// The realms after the Garrison with the monsters each fields, its nest and its gatekeeper (null while the realm has
	/// none yet).
	/// </summary>
	private static readonly (string Id, string[] Cast, string Nest, string Gatekeeper)[] LaterRealms =
	[
		("prison", ["res://scenes/enemies/orc/orc_warrior.tscn", "res://scenes/enemies/orc/orc_spearman.tscn",
			"res://scenes/enemies/orc/orc_shaman.tscn", "res://scenes/enemies/orc/orc_captain.tscn", "res://scenes/enemies/bat/giant_bat.tscn",
			"res://scenes/enemies/undead/ghost.tscn", "res://scenes/enemies/kobold/leprechaun.tscn"],
			"res://scenes/levels/encounters/bat_roost.tscn", "res://scenes/enemies/minotaur/minotaur.tscn"),
		("sewer", ["res://scenes/enemies/rat/sewer_rat.tscn", "res://scenes/enemies/slime/acid_blob.tscn", "res://scenes/enemies/snake/snake.tscn",
			Tentacle, "res://scenes/enemies/nymph/nymph.tscn", "res://scenes/enemies/rat/giant_rat.tscn"],
			"res://scenes/levels/encounters/slime_vat.tscn", "res://scenes/enemies/gelatinous_cube/gelatinous_cube.tscn"),
		("mines", ["res://scenes/enemies/troll/troll.tscn", "res://scenes/enemies/bat/giant_bat.tscn", "res://scenes/enemies/snake/snake.tscn",
			"res://scenes/enemies/ant/soldier_ant.tscn",
			"res://scenes/enemies/kobold/kobold.tscn", "res://scenes/enemies/kobold/kobold_foreman.tscn", "res://scenes/enemies/kobold/kobold_shaman.tscn",
			"res://scenes/enemies/kobold/kobold_slinger.tscn", "res://scenes/enemies/kobold/leprechaun.tscn", "res://scenes/enemies/ant/black_ant.tscn",
			"res://scenes/enemies/snake/rattlesnake.tscn", "res://scenes/enemies/nymph/nymph.tscn"],
			"res://scenes/levels/encounters/bat_roost.tscn", "res://scenes/enemies/golem/stone_golem.tscn"),
		("cathedral", [Gargoyle, "res://scenes/enemies/medusa/medusa.tscn", "res://scenes/enemies/eye/vigil_eye.tscn", "res://scenes/enemies/undead/wraith.tscn",
			"res://scenes/enemies/sorceress/evil_sorceress.tscn", "res://scenes/enemies/werewolf/werewolf.tscn",
			"res://scenes/enemies/skeleton/crypt_warrior.tscn", "res://scenes/enemies/skeleton/crypt_crossbow.tscn", "res://scenes/enemies/skeleton/crypt_minion.tscn",
			"res://scenes/enemies/cultist/cultist_bulwark.tscn", "res://scenes/enemies/cultist/cultist_arcanist.tscn",
			"res://scenes/enemies/cultist/cultist_zealot.tscn"], null, "res://scenes/enemies/vampire_overlord/vampire_overlord.tscn"),
		("sanctum", [Gargoyle, "res://scenes/enemies/demon/imp.tscn", "res://scenes/enemies/succubus/succubus.tscn"], null, "res://scenes/enemies/demon/demon.tscn"),
	];

	[TestCase]
	public void LaterRealmsFieldTheirOwnCastsAndEndOnTheirGatekeeper()
	{
		var (catalog, atlas, threat) = World();
		using var closed = new EncounterCatalog { Packs = [.. catalog.Packs.Select(WithoutReturns)] };
		foreach (var (id, cast, _, gatekeeper) in LaterRealms)
		{
			var realm = atlas.Realms.Single(realm => realm.Id == id);
			for (int floor = 1; floor <= realm.FloorCount; floor++)
			{
				var place = atlas.Place(atlas.DepthOf(realm, floor), 1);
				using var rng = GenerationRandom.Create(place.Depth, GenerationRandom.Monsters);
				AssertBool(Members(closed.CreatePacks(place, threat, rng)).SelectMany(pack => pack).All(cast.Contains))
					.OverrideFailureMessage($"{id} depth {place.Depth}").IsTrue();
			}
			// Its last floor holds its gatekeeper and keeps the gatekeeper's share of the budget; a realm without one yet
			// ends on an ordinary floor that spends a full floor's budget.
			var last = atlas.Place(atlas.LastDepthOf(realm), 1);
			var plan = catalog.PlanEncounters(last);
			AssertString(plan.Gatekeeper?.ResourcePath).OverrideFailureMessage(id).IsEqual(gatekeeper);
			AssertBool(plan.GatekeeperId != null).OverrideFailureMessage(id).IsEqual(gatekeeper != null);
			AssertFloat(EncounterCatalog.FloorBudget(last, threat)).IsEqual(threat.FloorBudget(last.Depth, gatekeeper != null));
		}
	}

	[TestCase]
	public async Task GeneratedLaterRealmFloorsSpawnTheirCastNestsAndGatekeeper()
	{
		// Each realm's nest floor and last floor: their monsters are the realm's own or earlier realms' returning ones, their
		// nests release the realm's own monsters, and the last floor seals its descent behind the realm's gatekeeper, or
		// stays open while the realm has none yet.
		(uint Depth, int Realm, int Nests)[] floors = [(7, 0, 2), (10, 0, 0), (12, 1, 2), (15, 1, 0), (17, 2, 2)];
		var (runner, level) = await TestFactories.GenerateLevel(23, floors[0].Depth);
		using var cleanup = runner;
		foreach (var (depth, realm, nests) in floors)
		{
			var (_, cast, nest, gatekeeper) = LaterRealms[realm];
			// Monsters introduced by earlier realms return.
			var visitors = GarrisonCast.Concat(LaterRealms.Take(realm).SelectMany(earlier => earlier.Cast)).ToHashSet();
			if (depth != floors[0].Depth)
			{
				level.ConfigureGeneration(new RunState(23), depth, null, null);
				level.Generate();
			}
			// The Mines' gatekeeper floor is generated by GeneratedFloorSweepTest's last-floor sweep instead.
			var place = level.MapGenerator.CurrentPlace;
			bool sealedByGatekeeper = gatekeeper != null && place.Depth == place.Atlas.LastDepthOf(place.Realm);
			// From the Prison on, a placed chest may also be a mimic.
			var spawns = level.MapGenerator.EnemySpawnPoints;
			AssertBool(spawns.Count > 0 && spawns.Where(spawn => !level.Floor.IsNest(spawn)).All(spawn => spawn.Scenes.All(scene => cast.Contains(scene.ResourcePath)
				|| visitors.Contains(scene.ResourcePath)
				|| scene.ResourcePath == "res://scenes/enemies/mimic/chest_mimic.tscn" && spawn.PersistentId.Contains(":chest:")
				|| sealedByGatekeeper && scene.ResourcePath == gatekeeper && spawn.PersistentId == level.Encounters.GatekeeperId)))
				.OverrideFailureMessage($"depth={depth}").IsTrue();
			AssertInt(spawns.Count(spawn => level.Floor.IsNest(spawn) && spawn.Scenes[0].ResourcePath == nest)).OverrideFailureMessage($"depth={depth}").IsEqual(nests);
			// Water monsters lurk inside a pool, facing a bank the hero reaches.
			foreach (var lurker in spawns.Where(spawn => spawn.Scenes[0].ResourcePath == Tentacle))
			{
				var tile = level.Floor.Map.WorldToTile(lurker.GlobalPosition);
				AssertBool(level.Floor.Rooms.Any(room => room.WaterTiles.Contains(tile))).OverrideFailureMessage($"depth={depth}: tentacle off the water").IsTrue();
				AssertBool(level.Floor.IsReachable(lurker.GlobalPosition - lurker.GlobalBasis.Z * 2)).OverrideFailureMessage($"depth={depth}: tentacle faces no bank").IsTrue();
			}
			await TestFactories.AwaitPhysicsFrames(runner, 1);
			// Each may dive and come up elsewhere, always along its own water.
			var nodes = level.FindChildren("*", "", true, false);
			foreach (var lurker in nodes.OfType<EnemyBase>().Where(enemy => enemy.SceneFilePath == Tentacle))
				AssertBool(lurker.AmbushComponent.LurkSites.Any(site => site.Origin.HorizontalDistanceTo(lurker.GlobalPosition) < .1f))
					.OverrideFailureMessage($"depth={depth}: tentacle has no water to dive in").IsTrue();
			var placed = nodes.OfType<DestructibleNest>().ToList();
			AssertBool(placed.Count == nests && placed.All(n => cast.Contains(n.MinionScene.ResourcePath))).OverrideFailureMessage($"depth={depth}").IsTrue();
			AssertBool(level.Floor.Rooms.Any(room => room.WayOut?.IsSealed == true)).OverrideFailureMessage($"depth={depth}").IsEqual(sealedByGatekeeper);
			if (sealedByGatekeeper)
				AssertInt(spawns.Count(spawn => spawn.PersistentId == level.Encounters.GatekeeperId && spawn.Scenes[0].ResourcePath == gatekeeper))
					.OverrideFailureMessage($"depth={depth}").IsEqual(1);
		}
	}

	private static string[][] Members(System.Collections.Generic.List<EncounterPack> packs) =>
		packs.Select(pack => pack.Members.Select(scene => scene.ResourcePath).ToArray()).ToArray();

	private static string Fingerprint(string[][] packs) => string.Join("|", packs.Select(pack => string.Join(",", pack)));

	[TestCase]
	public async Task RealmFloorsHaveFiniteNestsAndGatekeepersWhoStayDead()
	{
		using var runner = TestFactories.LoadScene("res://scenes/main/main.tscn");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		var level = runner.Scene().GetNode<Level>("Level");
		// Depth 1 draws from the realm's own packs, not the fallback.
		var catalog = (EncounterCatalog)level.MapGenerator.MobFactory;
		var realmMembers = catalog.PacksAtHome(level.MapGenerator.CurrentPlace).SelectMany(pack => pack.Members).ToHashSet();
		AssertBool(level.MapGenerator.EnemySpawnPoints.All(p => realmMembers.Contains(p.Scenes[0].ResourcePath))).IsTrue();

		level.ConfigureGeneration(new RunState(12345), 2, null, null);
		level.Generate();
		await TestFactories.AwaitPhysicsFrames(runner, 1);
		var nest = level.FindChildren("*", "", true, false).OfType<DestructibleNest>().First();
		nest.SetProcess(false);
		string nestId = nest.GetMeta("persistent_id").AsString();
		AssertInt(nest.TotalSummons).IsGreater(nest.MaximumAlive);
		// The nest keeps at most its horde alive at once, and a killed minion frees its place.
		var first = nest.ReleaseMinion();
		AssertObject(first).IsNotNull();
		for (int i = 1; i < nest.MaximumAlive; i++) AssertObject(nest.ReleaseMinion()).IsNotNull();
		AssertObject(nest.ReleaseMinion()).IsNull();
		AssertInt(nest.LivingMinions).IsEqual(nest.MaximumAlive);
		first.HealthComponent.TakeDamage(1000);
		// A floor that already holds its threat profile's most living monsters gets nothing more from the nest.
		var shared = level.ThreatProfile;
		using (var full = (ThreatProfile)shared.Duplicate())
		{
			full.MaximumAliveMonsters = level.FindChildren("*", "", true, false).OfType<EnemyBase>().Count(enemy => !enemy.IsDead);
			level.ThreatProfile = full;
			AssertObject(nest.ReleaseMinion()).IsNull();
			level.ThreatProfile = shared;
		}
		var survivor = nest.ReleaseMinion();
		AssertObject(survivor).IsNotNull();
		// It runs dry after its total, however many of them died.
		while (nest.SummonsReleased < nest.TotalSummons)
		{
			foreach (var enemy in level.FindChildren("*", "", true, false).OfType<EnemyBase>()
				.Where(e => e.GetMeta("persistent_id", "").AsString().StartsWith(nestId + ":summon:") && !e.IsDead))
				enemy.HealthComponent.TakeDamage(1000);
			survivor = nest.ReleaseMinion();
			AssertObject(survivor).IsNotNull();
		}
		AssertObject(nest.ReleaseMinion()).IsNull();
		nest.TakeDamage(1000, Vector3.Forward, faction: DamageSourceFlags.Player);
		AssertBool(level.Run.IsCleared(nestId)).IsTrue();
		await TestFactories.AwaitPhysicsFrames(runner, 1);
		AssertBool(GodotObject.IsInstanceValid(survivor) && !survivor.IsQueuedForDeletion() && !survivor.IsDead).IsTrue();
		level.Generate();
		AssertBool(level.FindChildren("*", "", true, false).OfType<DestructibleNest>()
			.Any(n => n.GetMeta("persistent_id").AsString() == nestId)).IsFalse();

		level.ConfigureGeneration(new RunState(12345), TestFactories.GarrisonGatekeeperDepth, null, null);
		level.Generate();
		AssertBool(level.Floor.Rooms.Any(room => room.WayOut?.IsSealed == true)).IsTrue();
		var boss = TestFactories.Gatekeeper(level);
		AssertFloat(boss.HealthComponent.CurrentHealth).IsEqual(boss.Definition.MaxHealth);
		AssertString(boss.SceneFilePath).IsEqual("res://scenes/enemies/forsaken_warden/forsaken_warden.tscn");
		var player = level.GetTree().GetNodesInGroup("player").OfType<Player>().Single();
		int xp = player.Stats.Xp;
		boss.HealthComponent.TakeDamage(1000);
		// Its threat level and the gatekeeper bonus pay more than any ordinary monster of the realm.
		string realm = level.MapGenerator.CurrentRealm.Id;
		int OrdinaryXp(string path) => level.ThreatProfile.Xp(EncounterCatalog.DefinitionOf(TestFactories.Load<PackedScene>(path)));
		int ordinaryBest = catalog.Packs.Where(pack => PlacedIn(pack, realm)).SelectMany(pack => pack.Members).Distinct().Max(OrdinaryXp);
		AssertInt(player.Stats.Xp - xp).IsGreater(ordinaryBest);
		AssertBool(level.Run.IsCleared(level.Encounters.GatekeeperId)).IsTrue();
		level.Generate();
		AssertBool(level.Floor.Rooms.SelectMany(room => room.Doors).Any(door => door.IsSealed)).OverrideFailureMessage("a door is sealed for a dead gatekeeper").IsFalse();
		AssertBool(level.FindChildren("*", "", true, false).OfType<EnemyBase>()
			.Any(e => e.GetMeta("persistent_id", "").AsString() == level.Encounters.GatekeeperId)).IsFalse();
		AssertInt(level.MapGenerator.EnemySpawnPoints.Count(p => p.PersistentId == level.Encounters.GatekeeperId)).IsEqual(1);
	}

	[TestCase]
	public async Task GatekeeperFloorWithoutAGatekeeperSceneTrapsNobody()
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var scope = runner;
		TestFactories.ChangeRealmEncounters(level.MapGenerator, "garrison", encounters => encounters.GatekeeperScene = null);
		level.ConfigureGeneration(new RunState(12345), TestFactories.GarrisonGatekeeperDepth, null, null);
		level.Generate();
		AssertObject(level.Floor).IsNotNull();
		AssertObject(level.Floor.GatekeeperSpawn).IsNull();
		AssertBool(level.Floor.Rooms.Any(room => room.WayOut?.IsSealed == true)).IsFalse();
		await TestFactories.AwaitPhysicsFrames(runner, 1);
	}

	[TestCase]
	public async Task CrossbowSkeletonShootsABoltAtItsTarget()
	{
		using var runner = TestFactories.LoadScene("res://scenes/enemies/skeleton/skeleton_crossbow.tscn");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		var actor = runner.Scene();
		var animation = actor.GetNode<CombatAnimationComponent>("CombatAnimationComponent");
		AssertBool(animation.TryResolve("ranged", out _)).IsTrue();
		var behavior = actor.GetNode<EnemyBehaviorComponent>("EnemyBehaviorComponent").Profile;
		var action = (MonsterAttackAction)behavior.Combat.PrimaryOffense;
		var controller = actor.GetNode<AttackController>("AttackController");
		// The shot locks onto a target before release, so place a player-group target straight ahead within range.
		var shooter = (Node3D)actor;
		Vector3 forward = (-shooter.GlobalTransform.Basis.Z with { Y = 0 }).Normalized();
		var target = new Node3D { Name = "AimTarget" };
		target.AddToGroup("player");
		shooter.GetParent().AddChild(target);
		target.GlobalPosition = shooter.GlobalPosition + forward * 6;
		AssertBool(controller.TryPrepareAttack(action.Attack, action.Style, action.Duration, out var attack)).IsTrue();
		AssertBool(controller.StartAttack(attack, new AttackStats(3, 6, 0), 4)).IsTrue();
		Node projectileParent = actor.GetTree().CurrentScene ?? actor.GetParent();
		var before = projectileParent.GetChildren().OfType<Projectile>().ToHashSet();
		// Cross the aim lock and the prepared release time in one step, without relying on frame timing.
		controller._PhysicsProcess(attack.Definition.HitWindowStart + .05);
		AssertBool(controller.HasCommittedFacing).IsTrue();
		var arrow = projectileParent.GetChildren().OfType<Projectile>().Single(p => !before.Contains(p));
		AssertFloat(arrow.Hit.MinDamage).IsEqual(3);
		AssertFloat((arrow.Direction with { Y = 0 }).Normalized().Dot(forward)).IsGreater(0.95f);
		ScenePool.Despawn(arrow);
		controller.CancelAttack();
		target.QueueFree();
	}
}