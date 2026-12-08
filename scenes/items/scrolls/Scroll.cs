using Godot;

/// <summary>
/// A one-shot readable item: identify, enchant, teleport, summon, or a scroll that acts on its reader. Reuses
/// <see cref="ConsumableItem"/>'s identification, effects and action-slot plumbing; <see cref="Effect"/> is only set for
/// scrolls that act on items or the world (stat scrolls author <see cref="BuffedItem.Effects"/>, like potions).
/// </summary>
[Tool]
[GlobalClass]
public partial class Scroll : ConsumableItem, ITargetingItem
{
	[Export] public ScrollEffect Effect { get; protected set => SetValue(ref field, value); }

	public bool RequiresTarget => Effect?.RequiresTarget == true;
	public string TargetPrompt => Effect?.TargetPrompt ?? "";
	public string NoTargetMessage => "Nothing suitable. The scroll stays rolled up.";
	public bool IsValidTarget(Player player, InventoryItemSlot slot) => Effect?.IsValidTarget(player, slot) == true;

	public override void PerformAction(Player player)
	{
		if (Effect == null)
		{
			base.PerformAction(player);
			return;
		}

		// Targeted effects were already applied by the inventory targeting flow before
		// this scroll was consumed; only untargeted effects run here.
		if (!Effect.RequiresTarget)
		{
			Effect.Apply(player);
		}
	}
}
