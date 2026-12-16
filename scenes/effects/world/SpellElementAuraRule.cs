using Godot;

/// <summary>
/// A wand or staff shows the aura of its bound spell's element. The element shows even while the spell itself is
/// unknown (<see cref="SpellCrystal"/>). A martial weapon shows its element only after identification.
/// </summary>
[GlobalClass]
public partial class SpellElementAuraRule : ElementAuraRule
{
	public override WorldEffectDefinition Resolve(Item item) => item switch
	{
		MagicStaff staff => For(staff.BoundSpell?.Element ?? DamageElement.None),
		Weapon { AttributesKnown: true } weapon => For(weapon.ElementalDamage.Element),
		_ => null,
	};
}