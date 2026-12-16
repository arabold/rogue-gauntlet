using System.Linq;
using Godot;

/// <summary>
/// Gear whose magic Detect Magic sensed glows with the element its affixes serve: a resistance its element's aura, a
/// boost to intelligence the arcane one. Other magic has no element and shows nothing, so the glow tells what kind of
/// magic an item holds without naming it.
/// </summary>
[GlobalClass]
public partial class SensedMagicAuraRule : ElementAuraRule
{
	public override WorldEffectDefinition Resolve(Item item) =>
		item is EquipableItem { MagicSensed: true } gear ? For(SensedElement(gear)) : null;

	/// <summary>The element of <paramref name="gear"/>'s first affix that serves one; none when no affix does.</summary>
	public static DamageElement SensedElement(EquipableItem gear) =>
		gear is Weapon { ElementalDamage.Element: not DamageElement.None } weapon
			? weapon.ElementalDamage.Element : gear.AffixModifiers
		.Select(modifier => modifier.Value > 0 ? ElementOf(modifier.Stat) : DamageElement.None)
		.FirstOrDefault(element => element != DamageElement.None);

	private static DamageElement ElementOf(StatType stat) => stat is StatType.Intelligence or StatType.MaxMana
		? DamageElement.Arcane : ResistanceRules.Element(stat) ?? DamageElement.None;
}