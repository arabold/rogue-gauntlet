using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The run menu's Pack tab: everything the hero carries as a grid of niches, the four quick slots beneath it, and the
/// selected item large on the right. Its prompts use the item, wear it, load crossbow bolts, set a crystal, give it a quick
/// slot or drop it. An item that needs a target (an identify or enchant scroll, a crystal) turns the grid into a choice:
/// what it cannot act on dims, the banner says what it asks for, and choosing an item is the answer.
/// </summary>
public partial class PackTab : ItemGridTab
{
	/// <summary>Holds the quick slots in order; clicking one gives it the selected item.</summary>
	[Export] public Container QuickRow { get; set; }

	private static readonly StringName[] QuickActions = ["quick_item_1", "quick_item_2", "quick_item_3", "quick_item_4"];

	/// <summary>The scroll or crystal waiting for the player to choose what it acts on; null outside such a choice.</summary>
	private InventoryItemSlot _reading;

	public override string CancelLabel => _reading != null ? "Cancel" : "Close";
	/// <summary>While an item asks for its target, choosing an item is the answer.</summary>
	public override bool AsksWhatToDo => base.AsksWhatToDo && _reading == null;

	public override void _Ready()
	{
		ActionContainer[] quickSlots = [.. QuickRow.GetChildren().OfType<ActionContainer>()];
		for (int i = 0; i < Mathf.Min(quickSlots.Length, QuickActions.Length); i++)
		{
			StringName action = QuickActions[i];
			quickSlots[i].GuiInput += @event =>
			{
				if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
				{
					Invoke(action);
				}
			};
		}
	}

	public override void Open(Player player)
	{
		base.Open(player);
		Watch(player.Inventory, Refresh);
		Refresh();
	}

	public override void Close()
	{
		Cancel();
		base.Close();
	}

	public override IEnumerable<MenuPrompt> Prompts
	{
		get
		{
			if (Player == null || Selected?.Slot is not { Item: { } item } entry)
			{
				yield break;
			}

			if (_reading != null)
			{
				if (IsTarget(entry))
				{
					yield return new MenuPrompt("Choose", Accept);
				}
				yield break;
			}

			switch (item)
			{
				case ConsumableItem consumable:
					yield return new MenuPrompt(item is Scroll ? "Read" : item is FoodItem { IsDrink: false } ? "Eat" : "Drink", Accept);
					if (consumable.AllowQuickUse)
					{
						yield return new MenuPrompt("Quick Slot", QuickActions);
					}
					break;
				case EquipableItem or CrossbowBolt:
					foreach (MenuPrompt prompt in WearPrompts(entry))
					{
						yield return prompt;
					}
					break;
				case SpellCrystal:
					yield return new MenuPrompt("Socket", Accept);
					break;
			}
			if (CanDrop(entry))
			{
				yield return new MenuPrompt("Drop", Drop);
			}
		}
	}

	public override void Invoke(StringName action)
	{
		if (Player == null || Selected?.Slot is not { Item: { } item } entry)
		{
			return;
		}

		if (_reading != null)
		{
			if (action == Accept && IsTarget(entry))
			{
				InventoryItemSlot source = _reading;
				EndTargeting();
				Use(source, entry);
			}
			return;
		}

		int quickSlot = Array.IndexOf(QuickActions, action);
		if (quickSlot >= 0)
		{
			Player.QuickItemController.ToggleAssignment(quickSlot, item as ConsumableItem);
		}
		else if (action != Accept)
		{
			InvokeCommon(action, entry);
		}
		else if (item is ConsumableItem or SpellCrystal)
		{
			Use(entry);
		}
		else
		{
			ToggleEquip(entry);
		}
	}

	public override bool Cancel()
	{
		if (_reading == null)
		{
			return false;
		}

		EndTargeting();
		return true;
	}

	private void Use(InventoryItemSlot entry, InventoryItemSlot target = null)
	{
		if (target == null && entry.Item is ITargetingItem { RequiresTarget: true })
		{
			ChooseTarget(entry);
			return;
		}

		PlayerInventoryController controller = Player.InventoryController;
		ItemOperationResult result = controller.TryUse(entry, target);
		Report(result);
		// Drinking takes a moment the paused game cannot play: back to the world, where the hero does it.
		if (result.Success && controller.IsItemUseChannelActive)
		{
			EmitSignalCloseRequested();
		}
	}

	/// <summary>Whether the item being used can act on <paramref name="slot"/>.</summary>
	private bool IsTarget(InventoryItemSlot slot) =>
		slot != _reading && ((ITargetingItem)_reading.Item).IsValidTarget(Player, slot);

	/// <summary>Has the player pick what a targeting item acts on.</summary>
	private void ChooseTarget(InventoryItemSlot source)
	{
		_reading = source;
		var item = (ITargetingItem)source.Item;
		if (!Player.Inventory.Items.Any(IsTarget))
		{
			_reading = null;
			EmitSignalNotified(item.NoTargetMessage, false);
			return;
		}

		// Reading far enough to pick a target reveals a scroll itself, even if the player then backs out.
		Player.InventoryController.BeginTargeting(source.Item);
		EmitSignalNotified(item.TargetPrompt, true);
		ApplyTargeting();
		Grid.GetChildren().OfType<ItemSlotPanel>().FirstOrDefault(panel => panel.Slot != null && IsTarget(panel.Slot))?.FocusSlot();
		EmitSignalPromptsChanged();
	}

	/// <summary>Leaves the choice of a target, made or not.</summary>
	private void EndTargeting()
	{
		_reading = null;
		EmitSignalNotified("", false);
		ApplyTargeting();
		EmitSignalPromptsChanged();
	}

	/// <summary>While an item asks for its target, dims and disables what it cannot act on.</summary>
	private void ApplyTargeting()
	{
		foreach (ItemSlotPanel panel in Grid.GetChildren().OfType<ItemSlotPanel>())
		{
			panel.SetTargetingState(_reading == null || panel.Slot == null ? SlotTargetingState.None
				: IsTarget(panel.Slot) ? SlotTargetingState.Eligible : SlotTargetingState.Ineligible);
		}
	}

	protected override void Select(ItemSlotPanel panel)
	{
		base.Select(panel);
		Describe();
		EmitSignalPromptsChanged();
	}

	private void Refresh()
	{
		if (Player == null)
		{
			return;
		}

		ShowPack();
		ApplyTargeting();
		KeepSelection();
		Describe();
		EmitSignalPromptsChanged();
	}
}