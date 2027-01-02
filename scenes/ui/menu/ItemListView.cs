using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The items of a run-menu tab: a heading with the list's title and count over a scrolling grid of
/// niches. It keeps as many niches as it is told, reports which one the player moves onto or chooses, and scrolls by
/// swipe as well as by focus.
/// </summary>
public partial class ItemListView : VBoxContainer
{
	/// <summary>A niche took the focus, by keys or a click: its item is the one to describe.</summary>
	[Signal] public delegate void SlotHighlightedEventHandler(ItemSlotPanel panel);
	/// <summary>A niche was chosen, by the accept key on it or a click, and not at the end of a swipe.</summary>
	[Signal] public delegate void SlotChosenEventHandler(ItemSlotPanel panel);

	[Export] public Label Title { get; set; }
	[Export] public Label CountLabel { get; set; }
	[Export] public ScrollContainer Scroll { get; set; }
	[Export] public GridContainer Grid { get; set; }
	/// <summary>The niche the grid is filled with.</summary>
	[Export] public PackedScene SlotScene { get; set; }

	/// <summary>Around the grid, so the outline of a niche at its edge is not cut off.</summary>
	public int Padding => Grid.GetParent<MarginContainer>().GetThemeConstant("margin_left");
	private int SlotGap => Grid.GetThemeConstant("h_separation");

	private int _finger = -1;
	private float _touchStart;
	private int _scrollStart;
	/// <summary>Whether the finger on the list has moved it: its release is a swipe's end, not a choice.</summary>
	private bool _dragged;

	public IEnumerable<GearSlotPanel> Panels => Grid.GetChildren().OfType<GearSlotPanel>();

	public GearSlotPanel Panel(int index) => Grid.GetChild<GearSlotPanel>(index);

	/// <summary>Side of each niche.</summary>
	public float SlotSize
	{
		get;
		set
		{
			field = value;
			foreach (GearSlotPanel panel in Panels) panel.CustomMinimumSize = Vector2.One * value;
		}
	} = 136;

	/// <summary>The width of a full row with the padding around it.</summary>
	public float ContentWidth => SlotSize * Grid.Columns + SlotGap * (Grid.Columns - 1) + Padding * 2;
	/// <summary>How many rows the list is scrolled down.</summary>
	public float ScrolledRows => Scroll.ScrollVertical / (SlotSize + SlotGap);

	/// <summary>
	/// Shows what <paramref name="player"/> carries and does not wear, and the places left; <paramref name="elsewhere"/> is
	/// an entry the page shows somewhere else. Worn gear keeps its place in the backpack, so it leaves no empty niche behind.
	/// </summary>
	public void ShowPack(Player player, InventoryItemSlot elsewhere = null)
	{
		Inventory inventory = player.Inventory;
		InventoryItemSlot[] carried = [.. inventory.Items.Where(entry => entry != elsewhere && !inventory.IsEquipped(entry))];
		int free = Mathf.Max(0, inventory.Capacity - inventory.Items.Count);
		SyncSlots(carried.Length + free);
		for (int i = 0; i < carried.Length + free; i++)
		{
			InventoryItemSlot entry = i < carried.Length ? carried[i] : null;
			GearSlotPanel panel = Panel(i);
			panel.SetItem(entry, entry != null && entry == inventory.LoadedBolts, player);
			panel.Selectable = entry != null;
		}
		CountLabel.Text = free > 0 ? $"{free} free" : "Full";
	}

	/// <summary>
	/// Gives the grid exactly <paramref name="count"/> niches. The niches stay and take their items in order, so a
	/// focused one keeps its place when the list changes.
	/// </summary>
	public void SyncSlots(int count)
	{
		for (int i = Grid.GetChildCount() - 1; i >= count; i--)
		{
			Node extra = Grid.GetChild(i);
			Grid.RemoveChild(extra);
			extra.QueueFree();
		}
		while (Grid.GetChildCount() < count)
		{
			var panel = SlotScene.Instantiate<GearSlotPanel>();
			panel.CustomMinimumSize = Vector2.One * SlotSize;
			Grid.AddChild(panel);
			panel.ItemHighlighted += EmitSignalSlotHighlighted;
			panel.ItemSelected += chosen => { if (!_dragged) EmitSignalSlotChosen(chosen); };
		}
	}

	/// <summary>Back to the top, with no swipe in progress: the list as it opens.</summary>
	public void Reset()
	{
		_finger = -1;
		_dragged = false;
		Scroll.ScrollVertical = 0;
	}

	/// <summary>
	/// Follows a finger on the list before the niche under it can take the drag as a press. The distance is measured from
	/// where the swipe started, in the list's own pixels, so it follows the finger on a scaled page too.
	/// </summary>
	public override void _Input(InputEvent input)
	{
		if (!IsVisibleInTree()) return;
		switch (input)
		{
			case InputEventScreenTouch { Pressed: true } touch when _finger < 0:
				_dragged = false;
				if (Scroll.GetGlobalRect().HasPoint(touch.Position))
				{
					_finger = touch.Index;
					_touchStart = touch.Position.Y;
					_scrollStart = Scroll.ScrollVertical;
				}
				break;
			case InputEventScreenDrag drag when drag.Index == _finger:
				float distance = (_touchStart - drag.Position.Y) / GetGlobalTransform().Scale.Y;
				if (!_dragged && Mathf.Abs(distance) < Scroll.ScrollDeadzone) return;
				_dragged = true;
				Scroll.ScrollVertical = _scrollStart + Mathf.RoundToInt(distance);
				GetViewport().SetInputAsHandled();
				break;
			case InputEventScreenTouch touch when touch.Index == _finger:
				_finger = -1;
				break;
			case InputEventMouseButton { Pressed: true }:
			case InputEventJoypadButton { Pressed: true }:
				_dragged = false;
				break;
		}
	}
}