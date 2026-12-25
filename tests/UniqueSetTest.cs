namespace RogueGauntlet.Tests;

using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Each run holds one whole Unique set, its pieces found one at a time late in the run and in an order of their own. A
/// piece stays Unique, uncursed and finished wherever it is found. Needs the Godot runtime for the authored resources
/// and the level.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class UniqueSetTest
{
	private const int Runs = 200;

	[TestCase]
	public void EveryRunHoldsOneWholeSetSpreadOverItsLateFloors()
	{
		var profile = TestFactories.Load<WorldAtlas>(TestFactories.AtlasPath).UniqueSets;
		AssertArray(profile.Validate()).IsEmpty();
		var sets = profile.Pieces.GroupBy(piece => piece.SetName).ToDictionary(set => set.Key, set => set.ToHashSet());
		AssertInt(sets.Count).IsEqual(4);
		var found = new Dictionary<string, int>();
		var firstSlots = new HashSet<ValidSlots>();
		for (ulong run = 1; run <= Runs; run++)
		{
			var schedule = profile.Schedule(run);
			string name = schedule.Values.First().SetName;
			AssertBool(sets[name].SetEquals(schedule.Values)).OverrideFailureMessage($"run {run}: not the whole {name} set").IsTrue();
			AssertBool(schedule.Keys.All(depth => depth >= profile.FirstDepth && depth <= profile.LastDepth)).IsTrue();
			AssertBool(schedule.All(entry => profile.PieceAt(run, entry.Key) == entry.Value)).IsTrue();
			found[name] = found.GetValueOrDefault(name) + 1;
			firstSlots.Add(schedule.MinBy(entry => entry.Key).Value.ValidSlots);
		}
		AssertInt(found.Count).IsEqual(sets.Count);
		AssertInt(found.Values.Min()).OverrideFailureMessage("a set hardly ever comes").IsGreater(Runs / sets.Count / 2);
		AssertInt(firstSlots.Count).OverrideFailureMessage("the first piece found is always of the same kind").IsEqual(3);
	}

	[TestCase]
	public void APieceStaysUniqueAndFinishedWhereverItIsFound()
	{
		var profile = TestFactories.Load<WorldAtlas>(TestFactories.AtlasPath).UniqueSets;
		var ladder = profile.CreationPolicy.QualityLadder;
		foreach (var definition in profile.Pieces)
		{
			using var rng = GenerationRandom.Create(7, "unique-test", definition.ResourcePath);
			var piece = (EquipableItem)ItemFactory.Create(definition, profile.CreationPolicy, TestFactories.Place(profile.FirstDepth), rng);
			AssertObject(piece.Quality).IsEqual(ItemQuality.Unique);
			AssertInt(piece.Affixes.Count).IsEqual(ladder.Level(ItemQuality.Unique).MaxAffixes);
			AssertBool(piece.IsCursed || piece.AttributesKnown || LootRoller.CanEnchant(piece, ladder)).IsFalse();
			AssertString(ItemIdentity.ComposeDisplayName(piece, null)).StartsWith(definition.Name);
			AssertString(ItemIdentity.ComposeBaseLine(piece, null)).IsEqual($"{definition.SetName} set");
			var record = ItemSaveCodec.Capture(piece, 1);
			AssertString(JsonSerializer.Serialize(ItemSaveCodec.Capture(ItemSaveCodec.Restore(record), 1))).IsEqual(JsonSerializer.Serialize(record));
		}
	}

	[TestCase]
	public async Task GeneratedFloorsHoldExactlyThePiecesTheRunSchedules()
	{
		const ulong seed = 42;
		var schedule = TestFactories.Load<WorldAtlas>(TestFactories.AtlasPath).UniqueSets.Schedule(seed);
		uint empty = schedule.Keys.Min() - 1;
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var scope = runner;
		foreach (uint depth in schedule.Keys.Order().Prepend(empty))
		{
			TestFactories.Regenerate(level, seed, depth);
			TestFactories.RemoveFloorMonsters(level);
			await TestFactories.AwaitPhysicsFrames(runner, 2);
			var pieces = level.FindChildren("*", "", true, false).OfType<LootableItem>()
				.Where(pickup => !pickup.IsQueuedForDeletion() && pickup.Item is EquipableItem { Quality: ItemQuality.Unique }).ToArray();
			AssertArray(pieces.Select(pickup => pickup.Item.DefinitionPath).ToArray()).OverrideFailureMessage($"depth {depth}")
				.ContainsExactly(schedule.TryGetValue(depth, out var piece) ? new[] { piece.ResourcePath } : System.Array.Empty<string>());
			AssertBool(pieces.All(pickup => level.MapGenerator.Floor.IsReachable(level.MapGenerator.ToLocal(pickup.GlobalPosition)))).IsTrue();
		}
	}
}