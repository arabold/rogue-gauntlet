using System.Collections.Generic;
using Godot;

/// <summary>
/// The badge gear shows for an element: a weapon's extra damage in it, an armor's resistance to it. The one place that
/// pairs elements with these icons; each loads once and stays held.
/// </summary>
public static class ElementBadges
{
	private static readonly Dictionary<string, Texture2D> Loaded = [];

	/// <summary>The badge of a weapon's extra <paramref name="element"/> damage, as its bolts show it; null for none.</summary>
	public static Texture2D Damage(DamageElement element) => Load(element switch
	{
		DamageElement.Fire => "res://scenes/items/bolts/icons/fire.svg",
		DamageElement.Water => "res://scenes/items/bolts/icons/frost.svg",
		DamageElement.Air => "res://scenes/items/bolts/icons/shock.svg",
		DamageElement.Earth => "res://scenes/magic/badges/earth.svg",
		_ => null,
	});

	/// <summary>The badge of an armor's resistance to <paramref name="element"/>; null for none.</summary>
	public static Texture2D Resistance(DamageElement element) => Load(element switch
	{
		DamageElement.Fire => "res://scenes/items/armor/icons/fire.svg",
		DamageElement.Water => "res://scenes/items/armor/icons/frost.svg",
		DamageElement.Air => "res://scenes/items/armor/icons/shock.svg",
		DamageElement.Earth => "res://scenes/items/armor/icons/earth.svg",
		_ => null,
	});

	private static Texture2D Load(string path)
	{
		if (path == null) return null;
		if (!Loaded.TryGetValue(path, out var texture)) Loaded[path] = texture = GD.Load<Texture2D>(path);
		return texture;
	}
}