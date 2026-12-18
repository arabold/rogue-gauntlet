using System.Collections.Generic;
using Godot;

/// <summary>
/// Each element's badge, drawn white for <see cref="GamePalette.Element"/> to tint, for UI built in code: an elemental
/// weapon's corner and a monster's matchups. Authored scenes (the hero's resistances) assign the same files.
/// </summary>
public static class ElementBadges
{
	private static readonly Dictionary<DamageElement, Texture2D> Loaded = [];

	/// <summary>Loads each element's badge once; null for physical and arcane, which have none.</summary>
	public static Texture2D Of(DamageElement element)
	{
		if (Loaded.TryGetValue(element, out Texture2D badge)) return badge;
		string path = element switch
		{
			DamageElement.Fire => "res://scenes/items/bolts/icons/fire.svg",
			DamageElement.Water => "res://scenes/items/bolts/icons/frost.svg",
			DamageElement.Air => "res://scenes/items/bolts/icons/shock.svg",
			DamageElement.Earth => "res://scenes/magic/badges/earth.svg",
			_ => null,
		};
		return Loaded[element] = path == null ? null : GD.Load<Texture2D>(path);
	}
}