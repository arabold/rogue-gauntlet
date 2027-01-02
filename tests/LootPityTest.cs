namespace RogueGauntlet.Tests;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The finds a run is owed (<see cref="LootPityProfile"/>): the shipped schedule leaves no run dry, differs between runs,
/// repeats for the same seed, and reaches the floor as loose items.
/// </summary>
[TestSuite, RequireGodotRuntime]
public class LootPityTest
{
	private static bool IsHealing(LootPityPick pick) => pick.TypeId == "potion.healing";
	private static bool IsAttribute(LootPityPick pick) => pick.TypeId.StartsWith("potion.") && !IsHealing(pick);
	private static bool IsScroll(LootPityPick pick) => pick.TypeId.StartsWith("scroll.");
	private static bool IsGear(LootPityPick pick) => pick.Kind != LootKind.Any;
	private static bool IsBolts(LootPityPick pick) => pick.Item is CrossbowBolt;

	[TestCase]
	public void NoRunGoesLongWithoutItsOwedFinds()
	{
		var atlas = TestFactories.Load<WorldAtlas>(TestFactories.AtlasPath);
		int gearKinds = atlas.LootPity.Needs.Single(need => need.Picks.All(IsGear)).Picks.Length;
		var failures = new List<string>();
		var healingFloors = new HashSet<string>();
		for (ulong run = 1; run <= 40; run++)
		{
			var floors = atlas.LootPity.Schedule(atlas.Place(atlas.LastDepth, run)).ToList();
			if (floors.Any(due => due.Count > atlas.LootPity.MaxPerFloor)) failures.Add($"run {run}: a floor holds too many finds");
			// At most three of six needs wait, and they go first on the next floor. Three can wait only when
			// healing was itself due, so the first track never waits on its fifth consecutive miss.
			foreach (var (name, limit, matches) in new (string, int, System.Func<LootPityPick, bool>)[]
				{ ("healing", 5, IsHealing), ("attribute potion", 4, IsAttribute), ("scroll", 6, IsScroll), ("gear", 4, IsGear), ("bolts", 6, IsBolts),
					("cleanse", 11, pick => pick.TypeId == "scroll.remove_curse") })
			{
				int dry = 0;
				foreach (var due in floors)
				{
					dry = due.Any(matches) ? 0 : dry + 1;
					if (dry >= limit) failures.Add($"run {run}: {dry} floors without {name}");
				}
			}
			// The bag deals every gear kind before repeating one, all of them being on offer from the first floor.
			var kinds = floors.SelectMany(due => due).Where(IsGear).Select(pick => pick.Kind).ToList();
			foreach (var bag in kinds.Chunk(gearKinds))
				if (bag.Distinct().Count() != bag.Length) failures.Add($"run {run}: gear repeats within a bag ({string.Join(", ", bag)})");
			healingFloors.Add(string.Join(",", floors.Select((due, index) => due.Any(IsHealing) ? index + 1 : 0).Where(depth => depth > 0)));
		}
		AssertArray(failures).OverrideFailureMessage(string.Join("\n", failures.Take(20))).IsEmpty();
		AssertInt(healingFloors.Count).IsGreater(35);
	}

	/// <summary>Every class is owed only gear it favors or that suits everyone, and still gets it in time.</summary>
	[TestCase]
	public void OwedGearSuitsTheHerosClass()
	{
		var atlas = TestFactories.Load<WorldAtlas>(TestFactories.AtlasPath);
		var failures = new List<string>();
		foreach (string id in new[] { "barbarian", "knight", "mage", "rogue" })
		{
			var kit = TestFactories.Load<CharacterClass>($"res://scenes/player/classes/class_{id}.tres").Kit;
			for (ulong run = 1; run <= 10; run++)
			{
				int dry = 0;
				uint depth = 0;
				foreach (var due in atlas.LootPity.Schedule(atlas.Place(atlas.LastDepth, run, kit)))
				{
					var place = atlas.Place(++depth, run, kit);
					dry = due.Any(IsGear) ? 0 : dry + 1;
					if (dry >= 4) failures.Add($"{id}, run {run}: {dry} floors without gear");
					foreach (var pick in due)
					{
						using var rng = GenerationRandom.Create(run, $"{id}:{depth}");
						var item = pick.Roll(null, place, rng, "find")[0].Item;
						var family = GearFamilies.Of(item);
						if (family != GearFamily.None && !kit.FavoredGear.HasFlag(family)) failures.Add($"{id}, run {run}, depth {depth}: {item.Name}");
					}
				}
			}
		}
		AssertArray(failures).OverrideFailureMessage(string.Join("\n", failures.Take(20))).IsEmpty();
	}

	[TestCase]
	public void NoNeedStarvesWhenEveryFloorIsFull()
	{
		var atlas = TestFactories.Load<WorldAtlas>(TestFactories.AtlasPath);
		// Six needs that are due on every floor compete for three places.
		var needs = atlas.LootPity.Needs.Select(need => new LootPityNeed { Id = need.Id, StartChance = 1, Picks = need.Picks }).ToArray();
		var profile = new LootPityProfile { Needs = needs, MaxPerFloor = 3 };
		var floors = profile.Schedule(atlas.Place(atlas.LastDepth, 1)).ToList();
		foreach (var need in needs)
			for (int floor = 1; floor < floors.Count; floor++)
				AssertBool(floors[floor - 1].Concat(floors[floor]).Any(need.Picks.Contains))
					.OverrideFailureMessage($"{need.Id} waited on both floors {floor} and {floor + 1}").IsTrue();
	}

	[TestCase]
	public async Task OwedFindsLieAmongTheFloorsLooseItems()
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var scope = runner;
		var failures = new List<string>();
		int finds = 0;
		// Runs 48 and 63 have labyrinths whose locked exit would take a find by chance; the last case rolls fewer loose items than finds.
		foreach (var (run, depth, looseItems) in new (ulong, uint, int?)[] { (1, 3, null), (48, 9, null), (63, 7, null), (104, 15, 1) })
		{
			if (looseItems is { } fixedCount) level.MapGenerator.MinLooseItems = level.MapGenerator.MaxLooseItems = fixedCount;
			TestFactories.Regenerate(level, run, depth);
			var (map, floor) = (level.MapGenerator.Map, level.MapGenerator.Floor);
			// A gatekeeper's sealed exit still counts as in reach: the hero has to pass it.
			var barred = floor.Doors.Where(entry => entry.Door.IsBarred && !entry.Door.IsSealed).Select(entry => entry.Connector).ToHashSet();
			var accessible = AccessSolutionValidator.Reachable(map, map.WorldToTile(floor.Arrival.GlobalPosition), barred);
			var due = level.MapGenerator.Atlas.LootPity.DueAt(level.Place);
			finds += due.Count;
			var loose = TestFactories.LooseItems(level).Where(pickup => accessible.Contains(map.WorldToTile(pickup.GlobalPosition)))
				.Select(pickup => pickup.Item).ToList();
			foreach (var pick in due)
				if (loose.FirstOrDefault(pick.Matches) is { } item) loose.Remove(item);
				else failures.Add($"run {run}: no {pick.Kind} {pick.TypeId}{pick.Item?.Name} among the loose items in reach");
			await TestFactories.AwaitPhysicsFrames(runner, 1);
		}
		AssertArray(failures).OverrideFailureMessage(string.Join("\n", failures)).IsEmpty();
		AssertInt(finds).IsGreater(0);
	}
}