using Godot;

/// <summary>
/// An item's effect icon on a texture: the badge that tells look-alike bolts and crystals apart, in its tint, hidden
/// when the item has none or its spell is not yet known. The pack slot, the hand slot and the item details all show it alike.
/// </summary>
public static class EffectIconDisplay
{
	/// <summary>The icon <paramref name="item"/> shows: none until its spell is known.</summary>
	public static Texture2D IconFor(Item item) => ItemIdentity.IsSpellKnown(item) ? item?.EffectIcon : null;

	public static void ShowEffectIcon(this TextureRect icon, Item item)
	{
		icon.Texture = IconFor(item);
		icon.SelfModulate = item?.EffectIconTint ?? Colors.White;
		icon.Visible = icon.Texture != null;
	}
}