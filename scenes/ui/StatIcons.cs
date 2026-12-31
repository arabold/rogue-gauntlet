using System.Collections.Generic;
using Godot;

/// <summary>A small picture before a line, and the color it is drawn in.</summary>
public readonly record struct LineIcon(Texture2D Texture, Color Tint);

/// <summary>
/// The one picture per stat, wherever its number stands: an item's details, the hero's attributes and their effects. The
/// Hero page's authored rows assign the same files.
/// </summary>
public static class StatIcons
{
	private static readonly Dictionary<string, Texture2D> Loaded = [];

	public static LineIcon AttackSpeed => Gold("icon_haste");

	/// <summary>The icon of <paramref name="stat"/>: gold, or an element's badge in the element's color.</summary>
	public static LineIcon Of(StatType? stat) => stat switch
	{
		null => default,
		StatType.Strength => Gold("attribute_strength"),
		StatType.Dexterity => Gold("attribute_dexterity"),
		StatType.Vitality => Gold("attribute_vitality"),
		StatType.Intelligence => Gold("attribute_intelligence"),
		StatType.MaxHealth => Gold("icon_healing"),
		StatType.MaxMana => Gold("icon_mana"),
		StatType.MinDamage or StatType.MaxDamage => Gold("icon_damage"),
		StatType.CritChance => Gold("icon_crit"),
		StatType.Armor => Gold("icon_armor"),
		StatType.Speed => Gold("icon_movement"),
		StatType.DodgeDistance => Gold("icon_dodge"),
		{ } elemental => (ResistanceRules.Element(elemental) ?? ResistanceRules.DamageElementOf(elemental)) is { } element
			? new(ElementBadges.Of(element), GamePalette.Element(element)) : default,
	};

	/// <summary>The icon of a description's line: the condition it causes, in its element's color if it has one, else its stat.</summary>
	public static LineIcon Of(in DescriptionLine line) => line.Look is { Icon: { } icon, Element: var element }
		? new(icon, element == DamageElement.None ? GamePalette.UiGold : GamePalette.Element(element)) : Of(line.Stat);

	private static LineIcon Gold(string name)
	{
		if (!Loaded.TryGetValue(name, out Texture2D texture)) texture = Loaded[name] = GD.Load<Texture2D>($"res://assets/ui-kit/{name}.png");
		return new(texture, Colors.White);
	}
}