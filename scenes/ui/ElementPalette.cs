using Godot;

/// <summary>
/// One color per <see cref="DamageElement"/>, tinting the uncolored spell badges of crystals and the wands and staves
/// holding them. Placeholder hues, matched to the elemental bolts' icons, until the color scheme's element families land.
/// </summary>
public static class ElementPalette
{
	public static readonly Color Fire = new("ffbc79");
	public static readonly Color Earth = new("d2a86a");
	public static readonly Color Air = new("7fe3cf");
	public static readonly Color Water = new("9fd8ff");

	/// <summary>The element's color; white for physical, which keeps an icon as drawn.</summary>
	public static Color Color(DamageElement element) => element switch
	{
		DamageElement.Fire => Fire,
		DamageElement.Earth => Earth,
		DamageElement.Air => Air,
		DamageElement.Water => Water,
		_ => Colors.White,
	};
}