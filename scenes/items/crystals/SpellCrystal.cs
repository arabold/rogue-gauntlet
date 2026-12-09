using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// A spell in a crystal. A wand or staff holds one, its <see cref="MagicStaff.Crystal"/>: the weapon sets the spell's
/// level and hit, the crystal which spell it casts. Socketing a crystal into a wielded wand or staff swaps it for the one
/// inside, which returns to the pack (<see cref="Inventory.Load"/>), so crystals are kept, never spent, and a weapon is
/// never empty; a cursed weapon keeps its crystal. Crystals have no tier: stronger spells drop only deeper (the crystal
/// pool's placements).
/// </summary>
[Tool]
[GlobalClass]
public partial class SpellCrystal : Item
{
	[Export] public SpellDefinition Spell { get; set => SetValue(ref field, value); }

	public override Texture2D EffectIcon => Spell?.Badge;
	public override Color EffectIconTint => GamePalette.Element(Spell?.Element ?? DamageElement.None);

	/// <summary>The crystals among <paramref name="pool"/>'s entries, in its order.</summary>
	public static IEnumerable<SpellCrystal> In(LootPool pool) => (pool?.Items ?? []).Select(entry => entry?.Item).OfType<SpellCrystal>();

	/// <summary>The crystal among <paramref name="pool"/>'s that holds the spell at <paramref name="spellPath"/>, or null.</summary>
	public static SpellCrystal Carrying(LootPool pool, string spellPath) => In(pool).FirstOrDefault(crystal => crystal.Spell?.ResourcePath == spellPath);

	/// <summary>The authored crystal this one is a copy of, which a wand or staff holds; itself when it is the definition.</summary>
	public SpellCrystal Definition => IsRuntimeInstance ? ResourceLoader.Load<SpellCrystal>(DefinitionPath) : this;
}