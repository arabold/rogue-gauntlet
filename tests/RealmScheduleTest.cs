namespace RogueGauntlet.Tests;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The rooms placed on the realms' floors (<see cref="RoomDefinition.Placements"/>): which rooms each floor offers, the
/// one headline room each open floor draws per run, and the chance a run includes a room at all.
/// </summary>
[TestSuite, RequireGodotRuntime]
public class RealmScheduleTest
{
	private const int Runs = 200;

	/// <summary>
	/// Every floor that neither a shop nor a gatekeeper headlines has at least two candidates and draws one whose window
	/// spans it, the same one for the same run seed; a candidate headlines once per run; and across runs every candidate
	/// takes its turn.
	/// </summary>
	[TestCase]
	public void OpenFloorsDrawOneHeadlineEachRunAndRotateTheirCandidates()
	{
		var mobs = TestFactories.Load<MobFactory>(TestFactories.EncounterCatalogPath);
		var atlas = Atlas();
		var catalog = Catalog();
		foreach (var realm in atlas.Realms)
		{
			var reserved = Enumerable.Range(0, realm.FloorCount + 1).Select(floor => floor > 0 && !atlas.IsOrdinaryFloor(atlas.DepthOf(realm, floor), mobs, 1)).ToArray();
			bool Reserved(int floor) => reserved[floor];
			var candidates = PlacedIn(realm, catalog).Where(entry => entry.Placement.Role == RoomRole.Headline).ToDictionary(entry => entry.Room, entry => entry.Placement);
			for (int floor = 1; floor <= realm.FloorCount; floor++)
				if (!Reserved(floor))
					AssertInt(candidates.Values.Count(placement => placement.Spans(floor, realm.FloorCount))).OverrideFailureMessage($"{realm.Id}: floor {floor} has too few headline candidates")
						.IsGreaterEqual(2);
			var seen = new HashSet<RoomDefinition>();
			for (ulong run = 1; run <= Runs; run++)
			{
				var headlines = new List<RoomDefinition>();
				for (int floor = 1; floor <= realm.FloorCount; floor++)
				{
					var view = RealmFloor.Create(atlas.Place(atlas.DepthOf(realm, floor), run), catalog, Reserved);
					// The same run draws the same headline; a few runs show it.
					if (run <= 3) AssertObject(RealmFloor.Create(atlas.Place(atlas.DepthOf(realm, floor), run), catalog, Reserved).Headline).IsSame(view.Headline);
					if (view.Headline == null)
					{
						AssertBool(Reserved(floor)).OverrideFailureMessage($"{realm.Id} run {run}: floor {floor} has no headline").IsTrue();
						continue;
					}
					AssertBool(Reserved(floor)).OverrideFailureMessage($"{realm.Id}: reserved floor {floor} drew {view.Headline.Id}").IsFalse();
					AssertBool(candidates[view.Headline].Spans(floor, realm.FloorCount)).OverrideFailureMessage($"{realm.Id}: {view.Headline.Id} outside its window on floor {floor}").IsTrue();
					headlines.Add(view.Headline);
				}
				AssertInt(headlines.Distinct().Count()).OverrideFailureMessage($"{realm.Id} run {run}: a headline repeats").IsEqual(headlines.Count);
				seen.UnionWith(headlines);
			}
			AssertArray(candidates.Keys.Where(room => !seen.Contains(room)).Select(room => room.Id).ToArray())
				.OverrideFailureMessage($"{realm.Id}: candidates that never headline").IsEmpty();
		}
	}

	/// <summary>
	/// Each floor offers the ordinary rooms placed on it, never a headline candidate as an ordinary room, and the
	/// graveyard belongs to the Garrison alone.
	/// </summary>
	[TestCase]
	public void FloorsOfferTheirPlacedRoomsOnly()
	{
		var atlas = Atlas();
		var catalog = Catalog();
		// The shipped world validates: every realm, the one-off floors and the gauntlets.
		AssertArray(atlas.Validate()).IsEmpty();
		foreach (var realm in atlas.Realms)
		{
			var placed = PlacedIn(realm, catalog).ToList();
			var candidates = placed.Where(entry => entry.Placement.Role == RoomRole.Headline).Select(entry => entry.Room).ToHashSet();
			for (int floor = 1; floor <= realm.FloorCount; floor++)
			{
				var view = RealmFloor.Create(atlas.Place(atlas.DepthOf(realm, floor), 1), catalog, _ => false);
				AssertBool(view.Rooms?.Count > 0).OverrideFailureMessage($"{realm.Id}: floor {floor} offers no rooms").IsTrue();
				foreach (var room in view.Rooms)
					AssertBool(placed.Any(entry => entry.Room == room && entry.Placement.Role == RoomRole.Ordinary && entry.Placement.Spans(floor, realm.FloorCount))).IsTrue();
				foreach (var candidate in candidates)
					AssertBool(view.Offers(candidate)).OverrideFailureMessage($"{realm.Id}: {candidate.Id} offered as ordinary").IsFalse();
			}
			bool graveyard = placed.Any(entry => entry.Room.Id == "graveyard");
			AssertBool(graveyard).OverrideFailureMessage($"{realm.Id} places the graveyard").IsEqual(realm.Id == "garrison");
		}
	}

