using System.Collections.Generic;
using System.Linq;

/// <summary>
/// What gear asks of its wearer. The hero wears an item only while it has every attribute the item asks for, counted
/// without the item's own bonuses (<see cref="PlayerStats.MeetsRequirements"/>): it cannot be put on before, and comes off
/// as soon as that ends. A cursed item cannot come off, so it stays on and does nothing
/// (<see cref="Inventory.IsDisabled"/>). See docs/stats-and-itemization.md.
/// </summary>
public static class EquipmentRequirements
{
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

	/// <summary>What is missing, as the hero is told: "12 Strength and 9 Dexterity".</summary>
	public static string Describe(IEnumerable<RequirementShortfall> shortfalls) =>
		string.Join(" and ", shortfalls.Select(shortfall => $"{shortfall.Required} {shortfall.Attribute}"));
}

/// <summary>An attribute an item asks more of than the hero has, without the item's own bonuses, rounded down.</summary>
public readonly record struct RequirementShortfall(StatType Attribute, int Required, int Have);