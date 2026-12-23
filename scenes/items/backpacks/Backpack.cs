using Godot;

/// <summary>
/// A carrying capacity for the rest of the run. Picking one up straps it on in place of the worn pack
/// (<see cref="Inventory.Pack"/>), so it never takes a slot and is never carried, sold or dropped; only a larger pack
/// than the worn one can be taken.
/// </summary>
[Tool]
[GlobalClass]
public partial class Backpack : Item
{
	public Backpack() => ShowInInventory = false;

	[Export(PropertyHint.Range, "1,100")] public int Capacity { get; set => SetValue(ref field, value); }

	/// <summary>Whether <paramref name="item"/> is worth taking with a pack of <paramref name="capacity"/>: anything but a
	/// pack no larger than that one.</summary>
	public static bool IsUseful(Item item, int capacity) => item is not Backpack pack || pack.Capacity > capacity;

	public override ItemOperationResult CanPickUp(Player player) =>
		IsUseful(this, player.Inventory.Capacity) ? ItemOperationResult.Ok : new(ItemFailure.NotAnUpgrade);

	public override void OnPickup(Player player, int quantity) => player.Inventory.Pack = this;
}