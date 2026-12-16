using Godot;

/// <summary>Inventory, quick actions, hands and details share the same badge and discovery rules.</summary>
public static class EffectIconDisplay
{
	/// <summary>Spell shape depends on spell knowledge. Martial damage and armor depend on this piece's stats.</summary>
	public static (Texture2D Texture, Color Tint) Resolve(Item item)
	{
		if (item == null || !ItemIdentity.IsTypeKnown(item) || !ItemIdentity.IsSpellKnown(item))
			return (null, Colors.White);
		if (item is MagicStaff || item is not (Weapon or Armor))
			return (item.EffectIcon, item.EffectIconTint);
		if (!ItemIdentity.AreStatsKnown(item)) return (null, Colors.White);

		var element = item is Armor armor ? armor.StrongestResistance : ((Weapon)item).ElementalDamage.Element;
		string icon = element switch
		{
			DamageElement.Fire => "fire",
			DamageElement.Water => "frost",
			DamageElement.Air => "shock",
			DamageElement.Earth => "earth",
			_ => null,
		};
		if (icon == null) return (null, Colors.White);
		string path = item is Armor ? $"res://scenes/items/armor/icons/{icon}.svg"
			: element == DamageElement.Earth ? "res://scenes/magic/badges/earth.svg"
			: $"res://scenes/items/bolts/icons/{icon}.svg";
		return (GD.Load<Texture2D>(path), GamePalette.Element(element));
	}

	/// <summary>Clear both texture and tint on reassignment.</summary>
	public static void ShowEffectIcon(this TextureRect icon, Item item)
	{
		(icon.Texture, icon.SelfModulate) = Resolve(item);
		icon.Visible = icon.Texture != null;
	}
}