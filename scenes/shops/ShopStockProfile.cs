using Godot;
using System.Collections.Generic;

/// <summary>A fixed shelf allocation drawn from a weighted, depth-filtered pool.</summary>
[GlobalClass]
public partial class ShopStockProfile : Resource
{
	[Export] public string Id { get; set; } = "";
	[Export] public LootPool Pool { get; set; }
	[Export(PropertyHint.Range, "1,20,1,or_greater")] public int Quantity { get; set; } = 1;
	[Export] public bool DistinctItems { get; set; }
	/// <summary>Equipment comes only from the newest tier at the shop's depth (<see cref="WorldAtlas.NewestGearTier"/>),
	/// without the older pieces a shared loot pool still drops there.</summary>
	[Export] public bool NewestTierOnly { get; set; }

	/// <summary>Draws this allocation for a shop at <paramref name="place"/>, leaving out what no merchant sells.</summary>
	public List<LootTableItem> Draw(FloorPlace place, RandomNumberGenerator rng) =>
		Pool.Draw(place, Quantity, DistinctItems, rng, item => ShopProfile.CanStock(item)
			&& (!NewestTierOnly || item is not EquipableItem gear || gear.Tier == place.Atlas.NewestGearTier(place.Depth)));
}