using Godot;

/// <summary>
/// Maps an item to the color of its loot beam and glow: equipment by its quality (<see cref="GamePalette.Quality(Item)"/>),
/// gold and keys by their type, everything else neutral.
/// </summary>
public static class LootVisuals
{
	public static Color ResolveColor(Item item) => item switch
	{
		Gold => GamePalette.LootGold,
		KeyItem key => key.MarkerColor,
		_ => GamePalette.Quality(item),
	};

	/// <summary>Gold, consumables and ordinary gear are everyday finds; keys, Magic and Rare are treasure.</summary>
	public static LootBeamTier ResolveTier(Item item) => item switch
	{
		IQualityItem { Quality: ItemQuality.Unique } => LootBeamTier.Unique,
		KeyItem or IQualityItem { Quality: >= ItemQuality.Magic } => LootBeamTier.Treasure,
		_ => LootBeamTier.Everyday,
	};
}