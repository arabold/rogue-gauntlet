using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// One tab of the <see cref="RunMenu"/>. Shortcuts, inline buttons and popup choices
/// use the same <see cref="Prompts"/> and reach the same <see cref="Invoke"/> method.
/// What every tab of items shares lives here: following the pack, the grid of slots, wearing, changing hands, dropping.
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
		panel.FocusOnHover = FocusOnHover;
		panel.ItemHighlighted += Select;
		// A click reaches the slot before the pointer's focus is certain to have settled on it.
		panel.ItemSelected += Choose;
	}

	protected virtual bool FocusOnHover => true;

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

	/// <summary>Whether either hand can hold <paramref name="item"/>, so the player has to say which.</summary>
	protected static bool GoesInEitherHand(EquipableItem item) =>
		Inventory.Fits(item, EquipmentSlot.WeaponHand) && Inventory.Fits(item, EquipmentSlot.ShieldHand);

	/// <summary>
	/// What wearing offers for <paramref name="entry"/>: Equip, or Unequip once it is worn. What either hand can hold
	/// names the hands instead and always offers the other one, so a worn weapon can change hands without coming off.
	/// A load
	/// offers loading instead (<see cref="LoadPrompts"/>).
	/// </summary>
	protected IEnumerable<MenuPrompt> WearPrompts(InventoryItemSlot entry)
	{
		if (IsLoad(entry.Item))
		{
			foreach (MenuPrompt prompt in LoadPrompts(entry)) yield return prompt;
			yield break;
		}
		if (entry.Item is not EquipableItem item) yield break;
		bool eitherHand = GoesInEitherHand(item);
		yield return new MenuPrompt(Player.Inventory.IsEquipped(entry) ? "Unequip" : !eitherHand ? "Equip" : "Main Hand", Accept);
		if (eitherHand)
		{
			yield return new MenuPrompt(OtherHand(entry) == EquipmentSlot.WeaponHand ? "Main Hand" : "Off Hand", Alternate);
		}
	}

	/// <summary>Whether <paramref name="item"/> feeds a weapon's special rather than being worn: bolts and crystals.</summary>
	protected static bool IsLoad(Item item) => item is CrossbowBolt or SpellCrystal;

	/// <summary>
	/// What loading offers for <paramref name="entry"/>: Load for a bolt stack that is not the loaded one, Socket for a
	/// crystal. When both hands hold a wand that takes the crystal, the hands are named instead, as for gear either hand
	/// holds.
	/// </summary>
	private IEnumerable<MenuPrompt> LoadPrompts(InventoryItemSlot entry)
	{
		if (entry.Item is CrossbowBolt)
		{
			if (!ReferenceEquals(entry, Player.Inventory.LoadedBolts)) yield return new MenuPrompt("Load", Accept);
		}
		else if (Player.Inventory.HandsTaking(entry.Item).Count() > 1)
		{
			yield return new MenuPrompt("Main Hand", Accept);
			yield return new MenuPrompt("Off Hand", Alternate);
		}
		else
		{
			yield return new MenuPrompt("Socket", Accept);
		}
	}

	/// <summary>Only what is in the pack drops, not a crystal in its wand; worn things come off first, and quest items stay.</summary>
	protected bool CanDrop(InventoryItemSlot entry) =>
		Player.Inventory.Items.Contains(entry) && !Player.Inventory.IsEquipped(entry) && !entry.Item.IsQuestItem;

	/// <summary>Does what every tab of items offers alike: the other hand, for gear and crystals, and drop. False for any other action.</summary>
	protected bool InvokeCommon(StringName action, InventoryItemSlot entry)
	{
		if (action == Alternate && entry.Item is EquipableItem item && GoesInEitherHand(item))
		{
			Report(Player.InventoryController.TryEquip(entry, OtherHand(entry)));
		}
		else if (action == Alternate && IsLoad(entry.Item))
		{
			Report(Player.InventoryController.TryLoad(entry, EquipmentSlot.ShieldHand));
		}
		else if (action == Drop && CanDrop(entry))
		{
			Report(Player.InventoryController.TryDrop(entry, entry.Quantity));
		}
		else
		{
			return false;
		}
		return true;
	}

	/// <summary>The hand the alternate action puts a hand item in: the off hand, or the main hand for what the off hand holds.</summary>
	private EquipmentSlot OtherHand(InventoryItemSlot entry) =>
		Player.Inventory.EquippedItems[EquipmentSlot.ShieldHand] == entry ? EquipmentSlot.WeaponHand : EquipmentSlot.ShieldHand;

	/// <summary>Tells the player why an item operation did not happen.</summary>
	protected void Report(ItemOperationResult? result)
	{
		if (result?.Success != true)
		{
			EmitSignalNotified(Player?.InventoryController.LastOperationMessage ?? "", false);
		}
	}

	/// <summary>
	/// Wears <paramref name="entry"/>, or takes it off when it is worn; loads bolts or sockets a crystal. A hand item or a
	/// crystal goes to <paramref name="preferred"/> when it fits there, else to the main hand when it can, else wherever it
	/// belongs.
	/// </summary>
	protected void ToggleEquip(InventoryItemSlot entry, EquipmentSlot? preferred = null)
	{
		if (IsLoad(entry?.Item))
		{
			Report(Player.InventoryController.TryLoad(entry, preferred));
			return;
		}
		if (entry?.Item is not EquipableItem item)
		{
			return;
		}

		if (Player.Inventory.IsEquipped(entry))
		{
			Report(Player.InventoryController.TryUnequip(entry));
			return;
		}

		EquipmentSlot? target = preferred is { } slot && Inventory.Fits(item, slot) ? slot
			: Inventory.Fits(item, EquipmentSlot.WeaponHand) ? EquipmentSlot.WeaponHand : null;
		Report(Player.InventoryController.TryEquip(entry, target));
	}
}