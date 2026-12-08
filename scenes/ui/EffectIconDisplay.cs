using Godot;

/// <summary>
/// An item's effect icon on a texture: the badge that tells look-alike bolts and crystals apart, in its tint, hidden
/// when the item has none. The pack slot, the hand slot and the item details all show it alike.
/// </summary>
public static class EffectIconDisplay
{
	public static void ShowEffectIcon(this TextureRect icon, Item item)
	{
		icon.Texture = item?.EffectIcon;
		icon.SelfModulate = item?.EffectIconTint ?? Colors.White;
		icon.Visible = icon.Texture != null;
	}
}