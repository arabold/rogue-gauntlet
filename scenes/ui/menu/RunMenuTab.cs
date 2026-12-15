using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// One tab of the <see cref="RunMenu"/>. Shortcuts, inline buttons and popup choices
/// use the same <see cref="Prompts"/> and reach the same <see cref="Invoke"/> method.
/// What every tab of items shares lives here: following the pack and the grid of slots.
/// </summary>
public abstract partial class RunMenuTab : Control
{
	/// <summary>The selection changed what the tab offers; the menu refreshes its inline buttons.</summary>
	[Signal] public delegate void PromptsChangedEventHandler();
	/// <summary>A line for the menu's banner. Held lines stay until an empty one clears them; others fade on their own.</summary>
	[Signal] public delegate void NotifiedEventHandler(string message, bool held);
	/// <summary>The tab is done with the menu, e.g. Resume, or a potion the hero now drinks in the world.</summary>
	[Signal] public delegate void CloseRequestedEventHandler();

	/// <summary>The slot a tab of items fills its grids with.</summary>
	[Export] public PackedScene SlotScene { get; set; }

	protected static readonly StringName Accept = "ui_accept", Alternate = "menu_alternate", Drop = "menu_drop";

	protected Player Player { get; private set; }
	/// <summary>The slot the tab's prompts are about: the one last pointed at or moved onto.</summary>
	protected ItemSlotPanel Selected { get; set; }
	public virtual IEnumerable<MenuPrompt> Prompts => [];

	private readonly List<Action> _unwatch = [];

	public virtual void Open(Player player)
	{
		Player = player;
		Selected = null;
	}

	public virtual void Close()
	{
		foreach (Action unwatch in _unwatch)
		{
			unwatch();
		}
		_unwatch.Clear();
		Player = null;
	}

	/// <summary>Puts the focus where the tab starts.</summary>
	public abstract void FocusDefault();
	public virtual void Invoke(StringName action) { }
	/// <summary>Backs out of whatever the tab is in the middle of. False when there was nothing, so the menu closes.</summary>
	public virtual bool Cancel() => false;

	/// <summary>
	/// Runs <paramref name="refresh"/> whenever <paramref name="observed"/> changes, until the tab closes. The pack
	/// reports a swap once it is whole, so the tab never draws half of one.
	/// </summary>
	protected void Watch(Resource observed, Action refresh) =>
		_unwatch.Add(this.SubscribeUntilExit(observed, resource => resource.Changed += refresh, resource => resource.Changed -= refresh));

	/// <summary>
	/// Wires a slot into the tab: pointing at it or moving the focus onto it selects it, and the accept key or a click
	/// chooses it.
	/// </summary>
	protected void Connect(ItemSlotPanel panel)
	{
		panel.ItemHighlighted += Select;
		// A click reaches the slot before the pointer's focus is certain to have settled on it.
		panel.ItemSelected += Choose;
	}

	// A pointer selects an item. Only an explicit action can commit a trade.
	protected virtual void Choose(ItemSlotPanel panel) => Select(panel);

	protected virtual void Select(ItemSlotPanel panel) => Selected = panel;

	/// <summary>
	/// Gives <paramref name="grid"/> exactly <paramref name="count"/> slots. The slots stay and take their items in
	/// order, so the selection keeps its place when the list changes. True if the selected slot was among those
	/// removed; the selection is then cleared.
	/// </summary>
	protected bool SyncSlots(GridContainer grid, int count)
	{
		bool lostSelection = false;
		for (int i = grid.GetChildCount() - 1; i >= count; i--)
		{
			Node extra = grid.GetChild(i);
			lostSelection |= extra == Selected;
			grid.RemoveChild(extra);
			extra.QueueFree();
		}
		while (grid.GetChildCount() < count)
		{
			var panel = SlotScene.Instantiate<ItemSlotPanel>();
			grid.AddChild(panel);
			Connect(panel);
		}

		if (lostSelection)
		{
			Selected = null;
		}
		return lostSelection;
	}

	/// <summary>Writes <paramref name="item"/>'s name as the player knows it, in its quality's color; nothing for no item.</summary>
	protected static void ShowName(Label label, Item item)
	{
		label.Text = item != null ? ItemIdentity.ResolveDisplayName(item) : "";
		label.SelfModulate = GamePalette.Quality(item);
		label.GetAncestorOrNull<AutoScrollViewport>()?.ResetScroll();
	}
}