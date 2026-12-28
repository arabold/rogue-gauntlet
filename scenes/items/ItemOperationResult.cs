/// <summary>Expected item-operation failures, separate from unexpected programming errors.</summary>
public enum ItemFailure
{
	None, InvalidQuantity, InvalidPolicy, IncompatibleStack,
	InsufficientSpace, NotOwned, InvalidTarget, ProtectedItem, WorldUnavailable, Busy, InvalidSave, Cursed,
	/// <summary>No wielded weapon takes the load: a crystal without a wand or staff that can cast it.</summary>
	NoFittingWeapon,
	/// <summary>The item would replace something at least as good: a backpack no larger than the worn one.</summary>
	NotAnUpgrade,
	/// <summary>The hero lacks an attribute the item asks for (<see cref="EquipmentRequirements"/>).</summary>
	RequirementsUnmet,
}

/// <summary>
/// An operation's outcome. <see cref="Subject"/> names the item that blocked it, e.g. the worn cursed item, or the one a
/// successful load changed.
/// </summary>
public readonly record struct ItemOperationResult(ItemFailure Failure, Item Subject = null)
{
	public bool Success => Failure == ItemFailure.None;
	public static ItemOperationResult Ok => new(ItemFailure.None);
}

public sealed record ItemQuantity(Item Item, int Quantity);