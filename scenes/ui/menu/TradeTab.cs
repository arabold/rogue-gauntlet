using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// A run-menu tab of a keeper's trade: the items on one side of the counter, and the selected one in the Inventory's item
/// box with its price on the button. Selecting an item quotes it; its button confirms that quote, and the shop refuses the
/// trade if the price changed in between, so the hero never pays a price they did not see. The menu opens these tabs only
/// for a keeper (<see cref="RunMenu.OpenTrade"/>), which sets <see cref="Shop"/> first.
/// </summary>
public abstract partial class TradeTab : RunMenuTab
{
	[Export] public ItemListView List { get; set; }
	[Export] public ItemCard Card { get; set; }

	/// <summary>The keeper whose shelf the tab trades with, for as long as the menu is open on the trade.</summary>
	public ShopComponent Shop { get; set; }

	/// <summary>The niche the tab's prompts are about, and what it held when it was selected.</summary>
	private GearSlotPanel _selected;
	private InventoryItemSlot _entry;
	/// <summary>
	/// The selected item is gone and another slid into its place: the keys rest for one press, so a player pressing on does
	/// not trade what they never looked at.
	/// </summary>
	private bool _resting;

	/// <summary>The quotes on the buttons: one unit, and the whole stack where there is one.</summary>
	private ShopQuote _one, _stack;

	public override void _Ready()
	{
		List.SlotHighlighted += Select;
		List.SlotChosen += Choose;
		Card.ActionPressed += OnCardPressed;
		Resized += Arrange;
		Arrange();
	}

	private void Arrange()
	{
		if (Size.X > 0 && Size.Y > 0) new ItemPageLayout(Room).Place(List, Card, Size);
	}

	/// <summary>"Buy" or "Sell": the verb on the tab's buttons.</summary>
	protected abstract string Verb { get; }
	protected abstract string Title { get; }
	/// <summary>Fills the list and its count.</summary>
	protected abstract void Fill();
	/// <summary>The quotes for one of <paramref name="entry"/> and for all of it; no second one where it goes as a whole.</summary>
	protected abstract (ShopQuote One, ShopQuote Stack) Quote(InventoryItemSlot entry);
	/// <summary>Trades <paramref name="entry"/> at the <paramref name="displayed"/> quote; empty on success, else why not.</summary>
	protected abstract string Commit(InventoryItemSlot entry, ShopQuote displayed);

	public override IEnumerable<MenuPrompt> Prompts
	{
		get
		{
			foreach (CardAction offer in Offers().Where(offer => offer.Enabled)) yield return new MenuPrompt(offer.Label, offer.Action);
			if (_selected?.Slot != null) yield return Card.EyePrompt;
		}
	}

	/// <summary>The priced buttons for the selected item, or a single dark one that says why it cannot be traded.</summary>
	private IEnumerable<CardAction> Offers()
	{
		if (_selected?.Slot == null) yield break;
		if (!_one.IsAvailable)
		{
			yield return new(_one.Describe(), Accept, false);
			yield break;
		}
		string quantity = _stack.IsAvailable ? " 1" : _one.Quantity > 1 ? $" {_one.Quantity}" : "";
		yield return new($"{Verb}{quantity} · {_one.Gold} gold", Accept);
		if (_stack.IsAvailable) yield return new($"{Verb} {_stack.Quantity} · {_stack.Gold} gold", Alternate);
	}

	public override void Open(Player player)
	{
		base.Open(player);
		// Gold decides what the hero can afford, and every trade changes the pack. In the middle of a trade neither is
		// final, and the pack reports once they are.
		Watch(player.Inventory, Refresh);
		Watch(player.Stats, () => { if (!Player.Inventory.IsUpdating) Refresh(); });
		Refresh();
	}

	public override void Close()
	{
		_one = _stack = default;
		_selected = null;
		_entry = null;
		_resting = false;
		Card.ShowItem(null, null);
		base.Close();
	}

	/// <summary>The first item that can be traded, else the first one.</summary>
	public override void FocusDefault()
	{
		GetViewport().GuiReleaseFocus();
		List.Reset();
		List.Panels.Where(panel => panel.Slot != null).OrderBy(panel => panel.Dimmed).FirstOrDefault()?.FocusSlot();
	}

	/// <summary>A press on a button is meant for what it says, so it does not wait out the rest of the keys.</summary>
	private void OnCardPressed(StringName action)
	{
		_resting = false;
		Invoke(action);
	}

	/// <summary>Confirms the quote the pressed button showed.</summary>
	public override void Invoke(StringName action)
	{
		if (Player == null || _selected?.Slot is not { } entry || Card.TakesEye(action)) return;
		if (_resting)
		{
			_resting = false;
			Describe();
			return;
		}
		ShopQuote displayed = action == Accept ? _one : action == Alternate ? _stack : default;
		if (!displayed.IsAvailable) return;

		// A trade that went through redraws through the pack and gold it changed; a refused one needs a fresh quote.
		string refusal = Commit(entry, displayed);
		if (refusal.Length == 0) return;
		EmitSignalNotified(refusal, false);
		Refresh();
	}

	public override void OnInputDeviceChanged() => Describe();

	/// <summary>A click on a niche, or the accept key where nothing can be done with its item; an empty niche of the pack is no selection.</summary>
	private void Choose(ItemSlotPanel panel)
	{
		if (panel.Slot != null && (panel != _selected || _resting)) Select(panel);
	}

	private void Select(ItemSlotPanel panel)
	{
		if (Player == null) return;
		_resting = false;
		Track((GearSlotPanel)panel);
		Describe();
	}

	/// <summary>Makes <paramref name="panel"/> the selection without describing it.</summary>
	private void Track(GearSlotPanel panel)
	{
		_selected = panel;
		_entry = panel?.Slot;
	}

	/// <summary>
	/// When the selected item left its niche (sold, or a pack bought off the shelf), what slid into its place is selected and
	/// the keys rest; with nothing there, the last item of the list.
	/// </summary>
	private void KeepSelection()
	{
		if (_selected == null) return;
		bool stands = _selected.GetParent() != null;
		if (stands && _selected.Slot == _entry) return;
		Track(stands && _selected.Slot != null ? _selected : List.Panels.LastOrDefault(panel => panel.Slot != null));
		if (_selected == null) GetViewport().GuiReleaseFocus();
		else _selected.FocusSlot();
		_resting = _selected != null;
	}

	private void Describe()
	{
		if (Player == null) return;
		InventoryItemSlot entry = _selected?.Slot;
		(_one, _stack) = entry != null ? Quote(entry) : default;
		Card.ShowItem(entry?.Item, Player);
		Card.ShowActions([.. Offers()], [], !_resting);
		EmitSignalPromptsChanged();
	}

	private void Refresh()
	{
		if (Player == null || Shop == null) return;
		Fill();
		List.Title.Text = Title;
		KeepSelection();
		Describe();
	}
}