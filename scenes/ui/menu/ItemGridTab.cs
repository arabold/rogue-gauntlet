using Godot;
using System.Collections.Generic;

/// <summary>
/// A run-menu tab of items: the list of niches on the left (<see cref="ItemListView"/>), the selected item large on the
/// right with its actions (<see cref="ItemInspector"/>). Inventory and a trade's Buy and Sell tabs share it.
/// </summary>
public abstract partial class ItemGridTab : RunMenuTab
{
	[Export] public ItemListView List { get; set; }
	[Export] public ItemInspector Inspector { get; set; }

	/// <summary>The niche the tab's prompts are about: the one last moved onto or chosen.</summary>
	protected ItemSlotPanel Selected { get; private set; }
	/// <summary>The entry the selection was made on, to tell when it left its niche.</summary>
	private InventoryItemSlot _selectedEntry;

	public override void _Ready()
	{
		List.SlotHighlighted += Select;
		List.SlotChosen += Choose;
		Inspector.ActionPressed += action =>
		{
			if (HasCancelAction && action == KeyBinding.BackAction) Cancel();
			else Invoke(action);
		};
	}

	public override void Open(Player player)
	{
		base.Open(player);
		Track(null);
	}

	public override void Close()
	{
		List.Reset();
		// The large preview renders live while it shows something; nobody is looking now.
		Inspector.ShowItem(null, null);
		base.Close();
	}

	public override void FocusDefault()
	{
		List.Reset();
		if (List.Grid.GetChildCount() > 0 && List.Panel(0).Slot != null)
		{
			List.Panel(0).FocusSlot();
		}
	}

	/// <summary>The tab's prompts as the inspector's buttons, with Cancel while the tab is in the middle of something.</summary>
	public override void ShowPrompts(IReadOnlyList<MenuPrompt> prompts) =>
		Inspector.ShowActions(HasCancelAction ? [.. prompts, new MenuPrompt("Cancel", KeyBinding.BackAction)] : prompts);

	/// <summary>Whether the tab offers Cancel: it is in the middle of something <see cref="RunMenuTab.Cancel"/> backs out of.</summary>
	protected virtual bool HasCancelAction => false;

	/// <summary>A niche was chosen by a click or the accept key; by default that only selects it.</summary>
	protected virtual void Choose(ItemSlotPanel panel) => Select(panel);

	protected virtual void Select(ItemSlotPanel panel) => Track(panel);

	/// <summary>Makes <paramref name="panel"/> the selection without describing it; the caller redraws.</summary>
	private void Track(ItemSlotPanel panel)
	{
		Selected = panel;
		_selectedEntry = panel?.Slot;
	}

	/// <summary>
	/// Gives the list exactly <paramref name="count"/> niches; a selection among those removed is cleared, and the focus
	/// it held (a bought pack leaving the shelf) goes to the last niche left.
	/// </summary>
	protected void SyncSlots(int count)
	{
		List.SyncSlots(count);
		if (Selected == null || Selected.GetParent() != null) return;
		Track(null);
		if (count > 0 && GetViewport().GuiGetFocusOwner() == null) List.Panel(count - 1).FocusSlot();
	}

	/// <summary>Shows the pack in the list: one niche per place in it, worn items lit and gear the hero cannot wear marked; an empty niche cannot be selected.</summary>
	protected void ShowPack()
	{
		Inventory inventory = Player.Inventory;
		int niches = Mathf.Max(inventory.Capacity, inventory.Items.Count);
		SyncSlots(niches);
		for (int i = 0; i < niches; i++)
		{
			InventoryItemSlot entry = i < inventory.Items.Count ? inventory.Items[i] : null;
			ItemSlotPanel panel = List.Panel(i);
			panel.SetItem(entry, entry != null && (inventory.IsEquipped(entry) || entry == inventory.LoadedBolts), Player);
			panel.Selectable = entry != null;
		}
		List.CountLabel.Text = $"{inventory.Items.Count} / {inventory.Capacity}";
	}

	/// <summary>
	/// The selected item left its niche (used up, sold, dropped). The item that slid into the niche keeps the focus
	/// there but not the selection, so the next accept only selects it and a further one acts on it. With none left to
	/// slide in, the focus goes back to the last filled niche.
	/// </summary>
	protected void KeepSelection()
	{
		if (Selected == null || Selected.Slot == _selectedEntry)
		{
			return;
		}

		ItemSlotPanel emptied = Selected.Slot == null ? Selected : null;
		Track(null);
		if (emptied == null)
		{
			return;
		}
		for (int i = List.Grid.GetChildCount() - 1; i >= 0; i--)
		{
			if (List.Panel(i).Slot != null)
			{
				List.Panel(i).FocusSlot();
				return;
			}
		}
	}

	/// <summary>Shows the selected item in the inspector; the caller redraws after every change of the selection.</summary>
	protected virtual void Describe() => Inspector.ShowItem(Selected?.Slot, Player);
}