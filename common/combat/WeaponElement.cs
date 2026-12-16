/// <summary>One hand's additional elemental damage as a fraction of its own hit, before defenses.</summary>
public readonly record struct WeaponElement(DamageElement Element, float Fraction)
{
	public static DamageElement ForStat(StatType stat) => stat switch
	{
		StatType.FireDamage => DamageElement.Fire,
		StatType.EarthDamage => DamageElement.Earth,
		StatType.AirDamage => DamageElement.Air,
		StatType.WaterDamage => DamageElement.Water,
		_ => DamageElement.None,
	};

	public static StatType? Stat(DamageElement element) => element switch
	{
		DamageElement.Fire => StatType.FireDamage,
		DamageElement.Earth => StatType.EarthDamage,
		DamageElement.Air => StatType.AirDamage,
		DamageElement.Water => StatType.WaterDamage,
		_ => null,
	};

	/// <summary>Weights a paired hand's bonus by its share of the combined damage.</summary>
	public WeaponElement Scaled(float share) => this with { Fraction = Fraction * share };
}

/// <summary>Shares of a single rolled hit. Both ride the hit through guard, crits and vulnerability together.</summary>
public readonly record struct WeaponBonuses(WeaponElement Main, WeaponElement Offhand)
{
	public float Total => Main.Fraction + Offhand.Fraction;
}