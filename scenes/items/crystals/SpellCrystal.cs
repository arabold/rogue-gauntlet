using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// A spell in a crystal. A wand or staff holds one, its <see cref="MagicStaff.BoundSpell"/>: the weapon sets the spell's
/// level and hit, the crystal which spell it casts. Setting a crystal into a wielded wand or staff swaps it for the one
/// inside, which returns to the pack, so crystals are kept, never spent, and a weapon is never empty; a cursed weapon keeps
/// its crystal. Crystals have no tier: stronger spells drop only deeper (the crystal pool's placements).
/// </summary>
[Tool]
[GlobalClass]
public partial class SpellCrystal : Item, ITargetingItem
{
	[Export] public SpellDefinition Spell { get; set => SetValue(ref field, value); }

	public override Texture2D EffectIcon => Spell?.Badge;
	public override Color EffectIconTint => ElementPalette.Color(Spell?.Element ?? DamageElement.None);

	/// <summary>The crystals among <paramref name="pool"/>'s entries, in its order.</summary>
	public static IEnumerable<SpellCrystal> In(LootPool pool) => (pool?.Items ?? []).Select(entry => entry?.Item).OfType<SpellCrystal>();

	public bool RequiresTarget => true;
	public string TargetPrompt => "Set the crystal in which wand or staff?";
	public string NoTargetMessage => "Wield a wand or staff to set the crystal in.";

	/// <summary>
	/// A wand or staff the hero wields that can cast the spell and holds another one. A cursed one is offered too, and
	/// refuses, so the player learns why (<see cref="PlayerInventoryController.TrySetCrystal"/>).
	/// </summary>
	public bool IsValidTarget(Player player, InventoryItemSlot slot) =>
		slot?.Item is MagicStaff staff && player?.Inventory?.IsEquipped(slot) == true && staff.CanBind(Spell)
		&& !staff.Holds(Spell);
}