using System;

/// <summary>
/// The families of class gear: what a hero class can favor (<see cref="CharacterClass.FavoredGear"/>) and loot leans
/// towards. Spell crystals belong to the wands and staves they go into, bolts to crossbows.
/// </summary>
[Flags]
public enum GearFamily
{
	None = 0,
	Daggers = 1,
	OneHanded = 2,
	TwoHanded = 4,
	Crossbows = 8,
	Magic = 16,
	Shields = 32,
	LightArmor = 64,
	MediumArmor = 128,
	HeavyArmor = 256,
}

public static class GearFamilies
{
	/// <summary>The family <paramref name="item"/> belongs to; <see cref="GearFamily.None"/> for what every class uses
	/// alike, such as jewelry, potions and gold.</summary>
	public static GearFamily Of(Item item) => item switch
	{
		MagicStaff or SpellCrystal => GearFamily.Magic,
		RangedWeapon or CrossbowBolt => GearFamily.Crossbows,
		Weapon { NameKind: "dagger" } => GearFamily.Daggers,
		Weapon { IsTwoHanded: true } => GearFamily.TwoHanded,
		Weapon => GearFamily.OneHanded,
		Armor { ValidSlots: ValidSlots.ShieldHand } => GearFamily.Shields,
		Armor { Weight: ArmorWeight.Light } => GearFamily.LightArmor,
		Armor { Weight: ArmorWeight.Medium } => GearFamily.MediumArmor,
		Armor { Weight: ArmorWeight.Heavy } => GearFamily.HeavyArmor,
		_ => GearFamily.None,
	};
}
