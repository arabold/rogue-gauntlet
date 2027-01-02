using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// A reusable, weighted pool of possible drops. Authored once as a <c>.tres</c> and
/// shared by any number of <see cref="LootTableComponent"/>s, so adding or rebalancing
/// loot is a data-only change. The component owns the drop chance and how the table is
/// rolled; the table just describes what can drop, how likely each entry is, and on which
/// floors it is eligible.
/// </summary>
[Tool]
[GlobalClass]
public partial class LootTable : Resource
{
	/// <summary>Weighted entries this table can yield. Empty means nothing drops.</summary>
	[Export] public LootTableItem[] Items { get; set; } = [];

	/// <summary>Optional category budgets; use these or flat Items, not both.</summary>
	[Export] public LootTableGroup[] Groups { get; set; } = [];

	/// <summary>
	/// The chance that a drop is gear the hero's class favors, for rewards that should rarely disappoint, such as a
	/// gatekeeper's; 0 leaves it to the ordinary lean (<see cref="FloorPlace.LeanOf"/>).
	/// </summary>
	[Export(PropertyHint.Range, "0,1,0.05")] public float FavoredChance { get; set; }

	/// <summary>All configured entries, for authoring diagnostics and validation.</summary>
	public LootTableItem[] Entries => Groups?.Length > 0
		? Groups.Where(g => g != null).SelectMany(g => g.Pool?.Items ?? []).ToArray() : Items ?? [];

	/// <summary>Chooses an eligible category, then an eligible variety within that budget, for the floor at
	/// <paramref name="place"/>: placements and gear bands are the only fence keeping higher-tier items off early floors.</summary>
	public LootTableItem PickEntry(FloorPlace place, RandomNumberGenerator rng, System.Func<Item, bool> filter = null)
	{
		if (rng == null || place == null) { return null; }
		if (FavoredChance > 0 && place.Hero.FavoredGear != GearFamily.None)
		{
			bool favored = rng.Randf() < FavoredChance;
			if (Draw(place, rng, item => place.SuitsHero(item) == favored && filter?.Invoke(item) != false) is { } entry) return entry;
		}
		return Draw(place, rng, filter);
	}

	/// <summary>One weighted draw among what <paramref name="filter"/> lets through; null, without touching
	/// <paramref name="rng"/>, where the floor offers none of it.</summary>
	private LootTableItem Draw(FloorPlace place, RandomNumberGenerator rng, System.Func<Item, bool> filter)
	{
		List<LootCandidate> candidates;
		if (Groups?.Length > 0)
		{
			var groups = Groups.Where(g => g != null && float.IsFinite(g.Weight) && g.Weight > 0)
				.Select(g => (Group: g, Candidates: g.Pool?.Candidates(place, filter) ?? [])).Where(g => g.Candidates.Count > 0).ToArray();
			if (groups.Length == 0) { return null; }
			long selected = rng.RandWeighted(groups.Select(g => g.Group.Weight * SharedLean(g.Group.Pool, place)).ToArray());
			if (selected < 0) { return null; }
			candidates = groups[selected].Candidates;
		}
		else
		{
			candidates = [.. (Items ?? []).Where(entry => LootTableItem.CanRollAt(entry, place) && filter?.Invoke(entry.Item) != false)
				.Select(entry => new LootCandidate(entry, entry.Weight * place.LeanOf(entry.Item)))];
		}
		if (candidates.Count == 0) { return null; }
		long index = rng.RandWeighted(candidates.Select(candidate => candidate.Weight).ToArray());
		return index < 0 ? null : candidates[(int)index].Entry;
	}

	/// <summary>
	/// What a category's whole budget leans by: the lean its varieties share, such as crystals or bolts, which cannot lean
	/// among themselves. Mixed categories keep their budget and lean inside it, even on a floor that offers only one class's
	/// pieces of them, so the whole authored pool decides.
	/// </summary>
	private static float SharedLean(LootPool pool, FloorPlace place)
	{
		var leans = pool.Items.Where(LootTableItem.CanRoll).Select(entry => place.LeanOf(entry.Item)).Distinct().ToList();
		return leans.Count == 1 ? leans[0] : 1;
	}

	/// <summary>Authoring problems: flat items and groups together, groups without a pool, invalid pools and invalid
	/// placements of flat items.</summary>
	public string[] Validate()
	{
		var problems = new List<string>();
		if (Items?.Length > 0 && Groups?.Length > 0) { problems.Add($"{ResourcePath}: use flat Items or Groups, not both."); }
		foreach (LootTableItem entry in Items ?? [])
		{
			if (entry?.Placement != null) { problems.AddRange(entry.Placement.Validate(entry.Item?.ResourcePath ?? ResourcePath)); }
		}
		foreach (LootTableGroup group in Groups ?? [])
		{
			if (group?.Pool == null) { problems.Add($"{ResourcePath}: every group needs a pool."); continue; }
			problems.AddRange(group.Pool.Validate());
		}
		return problems.Distinct().ToArray();
	}
}