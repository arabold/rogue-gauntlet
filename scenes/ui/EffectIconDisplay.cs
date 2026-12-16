using Godot;

/// <summary>Inventory, quick actions, hands and details share the same badge and discovery rules.</summary>
public static class EffectIconDisplay
{
	/// <summary>
	/// <paramref name="item"/>'s badge and tint (<see cref="Item.EffectIcon"/>), hidden until the run knows its type and
	/// any spell it carries. Gear keeps a badge of its own rolled stats hidden until those are known.
	/// </summary>
	public static (Texture2D Texture, Color Tint) Resolve(Item item) =>
		item != null && ItemIdentity.IsTypeKnown(item) && ItemIdentity.IsSpellKnown(item) && item.EffectIcon is { } icon
			? (icon, item.EffectIconTint) : (null, Colors.White);

	/// <summary>Clear both texture and tint on reassignment.</summary>
	public static void ShowEffectIcon(this TextureRect icon, Item item)
	{
		(icon.Texture, icon.SelfModulate) = Resolve(item);
		icon.Visible = icon.Texture != null;
	}
}