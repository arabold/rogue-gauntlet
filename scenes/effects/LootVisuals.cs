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
}