	/// <summary>
	/// Motifs land on their windows in their counts, the same for the same run; rooms bound to a motif appear only on
	/// floors carrying it, so the graveyard headlines only on an undead floor; and the undead floors vary between runs.
	/// </summary>
	[TestCase]
	public void MotifsBringTheirRoomsAlong()
	{
		var atlas = Atlas();
		var catalog = Catalog();
		foreach (var realm in atlas.Realms)
		{
			var bound = PlacedIn(realm, catalog).Select(entry => (entry.Room, Motif: entry.Placement.Requires.FirstOrDefault(tag => tag.Kind == WorldTagKind.Motif)))
				.Where(entry => entry.Motif != null).ToList();
			var undeadFloors = new HashSet<string>();
			for (ulong run = 1; run <= Runs; run++)
			{
				var floors = Enumerable.Range(1, realm.FloorCount).Select(floor => RealmFloor.Create(atlas.Place(atlas.DepthOf(realm, floor), run), catalog, _ => false)).ToList();
				foreach (var motif in realm.Motifs.Select(motif => motif.Tag).Distinct())
				{
					var carrying = floors.Where(floor => floor.Place.Motifs.Contains(motif)).Select(floor => floor.Place.Floor).ToList();
					foreach (int floor in carrying)
						AssertBool(realm.Motifs.Any(entry => Equals(entry.Tag, motif) && entry.Spans(floor))).OverrideFailureMessage($"{realm.Id}: {motif} on floor {floor}").IsTrue();
					if (motif.Id == "undead") undeadFloors.Add(string.Join(",", carrying));
				}
				foreach (var floor in floors)
				foreach (var entry in bound)
				{
					bool offered = floor.Rooms?.Contains(entry.Room) == true || floor.Headline == entry.Room;
					if (offered) AssertBool(floor.Place.Motifs.Contains(entry.Motif)).OverrideFailureMessage($"{realm.Id}: {entry.Room.Id} on floor {floor.Place.Floor} without {entry.Motif}").IsTrue();
				}
				AssertBool(atlas.Place(atlas.LastDepthOf(realm), run).Motifs.SetEquals(floors[^1].Place.Motifs)).IsTrue();
			}
			if (realm.Id == "garrison")
			{
				// One or two of floors 3-4 are undead, and the Warden's floor always is.
				AssertArray(undeadFloors.ToArray()).ContainsExactlyInAnyOrder("3,5", "4,5", "3,4,5");
			}
		}
	}

