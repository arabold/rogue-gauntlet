/// <summary>
/// An item whose use acts on another item the player picks from the pack: a targeted scroll (identify, enchant), or a
/// crystal set into a wand or staff. The Pack tab asks for the target; <see cref="PlayerInventoryController.TryUse"/>
/// applies it.
/// </summary>
public interface ITargetingItem
{
	/// <summary>Whether using the item asks for a target; a scroll that acts on its reader does not.</summary>
	bool RequiresTarget { get; }
	/// <summary>Banner prompt shown while choosing the target, e.g. "Identify which item?".</summary>
	string TargetPrompt { get; }
	/// <summary>What the banner says when nothing in the pack is a valid target.</summary>
	string NoTargetMessage { get; }
	/// <summary>Whether <paramref name="slot"/> can be the target.</summary>
	bool IsValidTarget(Player player, InventoryItemSlot slot);
}