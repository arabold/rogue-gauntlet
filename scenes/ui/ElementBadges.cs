using System.Collections.Generic;
using Godot;

/// <summary>
/// Each element's badge, drawn white for <see cref="GamePalette.Element"/> to tint, wherever an element
/// shows: an elemental weapon's corner, a monster's matchups and the hero's resistances.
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
			DamageElement.Fire => "res://assets/ui-kit/mark_fire.png",
			DamageElement.Water => "res://assets/ui-kit/mark_frost.png",
			DamageElement.Air => "res://assets/ui-kit/mark_shock.png",
			DamageElement.Earth => "res://assets/ui-kit/mark_earth.png",
			DamageElement.Poison => "res://assets/ui-kit/mark_poison.png",
			_ => null,
		};
		return Loaded[element] = path == null ? null : GD.Load<Texture2D>(path);
	}
}