	/// <summary>Generated floors hold the headline their run scheduled, in every realm and floor plan.</summary>
	[TestCase]
	public async Task GeneratedFloorsHoldTheirHeadline()
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var scope = runner;
		foreach (uint depth in new uint[] { 1, 2, 3, 4, 7, 9, 13, 14, 18, 19, 22 })
		{
			TestFactories.Regenerate(level, 7, depth);
			var headline = level.MapGenerator.CurrentRealmFloor.Headline;
			AssertObject(headline).OverrideFailureMessage($"depth {depth} has no headline").IsNotNull();
			var types = level.MapGenerator.FloorContent.GetChildren().OfType<Room>().Select(room => room.Type).ToList();
			AssertInt(types.Count(type => type == headline)).OverrideFailureMessage($"depth {depth}: {headline.Id} placements").IsEqual(1);
		}
	}

	/// <summary>
	/// A placement with a run chance is in some runs and out of others, the same on every floor of a run, and a placement
	/// needing a tag the floor lacks or a floor outside its window admits nothing.
	/// </summary>
	[TestCase]
	public void PlacementsAdmitByTagsWindowAndRunChance()
	{
		var realm = TestFactories.Realm("test");
		var atlas = new WorldAtlas { Realms = [realm] };
		var sometimes = new PlacementProfile { Requires = [realm.Tag], FirstFloor = 2, LastFloor = 4, RunChance = 0.5f };
		var undead = new PlacementProfile { Requires = [realm.Tag, TestFactories.Motif("undead")] };
		int runsWith = 0;
		for (ulong run = 1; run <= Runs; run++)
		{
			bool here = sometimes.Admits(atlas.Place(3, run), "test#0");
			AssertBool(sometimes.Admits(atlas.Place(2, run), "test#0")).OverrideFailureMessage($"run {run}: floors disagree").IsEqual(here);
			AssertBool(sometimes.Admits(atlas.Place(5, run), "test#0")).OverrideFailureMessage("outside the window").IsFalse();
			AssertBool(undead.Admits(atlas.Place(3, run), "test#1")).OverrideFailureMessage("no undead floor").IsFalse();
			if (here) runsWith++;
		}
		AssertInt(runsWith).OverrideFailureMessage($"{runsWith} of {Runs} runs").IsBetween(Runs / 4, Runs * 3 / 4);
	}

	/// <summary>
	/// A placement with an afterwards weight keeps its content at that share of its weight on every floor below its window,
	/// in later realms too; one without ends with its window; neither reaches the floors above it. A fade steps the weight
	/// down evenly over its floors, across the realm border, to the afterwards share, or retires it at 0. Fading and
	/// continuing need the one realm whose window they continue.
	/// </summary>
	[TestCase]
	public void PlacementsFadeBelowTheirWindowToTheirAfterwardsShare()
	{
		var first = TestFactories.Realm("first", floors: 3);
		var atlas = new WorldAtlas { Realms = [first, TestFactories.Realm("second", "sewer", 3)] };
		PlacementProfile Placement(float afterwards, int fade) =>
			new() { Requires = [first.Tag], FirstFloor = 2, LastFloor = 2, Weight = 3, AfterwardsWeight = afterwards, FadeFloors = fade };
		float[] Curve(PlacementProfile placement) => [.. Enumerable.Range(1, 7).Select(depth =>
		{
			var place = atlas.Place((uint)depth, 1);
			return MathF.Round(placement.Admits(place, "test") ? placement.Weight : placement.AfterwardsAt(place, "test"), 2);
		})];
		AssertArray(Curve(Placement(.5f, 0))).ContainsExactly(0f, 3f, 1.5f, 1.5f, 1.5f, 1.5f, 1.5f);
		AssertArray(Curve(Placement(0, 0))).ContainsExactly(0f, 3f, 0f, 0f, 0f, 0f, 0f);
		// Fade floor k keeps A + (1 − A)(F − k)/(F + 1): a brood's 3, 2.5, 2, 1.5, then a third.
		AssertArray(Curve(Placement(1 / 3f, 3))).ContainsExactly(0f, 3f, 2.5f, 2f, 1.5f, 1f, 1f);
		AssertArray(Curve(Placement(0, 2))).ContainsExactly(0f, 3f, 2f, 1f, 0f, 0f, 0f);
		AssertArray(new PlacementProfile { AfterwardsWeight = .5f }.Validate("test")).IsNotEmpty();
		AssertArray(new PlacementProfile { FadeFloors = 2 }.Validate("test")).IsNotEmpty();
		// Only the realm it requires is its own: there it fades at home, below it returns.
		AssertBool(Placement(0, 2).InOwnRealm(atlas.Place(3, 1))).IsTrue();
		AssertBool(Placement(0, 2).InOwnRealm(atlas.Place(4, 1))).IsFalse();
	}

	/// <summary>
	/// Every run draws its rare rooms and its dens for ordinary floors inside their windows, no two of a kind in a realm and
	/// the same for the same run; no floor offers one as an ordinary room; and every candidate turns up in some runs, not in all.
	/// </summary>
	[TestCase(RoomRole.Rare)]
	[TestCase(RoomRole.Den)]
	public void RunsDrawTheirOwnRoomsInDifferentRealms(RoomRole role)
	{
		var mobs = TestFactories.Load<MobFactory>(TestFactories.EncounterCatalogPath);
		var atlas = Atlas();
		var catalog = Catalog();
		var candidates = catalog.Where(room => HasRole(room, role)).ToList();
		var (fewest, most) = role == RoomRole.Den ? (atlas.MinimumDens, atlas.MaximumDens) : (atlas.RareRooms, atlas.RareRooms);
		var counts = new HashSet<int>();
		var drawn = candidates.ToDictionary(room => room, _ => 0);
		for (ulong run = 1; run <= Runs; run++)
		{
			var rooms = RunRooms(atlas, catalog, mobs, run);
			var own = rooms.Where(entry => HasRole(entry.Value, role)).ToDictionary();
			counts.Add(own.Count);
			AssertInt(own.Count).OverrideFailureMessage($"run {run}: {role} rooms").IsBetween(fewest, most);
			AssertInt(own.Keys.Select(depth => atlas.Place(depth, run).Realm).Distinct().Count()).OverrideFailureMessage($"run {run}: two {role} rooms in a realm").IsEqual(own.Count);
			if (run <= 3) AssertBool(RunRooms(atlas, catalog, mobs, run).OrderBy(entry => entry.Key).SequenceEqual(rooms.OrderBy(entry => entry.Key))).IsTrue();
			foreach (var (depth, room) in own)
			{
				drawn[room]++;
				var place = atlas.Place(depth, run);
				AssertBool(atlas.IsOrdinaryFloor(depth, mobs, run)).OverrideFailureMessage($"run {run}: {room.Id} on reserved depth {depth}").IsTrue();
				AssertBool(room.Placements.Any(placement => placement.Admits(place, room.Id))).OverrideFailureMessage($"run {run}: {room.Id} outside its window at depth {depth}").IsTrue();
				AssertBool(RealmFloor.Create(place, catalog, _ => false, room).Offers(room)).OverrideFailureMessage($"{room.Id} offered as ordinary").IsFalse();
			}
		}
		AssertThat(counts.Order()).ContainsExactly(Enumerable.Range(fewest, most - fewest + 1));
		foreach (var (room, count) in drawn)
			AssertInt(count).OverrideFailureMessage($"{room.Id} in {count} of {Runs} runs").IsBetween(Runs / 10, role == RoomRole.Den ? Runs * 9 / 10 : Runs * 2 / 5);
	}

	/// <summary>Every rare room and den stands once on the floor its run drew it for, beside that floor's headline.</summary>
	[TestCase]
	public async Task GeneratedFloorsHoldTheRoomTheirRunDrew()
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var scope = runner;
		var map = level.MapGenerator;
		var catalog = Catalog();
		var pending = catalog.Where(room => HasRole(room, RoomRole.Rare) || HasRole(room, RoomRole.Den)).ToHashSet();
		for (ulong run = 1; run <= Runs && pending.Count > 0; run++)
			foreach (var (depth, room) in RunRooms(map.Atlas, catalog, map.MobFactory, run))
			{
				if (!pending.Remove(room)) continue;
				TestFactories.Regenerate(level, run, depth);
				if (room.FloorMotif != null)
				{
					AssertBool(map.Atlas.Place(depth, run).Motifs.Contains(room.FloorMotif)).OverrideFailureMessage($"{room.FloorMotif} without {room.Id}").IsFalse();
					AssertBool(map.CurrentPlace.Motifs.Contains(room.FloorMotif)).OverrideFailureMessage($"run {run} depth {depth}: nothing warns of {room.Id}").IsTrue();
				}
				var types = map.FloorContent.GetChildren().OfType<Room>().Select(placed => placed.Type).ToList();
				AssertInt(types.Count(type => type == room)).OverrideFailureMessage($"run {run} depth {depth}: {room.Id} placements").IsEqual(1);
				AssertBool(types.Contains(map.CurrentRealmFloor.Headline)).OverrideFailureMessage($"run {run} depth {depth}: headline missing beside {room.Id}").IsTrue();
			}
		AssertArray(pending.Select(room => room.Id).ToArray()).IsEmpty();
	}

	private static bool HasRole(RoomDefinition room, RoomRole role) => room.Placements.Any(placement => placement?.Role == role);

	/// <summary>The rare rooms and dens a run draws, on the floors the generator leaves open to them.</summary>
	private static Dictionary<uint, RoomDefinition> RunRooms(WorldAtlas atlas, RoomDefinition[] catalog, MobFactory mobs, ulong run)
	{
		var oneOff = UniqueFloorPlan.Schedule(atlas.UniqueFloorPlans, run, depth => atlas.IsOrdinaryFloor(depth, mobs, run));
		return RunRoomSchedule.Draw(atlas, catalog, run, depth => !oneOff.ContainsKey(depth) && atlas.IsOrdinaryFloor(depth, mobs, run));
	}

	private static WorldAtlas Atlas() => TestFactories.Load<WorldAtlas>(TestFactories.AtlasPath);

	/// <summary>The room catalog of the realm's look, as the generator narrows it.</summary>
	private static RoomDefinition[] Catalog() => TestFactories.RoomPool().Rooms;

	/// <summary>Every placement of the catalog that puts its room in <paramref name="realm"/>.</summary>
	private static IEnumerable<(RoomDefinition Room, PlacementProfile Placement)> PlacedIn(Realm realm, RoomDefinition[] catalog) =>
		catalog.SelectMany(room => room.Placements.Where(placement => placement?.Requires.Contains(realm.Tag) == true).Select(placement => (room, placement)));
}