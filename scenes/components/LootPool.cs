using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>An entry that can enter a weighted draw on a floor, with its weight there.</summary>
public readonly record struct LootCandidate(LootTableItem Entry, float Weight);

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
	/// <summary>Equipment entries drop in their item tier's gear band (<see cref="WorldAtlas.GearBand"/>) from the depth
	/// the run's deal debuts them at, instead of a placement of their own; tier 0 drops at every depth. Other entries keep
	/// their own placement.</summary>
	[Export] public bool DropsByTier { get; set; }
	/// <summary>In a pool that drops by tier, the weight multiplier for equipment on its debut depth and the next, so the
	/// newest gear turns up early instead of drowning among older pieces; 1 turns it off.</summary>
	[Export(PropertyHint.Range, "1,10,0.5")] public float DebutWeight { get; set; } = 3f;
	/// <summary>The pool fills only a stretch of the run by design, as backpacks drop only before the shop that sells
	/// them, so depths where it offers nothing are no coverage gap. A table's group draws nothing from it there, and its
	/// weight goes to the other groups.</summary>
	[Export] public bool SomeDepthsOnly { get; set; }

	/// <summary>True if <paramref name="entry"/> may drop at <paramref name="place"/>: equipment in a pool that drops by
	/// tier from its debut to the end of its tier's band, everything else by its own placement.</summary>
	public bool IsEligibleAt(LootTableItem entry, FloorPlace place) => WeightAt(entry, place, Debuts(place)) > 0;

	/// <summary>The entries that can enter a weighted draw at <paramref name="place"/>, with their weight there, leaning
	/// towards the hero's class (<see cref="FloorPlace.LeanOf"/>), in authored order.</summary>
	public List<LootCandidate> Candidates(FloorPlace place, Func<Item, bool> filter = null)
	{
		var debuts = Debuts(place);
		var candidates = new List<LootCandidate>();
		foreach (LootTableItem entry in Items ?? [])
			if (WeightAt(entry, place, debuts) is var weight && weight > 0 && filter?.Invoke(entry.Item) != false)
				candidates.Add(new(entry, weight * (place?.LeanOf(entry.Item) ?? 1)));
		return candidates;
	}

	/// <summary>
	/// Draws up to <paramref name="count"/> entries by weight from the <see cref="Candidates"/> whose items pass
	/// <paramref name="filter"/>, then shuffles them so a heavier entry is as likely to take any place. With
	/// <paramref name="distinct"/>, an item is drawn at most once.
	/// </summary>
	public List<LootTableItem> Draw(FloorPlace place, int count, bool distinct, RandomNumberGenerator rng, Func<Item, bool> filter = null)
	{
		var candidates = Candidates(place, filter);
		var drawn = new List<LootTableItem>();
		for (int i = 0; i < count && candidates.Count > 0; i++)
		{
			var entry = candidates[(int)rng.RandWeighted(candidates.Select(candidate => candidate.Weight).ToArray())].Entry;
			drawn.Add(entry);
			if (distinct) candidates.RemoveAll(candidate => candidate.Entry.Item == entry.Item);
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
		if (!float.IsFinite(DebutWeight) || DebutWeight < 1) { problems.Add($"{ResourcePath}: the debut weight must be at least 1."); }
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

	/// <summary>The weight <paramref name="entry"/> draws with at <paramref name="place"/>; 0 where it cannot drop.</summary>
	private float WeightAt(LootTableItem entry, FloorPlace place, Dictionary<Item, uint> debuts)
	{
		if (!LootTableItem.CanRoll(entry)) { return 0; }
		if (!DropsByTier || entry.Item is not EquipableItem equipment) { return entry.IsEligibleAt(place) ? entry.Weight : 0; }
		if (place == null || equipment.Tier < 0 || place.IsStartingGear(equipment)) { return 0; }
		if (equipment.Tier == 0) { return entry.Weight; }
		if (!debuts.TryGetValue(equipment, out uint debut)) { return 0; }
		Vector2I band = place.Atlas.GearBand(equipment.Tier);
		if (place.Depth < debut || (band.Y > 0 && place.Depth > band.Y)) { return 0; }
		return place.Depth <= debut + 1 ? entry.Weight * DebutWeight : entry.Weight;
	}

	/// <summary>
	/// The run's gear deal: the depth each tiered piece of equipment debuts at in <paramref name="place"/>'s run. Each
	/// tier's pieces of one kind (class and slots: one-handed weapons, bows, staffs, shields, helmets, rings...) are
	/// ordered by a hash of the run seed and the piece and spread in that order over the tier's realm's first floors
	/// (<see cref="WorldAtlas.GearDebut"/>), so every kind debuts on the realm's first floor and the rest arrive floor by
	/// floor, in a different order each run. The hash keys only the run and the piece, so pools holding the same pieces
	/// deal them alike. The hero's own starting gear never drops, so it takes no place in the deal and the kind's other
	/// pieces still debut from the realm's first floor.
	/// </summary>
	private Dictionary<Item, uint> Debuts(FloorPlace place) =>
		!DropsByTier || place == null ? NoDebuts : place.Derived(this, () => Deal(place));

	private static readonly Dictionary<Item, uint> NoDebuts = [];

	private Dictionary<Item, uint> Deal(FloorPlace place)
	{
		var debuts = new Dictionary<Item, uint>();
		var kinds = (Items ?? []).Select(entry => entry?.Item).OfType<EquipableItem>().Distinct()
			.Where(item => item.Tier >= 1 && item.Tier <= place.Atlas.Realms.Length && !place.IsStartingGear(item))
			.GroupBy(item => (item.Tier, Kind: item.GetType(), item.ValidSlots));
		foreach (var kind in kinds)
		{
			var order = kind.OrderBy(item => GenerationRandom.OrderKey(place.RunSeed, GenerationRandom.LootDebuts,
				string.IsNullOrEmpty(item.ResourcePath) ? item.ResourceName : item.ResourcePath)).ToList();
			for (int rank = 0; rank < order.Count; rank++) { debuts[order[rank]] = place.Atlas.GearDebut(kind.Key.Tier, rank, order.Count); }
		}
		return debuts;
	}
}