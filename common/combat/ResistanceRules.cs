using System;

/// <summary>
/// How an element's resistance softens what that element does: a contact's damage takes (1 − resistance) and each of
/// its effects' doses (1 − 2 × resistance), never below nothing, so at −50% a defender takes 1.5× the damage and twice
/// the dose ("Weak") and at +50% half the damage and no effect at all ("Resisted"). A lasting effect's dose is its
/// seconds; its ticks take nothing more. Physical damage has no resistance: armor is its defense (<see cref="ArmorRules"/>).
/// Arcane has none either, and no defense but a ward: it is the one element nothing resists or is weak to.
/// </summary>
public static class ResistanceRules
{
	/// <summary>The most any actor resists an element; gear never makes the hero immune.</summary>
	public const float Cap = 0.75f;
	/// <summary>The deepest weakness a stat can reach: three times the dose, double the damage.</summary>
	public const float Floor = -1f;
	/// <summary>The widest resistance or weakness a monster is authored with: monsters are never immune.</summary>
	public const float MonsterLimit = 0.5f;

	/// <summary>
	/// Each element a resistance can name, with the stat that resists it: the one list a resistible element joins.
	/// Arcane never joins it (<see cref="CanResist"/>).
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
		if (!CanResist(element)) return null;
		foreach (var (candidate, stat) in Resistances)
			if (candidate == element) return stat;
		return null;
	}

	/// <summary>
	/// Whether an actor can resist <paramref name="element"/> at all. Physical damage meets armor instead, and arcane
	/// meets nothing: every resistance to it reads 0, whatever a monster, gear or a potion would set.
	/// </summary>
	public static bool CanResist(DamageElement element) => element is not (DamageElement.None or DamageElement.Arcane);

	public static bool IsResistance(StatType stat)
	{
		foreach (var (_, candidate) in Resistances)
			if (candidate == stat) return true;
		return false;
	}

	/// <summary><paramref name="resistance"/> within <see cref="Floor"/> and <see cref="Cap"/>.</summary>
	public static float Clamp(float resistance) => Math.Clamp(resistance, Floor, Cap);

	/// <summary>The share of an element's damage that lands through <paramref name="resistance"/>.</summary>
	public static float DamageScale(float resistance) => MathF.Max(0, 1 - resistance);

	/// <summary>The share of an element's effect dose that takes hold through <paramref name="resistance"/>; 0 resists it.</summary>
	public static float Dose(float resistance) => MathF.Max(0, 1 - 2 * resistance);

	/// <summary>How a hit through <paramref name="resistance"/> reads: Weak below zero, Resisted above it.</summary>
	public static DamageEmphasis Emphasis(float resistance) =>
		resistance < 0 ? DamageEmphasis.Weak : resistance > 0 ? DamageEmphasis.Resisted : DamageEmphasis.None;
}