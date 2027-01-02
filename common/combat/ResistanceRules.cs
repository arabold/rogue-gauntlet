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
	/// <summary>The most the hero's gear resists an element, poison aside (<see cref="HeroCap"/>).</summary>
	public const float Cap = 0.75f;
	/// <summary>The deepest weakness a resistance reaches: double the damage and the dose.</summary>
	public const float Floor = -1f;
	/// <summary>Full resistance, which a monster can author and the hero reaches against poison alone: nothing of the element gets through.</summary>
	public const float Immune = 1f;

	/// <summary>
	/// Each element a resistance can name, with the stat that resists it and the stat of a weapon's extra damage in it (none
	/// for poison, which weapons carry as a coating): the one list a resistible element joins. Arcane never joins it, so every
	/// resistance to it reads 0, whatever a monster, gear or a potion would set, and no weapon deals extra arcane damage.
	/// </summary>
	private static readonly (DamageElement Element, StatType Resistance, StatType? Damage)[] Stats =
	[
		(DamageElement.Fire, StatType.FireResistance, StatType.FireDamage),
		(DamageElement.Earth, StatType.EarthResistance, StatType.EarthDamage),
		(DamageElement.Air, StatType.AirResistance, StatType.AirDamage),
		(DamageElement.Water, StatType.WaterResistance, StatType.WaterDamage),
		(DamageElement.Poison, StatType.PoisonResistance, null),
	];

	/// <summary>The elements a resistance can name.</summary>
	public static readonly DamageElement[] Elements = Array.ConvertAll(Stats, entry => entry.Element);

	/// <summary>The stat that resists <paramref name="element"/>; null for physical damage and arcane.</summary>
	public static StatType? Stat(DamageElement element)
	{
		foreach (var entry in Stats)
			if (entry.Element == element) return entry.Resistance;
		return null;
	}

	/// <summary>The element <paramref name="stat"/> resists; null for any other stat.</summary>
	public static DamageElement? Element(StatType stat)
	{
		foreach (var entry in Stats)
			if (entry.Resistance == stat) return entry.Element;
		return null;
	}

	/// <summary>The stat of a weapon's extra damage in <paramref name="element"/>; null for physical damage, arcane and poison.</summary>
	public static StatType? DamageStat(DamageElement element)
	{
		foreach (var entry in Stats)
			if (entry.Element == element) return entry.Damage;
		return null;
	}

	/// <summary>The element of the extra weapon damage <paramref name="stat"/> adds; null for any other stat.</summary>
	public static DamageElement? DamageElementOf(StatType stat)
	{
		foreach (var entry in Stats)
			if (entry.Damage == stat) return entry.Element;
		return null;
	}

	/// <summary>The element <paramref name="stat"/> is about, resisting it or adding its damage; null for any other stat.</summary>
	public static DamageElement? ElementOf(StatType stat) => Element(stat) ?? DamageElementOf(stat);

	public static bool IsResistance(StatType stat) => Element(stat) != null;

	/// <summary>The most the hero resists <paramref name="element"/>: poison is the one thing a hero can become immune to.</summary>
	public static float HeroCap(DamageElement element) => element == DamageElement.Poison ? Immune : Cap;

	/// <summary><paramref name="resistance"/> within <see cref="Floor"/> and <paramref name="most"/>, <see cref="Immune"/> unless given.</summary>
	public static float Clamp(float resistance, float most = Immune) => Math.Clamp(resistance, Floor, most);

	/// <summary>The share of an element's damage, and of its effects' doses, that gets through <paramref name="resistance"/>.</summary>
	public static float Share(float resistance) => 1 - resistance;

	/// <summary>How a hit through <paramref name="resistance"/> reads: Weak below zero, Resisted above it.</summary>
	public static DamageEmphasis Emphasis(float resistance) =>
		resistance < 0 ? DamageEmphasis.Weak : resistance > 0 ? DamageEmphasis.Resisted : DamageEmphasis.None;
}