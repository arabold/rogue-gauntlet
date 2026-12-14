using Godot;

/// <summary>
/// A wand or staff shows the aura of its bound spell's element. The element shows even while the spell itself is
/// unknown (<see cref="SpellCrystal"/>), and any model can carry any element.
/// </summary>
[GlobalClass]
public partial class SpellElementAuraRule : ElementAuraRule
{
	public override WorldEffectDefinition Resolve(Item item) => item is MagicStaff { BoundSpell: { } spell } ? For(spell.Element) : null;
}