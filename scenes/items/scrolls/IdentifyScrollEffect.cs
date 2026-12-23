using Godot;

/// <summary>
/// The classic "scroll of identify": reveals a chosen item's hidden type (run-wide), its own hidden attributes and
/// whether it is cursed.
/// </summary>
[Tool]
[GlobalClass]
public partial class IdentifyScrollEffect : ScrollEffect
{
	public override bool RequiresTarget => true;

	public override bool IsValidTarget(Player player, InventoryItemSlot slot)
	{
		return slot?.Item != null && !ItemIdentity.IsFullyIdentified(slot.Item);
	}

	public override void ApplyToTarget(Player player, InventoryItemSlot slot)
	{
		if (slot == null)
		{
			return;
		}

		bool typeRevealed = player?.GetAncestorOrNull<Level>()?.Run.IdentifyItemType(slot.Item, IdentificationSource.Scroll) == true;
		slot.Item.RevealOwnTraits();
		// Announced as a change to a worn item, so the stat sheet and hand panels drop their "(+?)" for it.
		player?.Inventory?.ChangeItem<Item>(slot, _ => { });
		// A revealed type already says what the item is ("X is Y"); only gear whose type was known needs its own line.
		if (!typeRevealed) Announce(ItemIdentity.ResolveDisplayName(slot.Item));
	}
}
