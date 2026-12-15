using System;

/// <summary>
/// How an element's resistance softens what that element does, one share for all of it: a contact's damage and each of
/// its effects' doses take (1 − resistance), so +50% halves both ("Resisted"), 100% stops the element outright and −50%
/// raises both by half ("Weak"). A lasting effect's dose is its seconds and its ticks take nothing more, so a burn half as
/// long deals half its damage. Physical damage has no resistance: armor is its
/// defense (<see cref="ArmorRules"/>). Arcane has none either, and no defense but a ward: it is the one element nothing
/// resists or is weak to.
/// </summary>
public static class ResistanceRules
{
	/// <summary>The most the hero's gear resists an element: the hero is never immune.</summary>
	public const float Cap = 0.75f;
	/// <summary>The deepest weakness a resistance reaches: double the damage and the dose.</summary>
	public const float Floor = -1f;
	/// <summary>Full resistance, which only a monster can author: nothing of the element gets through.</summary>
	public const float Immune = 1f;

	/// <summary>
	/// Each element a resistance can name, with the stat that resists it: the one list a resistible element joins.
	/// Arcane never joins it, so every resistance to it reads 0, whatever a monster, gear or a potion would set.
	/// </summary>
	private static readonly (DamageElement Element, StatType Stat)[] Resistances =
	[
		(DamageElement.Fire, StatType.FireResistance),
		(DamageElement.Earth, StatType.EarthResistance),
		(DamageElement.Air, StatType.AirResistance),
		(DamageElement.Water, StatType.WaterResistance),
	];

	/// <summary>The elements a resistance can name.</summary>
	public static readonly DamageElement[] Elements = Array.ConvertAll(Resistances, entry => entry.Element);

	/// <summary>The stat that resists <paramref name="element"/>; null for physical damage and arcane.</summary>
	public static StatType? Stat(DamageElement element)
	{
		foreach (var (candidate, stat) in Resistances)
			if (candidate == element) return stat;
		return null;
	}

	/// <summary>The element <paramref name="stat"/> resists; null for any other stat.</summary>
	public static DamageElement? Element(StatType stat)
	{
		foreach (var (element, candidate) in Resistances)
			if (candidate == stat) return element;
		return null;
	}

	public static bool IsResistance(StatType stat)
	{
		foreach (var (_, candidate) in Resistances)
			if (candidate == stat) return true;
		return false;
	}

	/// <summary><paramref name="resistance"/> within <see cref="Floor"/> and <paramref name="most"/>, <see cref="Immune"/> unless given.</summary>
	public static float Clamp(float resistance, float most = Immune) => Math.Clamp(resistance, Floor, most);

	/// <summary>The share of an element's damage, and of its effects' doses, that gets through <paramref name="resistance"/>.</summary>
	public static float Share(float resistance) => 1 - resistance;

	/// <summary>How a hit through <paramref name="resistance"/> reads: Weak below zero, Resisted above it.</summary>
	public static DamageEmphasis Emphasis(float resistance) =>
		resistance < 0 ? DamageEmphasis.Weak : resistance > 0 ? DamageEmphasis.Resisted : DamageEmphasis.None;
}