/// <summary>
/// The one rule for gear the hero cannot handle: an item whose attribute requirements the hero misses does its job
/// <see cref="Penalty"/> worse, and only that item. A weapon hits that much softer and that much less often, a wand or
/// staff also makes its spells cost that much more, and body armor, a helmet or a shield slows the wearer by it. Gear's
/// slowdowns add up, and from <see cref="RootSlowdown"/> on the hero cannot move at all. See
/// docs/stats-and-itemization.md.
/// </summary>
public static class EquipmentRequirements
{
	/// <summary>The share of its job an unmet item loses.</summary>
	public const float Penalty = 0.2f;

	/// <summary>Gear's slowdown (armor weight and unmet pieces) that roots the hero.</summary>
	public const float RootSlowdown = 0.75f;

	/// <summary>The primary attributes an item can ask for, in the order they are quoted.</summary>
	public static readonly StatType[] Attributes = [StatType.Strength, StatType.Dexterity, StatType.Intelligence];

	/// <summary>The points of <paramref name="attribute"/> <paramref name="item"/> asks for; 0 asks for nothing.</summary>
	public static int Required(EquipableItem item, StatType attribute) => attribute switch
	{
		StatType.Strength => item.RequiredStrength,
		StatType.Dexterity => item.RequiredDexterity,
		StatType.Intelligence => item.RequiredIntelligence,
		_ => 0,
	};
}

/// <summary>An attribute an item asks more of than the hero has, without the item's own bonuses, rounded down.</summary>
public readonly record struct RequirementShortfall(StatType Attribute, int Required, int Have);