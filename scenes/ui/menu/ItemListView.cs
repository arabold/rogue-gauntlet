using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The left half of a run-menu tab of items: a heading with the list's title and count over a scrolling grid of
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

	private int _finger = -1;
	private float _touchStart;
	private int _scrollStart;
	/// <summary>Whether the finger on the list has moved it: its release is a swipe's end, not a choice.</summary>
	private bool _dragged;

	public IEnumerable<ItemSlotPanel> Panels => Grid.GetChildren().OfType<ItemSlotPanel>();

	public ItemSlotPanel Panel(int index) => Grid.GetChild<ItemSlotPanel>(index);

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
			var panel = SlotScene.Instantiate<ItemSlotPanel>();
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