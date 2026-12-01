using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The varieties one loot category can yield, with where they drop and their quantities. Authored once and shared
/// by every <see cref="LootTableGroup"/> that budgets the category, so adding an item or retuning where it drops
/// is a single edit no matter how many tables drop the category.
/// </summary>
[Tool]
[GlobalClass]
public partial class LootPool : Resource
{
	[Export] public LootTableItem[] Items { get; set; } = [];
	/// <summary>Equipment entries drop in their item tier's gear band (<see cref="WorldAtlas.GearBand"/>) instead of a
	/// placement of their own; tier 0 drops at every depth. Other entries keep their own placement.</summary>
	[Export] public bool DropsByTier { get; set; }

	/// <summary>True if <paramref name="entry"/> may drop at <paramref name="place"/>: equipment in a pool that drops by
	/// tier by its tier's band in the place's atlas, everything else by its own placement.</summary>
	public bool IsEligibleAt(LootTableItem entry, FloorPlace place)
	{
		if (!DropsByTier || entry.Item is not EquipableItem equipment) { return entry.IsEligibleAt(place); }
		if (place == null) { return false; }
		Vector2I band = place.Atlas.GearBand(equipment.Tier);
		return equipment.Tier <= place.Atlas.Realms.Length && LootTableItem.IsWithin(place.Depth, (uint)band.X, (uint)band.Y);
	}

	/// <summary>The entries that can enter a weighted draw at <paramref name="place"/>, in authored order.</summary>
	public IEnumerable<LootTableItem> Candidates(FloorPlace place) => (Items ?? []).Where(entry => LootTableItem.CanRollAt(entry, place, this));

	/// <summary>
	/// Draws up to <paramref name="count"/> items by weight from the <see cref="Candidates"/> that pass
	/// <paramref name="filter"/>, then shuffles them so a heavier entry is as likely to take any place. With
	/// <paramref name="distinct"/>, an item is drawn at most once.
	/// </summary>
	public List<Item> Draw(FloorPlace place, int count, bool distinct, RandomNumberGenerator rng, Func<Item, bool> filter = null)
	{
		var candidates = Candidates(place).Where(entry => filter?.Invoke(entry.Item) != false).ToList();
		var drawn = new List<Item>();
		for (int i = 0; i < count && candidates.Count > 0; i++)
		{
			var entry = candidates[(int)rng.RandWeighted(candidates.Select(candidate => candidate.Weight).ToArray())];
			drawn.Add(entry.Item);
			if (distinct) candidates.RemoveAll(candidate => candidate.Item == entry.Item);
		}
		GenerationRandom.Shuffle(drawn, rng);
		return drawn;
	}

	/// <summary>Authoring problems: empty or invalid entries and placements, and equipment placements a pool that drops
	/// by tier would ignore.</summary>
	public string[] Validate()
	{
		var problems = new List<string>();
		if (Items == null || Items.Length == 0) { problems.Add($"{ResourcePath}: the pool has no entries."); }
		foreach (LootTableItem entry in Items ?? [])
		{
			if (entry?.Item == null) { problems.Add($"{ResourcePath}: an entry has no item."); continue; }
			string name = entry.Item.ResourcePath;
			if (!float.IsFinite(entry.Weight) || entry.Weight <= 0 || entry.Quantity <= 0) { problems.Add($"{name}: weight and quantity must be positive."); }
			if (entry.Placement != null) { problems.AddRange(entry.Placement.Validate(name)); }
			if (DropsByTier && entry.Item is EquipableItem equipment)
			{
				if (equipment.Tier < 0) { problems.Add($"{name}: tier {equipment.Tier} has no gear band."); }
				if (entry.Placement != null) { problems.Add($"{name}: drops in its tier's band; remove the entry's own placement."); }
			}
		}
		return problems.ToArray();
	}
}