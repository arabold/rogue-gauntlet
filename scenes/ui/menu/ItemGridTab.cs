using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// A run-menu tab of items: a grid of niches on the left, the selected item large on the right with its name, stack
/// count and details. Inventory and a trade's Buy and Sell tabs share it.
/// </summary>
public abstract partial class ItemGridTab : RunMenuTab
{
	[Export] public GridContainer Grid { get; set; }
	[Export] public Label CountLabel { get; set; }

	[ExportGroup("Selected item")]
	[Export] public Preview ItemPreview { get; set; }
	[Export] public Label NameLabel { get; set; }
	[Export] public Label QuantityLabel { get; set; }
	[Export] public ItemDetailsView Details { get; set; }

	[Export] public Container Actions { get; set; }
	[Export] public ScrollContainer PackScroll { get; set; }

	public override void _Ready()
	{
		foreach (Button button in Actions.GetChildren().OfType<Button>())
		{
			button.Pressed += () => _buttons[button]();
		}
	}

	private int _finger = -1;
	private float _touchStart;
	private int _scrollStart;
	protected bool Dragged { get; private set; }

	/// <summary>Track pack swipes before the focused item's button can consume the drag.
	/// Use the original scroll position so the distance follows the finger even on a scaled canvas.</summary>
	public override void _Input(InputEvent input)
	{
		if (Player == null) return;
		switch (input)
		{
			case InputEventScreenTouch { Pressed: true } touch when _finger < 0:
				Dragged = false;
				if (PackScroll.GetGlobalRect().HasPoint(touch.Position))
				{
					_finger = touch.Index;
					_touchStart = touch.Position.Y;
					_scrollStart = PackScroll.ScrollVertical;
				}
				break;
			case InputEventScreenDrag drag when drag.Index == _finger:
				float distance = (_touchStart - drag.Position.Y) / Scale.Y;
				if (!Dragged && Mathf.Abs(distance) < PackScroll.ScrollDeadzone) return;
				Dragged = true;
				PackScroll.ScrollVertical = _scrollStart + Mathf.RoundToInt(distance);
				GetViewport().SetInputAsHandled();
				break;
			case InputEventScreenTouch touch when touch.Index == _finger:
				_finger = -1;
				break;
			case InputEventMouseButton { Pressed: true }:
			case InputEventJoypadButton { Pressed: true }:
				Dragged = false;
				break;
		}

		if (Selected != null && (input is InputEventKey or InputEventJoypadButton) && input.IsActionPressed(Accept))
		{
			// Handle accept before the slot button turns it into an indistinguishable click.
			GetViewport().SetInputAsHandled();
			Invoke(Accept);
		}
	}

	/// <summary>Keep the action targets stable even when moving between items with different verbs.</summary>
	public void ShowActions(IEnumerable<MenuPrompt> prompts)
	{
		int index = 0;
		foreach (MenuPrompt prompt in prompts)
		{
			if (prompt.Actions.Length != 1) continue; // The quick row itself assigns these.
			StringName action = prompt.Actions[0];
			AddButton(prompt.Label, action, () => Invoke(action));
		}
		if (HasCancelAction) AddButton("Cancel", KeyBinding.GamepadActive ? "ui_cancel" : "pause", () => Cancel());
		while (index < Actions.GetChildCount()) Actions.GetChild<Button>(index++).Hide();

		void AddButton(string label, StringName action, Action run)
		{
			var button = Actions.GetChild<ShortcutButton>(index++);
			button.ShowShortcut(action);
			button.Text = label;
			button.Show();
			_buttons[button] = run;
		}
	}

	protected virtual bool HasCancelAction => false;

	private readonly Dictionary<Button, Action> _buttons = [];

	public override void Close()
	{
		_finger = -1;
		Dragged = false;
		// The large preview renders live while it shows something; nobody is looking now.
		ItemPreview.Animated = false;
		ItemPreview.ShowItem(null);
		base.Close();
	}

	public override void FocusDefault()
	{
		PackScroll.ScrollVertical = 0;
		if (Grid.GetChildCount() > 0 && Grid.GetChild<ItemSlotPanel>(0).Slot != null)
		{
			Grid.GetChild<ItemSlotPanel>(0).FocusSlot();
		}
	}

	/// <summary>Shows the pack in the grid: one niche per place in it, worn items lit; an empty niche cannot be selected.</summary>
	protected void ShowPack()
	{
		Inventory inventory = Player.Inventory;
		int niches = Mathf.Max(inventory.Capacity, inventory.Items.Count);
		SyncSlots(Grid, niches);
		for (int i = 0; i < niches; i++)
		{
			InventoryItemSlot entry = i < inventory.Items.Count ? inventory.Items[i] : null;
			var panel = Grid.GetChild<ItemSlotPanel>(i);
			panel.SetItem(entry, entry != null && (inventory.IsEquipped(entry) || entry == inventory.LoadedBolts));
			panel.Selectable = entry != null;
		}
		CountLabel.Text = $"{inventory.Items.Count} / {inventory.Capacity}";
	}

	/// <summary>The selected niche emptied (its item was the last in the grid's order): falls back to the last filled one.</summary>
	protected void KeepSelection()
	{
		if (Selected is not { Slot: null })
		{
			return;
		}

		Selected = null;
		for (int i = Grid.GetChildCount() - 1; i >= 0; i--)
		{
			var panel = Grid.GetChild<ItemSlotPanel>(i);
			if (panel.Slot != null)
			{
				panel.FocusSlot();
				return;
			}
		}
	}

	/// <summary>Shows the selected item large: its model, its name in its quality's color, its stack count and details.</summary>
	protected virtual void Describe()
	{
		InventoryItemSlot entry = Selected?.Slot;
		Item item = entry?.Item;
		ItemPreview.ShowItem(item);
		ItemPreview.Animated = item != null;
		ShowName(NameLabel, item);
		QuantityLabel.Text = entry is { Quantity: > 1 } ? $"×{entry.Quantity}" : "";
		Details.SetItem(item, Player);
	}
}