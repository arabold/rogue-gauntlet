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

	[TestCase]
	public void NoRunGoesLongWithoutItsOwedFinds()
	{
		var atlas = TestFactories.Load<WorldAtlas>(TestFactories.AtlasPath);
		var failures = new List<string>();
		var healingFloors = new HashSet<string>();
		for (ulong run = 1; run <= 40; run++)
		{
			var floors = Enumerable.Range(1, (int)atlas.LastDepth).Select(depth => atlas.LootPity.DueAt(atlas.Place((uint)depth, run))).ToList();
			if (floors.Any(due => due.Count > atlas.LootPity.MaxPerFloor)) failures.Add($"run {run}: a floor holds too many finds");
			// Three finds fit a floor, so only gear, the last of the four needs, may wait for one with room.
			foreach (var (name, limit, matches) in new (string, int, System.Func<LootPityPick, bool>)[]
				{ ("healing", 5, IsHealing), ("attribute potion", 3, IsAttribute), ("scroll", 5, IsScroll), ("gear", 5, IsGear) })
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
			foreach (var bag in kinds.Chunk(8))
				if (bag.Distinct().Count() != bag.Length) failures.Add($"run {run}: gear repeats within a bag ({string.Join(", ", bag)})");
			healingFloors.Add(string.Join(",", floors.Select((due, index) => due.Any(IsHealing) ? index + 1 : 0).Where(depth => depth > 0)));
		}
		AssertArray(failures).OverrideFailureMessage(string.Join("\n", failures.Take(20))).IsEmpty();
		AssertInt(healingFloors.Count).IsGreater(35);
	}

	[TestCase]
	public async Task OwedFindsLieAmongTheFloorsLooseItems()
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var scope = runner;
		var failures = new List<string>();
		int finds = 0;
		for (ulong run = 1; run <= 6; run++)
		{
			TestFactories.Regenerate(level, run, 3);
			var due = level.MapGenerator.Atlas.LootPity.DueAt(level.Place);
			finds += due.Count;
			var loose = level.FindChildren("*", "", true, false).OfType<LootableItem>()
				.Where(pickup => !pickup.IsQueuedForDeletion() && pickup.GetMeta("persistent_id", "").AsString().Contains(":loose:"))
				.Select(pickup => pickup.Item).ToList();
			foreach (var pick in due)
				if (loose.FirstOrDefault(pick.Matches) is { } item) loose.Remove(item);
				else failures.Add($"run {run}: no {pick.Kind} {pick.TypeId} among the loose items");
			await TestFactories.AwaitPhysicsFrames(runner, 1);
		}
		AssertArray(failures).OverrideFailureMessage(string.Join("\n", failures)).IsEmpty();
		AssertInt(finds).IsGreater(0);
	}
}
