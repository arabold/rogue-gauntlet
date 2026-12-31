using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The run menu's Inventory: what the hero wears, around the hero; the pack beside it; and the selected item in a box
/// with a button for each thing that can be done with it. The niche with the focus is the selection, and the selection
/// follows its item: gear put on is selected where it is worn, gear taken off where it lands in the pack.
/// </summary>
public partial class InventoryTab : RunMenuTab
{
	[Export] public HeroFigure Hero { get; set; }
	/// <summary>The carved niche the hero stands in.</summary>
	[Export] public Control Niche { get; set; }
	[Export] public ItemListView List { get; set; }
	[Export] public ItemCard Card { get; set; }
	/// <summary>Asks before a scroll that is already being read is given up.</summary>
	[Export] public ConfirmDialog Confirmation { get; set; }

	[ExportGroup("Worn")]
	[Export] public GearSlotPanel HeadSlot { get; set; }
	[Export] public GearSlotPanel NeckSlot { get; set; }
	[Export] public GearSlotPanel ChestSlot { get; set; }
	[Export] public GearSlotPanel MainHandSlot { get; set; }
	[Export] public GearSlotPanel OffHandSlot { get; set; }
	[Export] public GearSlotPanel RightRingSlot { get; set; }
	[Export] public GearSlotPanel LeftRingSlot { get; set; }
	/// <summary>The crystal in the wielded wand or the bolts in the crossbow; there only while one of them is wielded.</summary>
	[Export] public GearSlotPanel LoadSlot { get; set; }

	private static readonly StringName[] QuickActions = ["quick_item_1", "quick_item_2", "quick_item_3", "quick_item_4"];
	private static readonly StringName Destroy = "menu_destroy", Inspect = "menu_inspect";
	private const string NothingSuitable = "Nothing suitable. The scroll stays rolled up.";

	/// <summary>
	/// Something the player can do with the selected item, by the words on its button. One that is not
	/// <paramref name="Enabled"/> stays in sight, so the player knows it is there. <paramref name="Slot"/> is the niche
	/// the item would go to, and <paramref name="Quiet"/> ones get rid of it.
	/// </summary>
	private readonly record struct Act(string Label, StringName Action, Action Perform, bool Enabled = true, GearSlotPanel Slot = null, bool Quiet = false);

	private Dictionary<EquipmentSlot, GearSlotPanel> _worn;
	/// <summary>The selected niche, and what it held when it was selected.</summary>
	private ItemSlotPanel _selected;
	private InventoryItemSlot _entry;
	private Act[] _acts = [];
	/// <summary>
	/// The selected item is gone and another slid into its place: the accept key rests for one press, so a player pressing
	/// on does not use what they never looked at.
	/// </summary>
	private bool _resting;
	/// <summary>The scroll waiting for the player to choose what it acts on; null outside such a choice.</summary>
	private InventoryItemSlot _reading;
	private PlayerInventoryController.CleanseConsent? _pendingCleanse;
	/// <summary>Whether Destroy was pressed once and asks to be pressed again.</summary>
	private bool _destroying;
	/// <summary>What was selected when the pointer went down: the pointer moves the focus on press, before the niche
	/// reports the click on release.</summary>
	private ItemSlotPanel _pressedSelection;
	/// <summary>The held crystal as an entry of its own to show, and the weapon and crystal it was made for.</summary>
	private (MagicStaff Staff, SpellCrystal Crystal, ItemQuality Quality, InventoryItemSlot Entry) _held;

	private Inventory Inventory => Player.Inventory;
	private PlayerInventoryController Controller => Player.InventoryController;
	private IEnumerable<GearSlotPanel> Worn => _worn.Values;
	private IEnumerable<GearSlotPanel> PackPanels => List.Panels.Cast<GearSlotPanel>();
	private bool HoldsTwoHanded => OffHandSlot.IsEcho;
	/// <summary>The item in the box: the selected niche's.</summary>
	public InventoryItemSlot SelectedEntry => _selected?.Slot;

	public override void _Ready()
	{
		_worn = new()
		{
			[EquipmentSlot.Head] = HeadSlot,
			[EquipmentSlot.Neck] = NeckSlot,
			[EquipmentSlot.Chest] = ChestSlot,
			[EquipmentSlot.WeaponHand] = MainHandSlot,
			[EquipmentSlot.ShieldHand] = OffHandSlot,
			[EquipmentSlot.RightRing] = RightRingSlot,
			[EquipmentSlot.LeftRing] = LeftRingSlot,
		};
		foreach (GearSlotPanel panel in Worn.Append(LoadSlot))
		{
			panel.ItemHighlighted += Select;
			panel.ItemSelected += Choose;
		}
		List.SlotHighlighted += Select;
		List.SlotChosen += Choose;
		List.Scroll.GetVScrollBar().ValueChanged += _ => Route();
		foreach ((GearSlotPanel slot, int index) in Card.QuickSlots.Select((slot, index) => (slot, index)))
		{
			slot.ItemHighlighted += _ => EmitSignalPromptsChanged();
			slot.ItemSelected += _ => { if (Card.PicksQuickSlot) AssignQuickSlot(index); };
		}
		Card.ActionPressed += OnCardPressed;
		Confirmation.Confirmed += LoseScroll;
		Confirmation.Canceled += () => _selected?.FocusSlot();
		Resized += Arrange;
		Arrange();
	}

	public override void Open(Player player)
	{
		base.Open(player);
		Watch(player.Inventory, Refresh);
		// What the hero can wear and what beats it follows their attributes.
		Watch(player.Stats, Refresh);
		Hero.Show(player);
		Refresh();
	}

	public override void Close()
	{
		_reading = null;
		_pendingCleanse = null;
		_destroying = _resting = false;
		_selected = _pressedSelection = null;
		_entry = null;
		Card.PicksQuickSlot = false;
		Card.ShowItem(null, null);
		Hero.Clear();
		base.Close();
	}

	/// <summary>The first thing in the pack, else the first piece of worn gear.</summary>
	public override void FocusDefault()
	{
		GetViewport().GuiReleaseFocus();
		List.Reset();
		PackPanels.Concat(Worn).FirstOrDefault(panel => panel.Slot != null && !panel.IsEcho)?.FocusSlot();
	}

	public override void _Input(InputEvent input)
	{
		if (Player == null) return;
		if (input is InputEventMouseButton { Pressed: true }) _pressedSelection = _selected;
		else if (input is InputEventKey { Pressed: true } or InputEventJoypadButton { Pressed: true }) _pressedSelection = null;
	}

	/// <summary>Selects <paramref name="panel"/>'s item. What the last one was in the middle of is off.</summary>
	private void Select(ItemSlotPanel panel)
	{
		if (Player == null) return;
		// One weapon in both hands is one thing to select.
		if (panel is GearSlotPanel { IsEcho: true }) panel = MainHandSlot;
		if (panel != _selected)
		{
			_destroying = _resting = false;
			if (_pendingCleanse != null)
			{
				_pendingCleanse = null;
				AskForTarget();
			}
		}
		_selected = panel;
		_entry = panel.Slot;
		Card.PicksQuickSlot = false;
		Describe();
	}

	/// <summary>
	/// A click on a niche, or the accept key where nothing can be done with its item. While a scroll waits for its target,
	/// a second click on the same niche reads it on that item.
	/// </summary>
	private void Choose(ItemSlotPanel panel)
	{
		if (Player == null) return;
		if (panel is GearSlotPanel { IsEcho: true })
		{
			MainHandSlot.FocusSlot();
			return;
		}
		if (_reading != null && panel == _pressedSelection) Invoke(Accept);
		else if (panel != _selected || Card.PicksQuickSlot || _resting || _destroying)
		{
			_destroying = _resting = false;
			if (panel.Selectable) panel.FocusSlot();
			Select(panel);
		}
	}

	public override bool HoldsMenu => _reading != null;

	public override IEnumerable<MenuPrompt> Prompts
	{
		get
		{
			foreach (Act act in _acts.Where(act => act.Enabled)) yield return new MenuPrompt(act.Label, act.Action);
			if (SelectedEntry == null) yield break;
			yield return new MenuPrompt(Card.ShowsPicture ? "Details" : "Picture", Inspect);
			// The D-pad moves the focus, so on a controller only the picker assigns.
			if (_reading == null && !KeyBinding.GamepadActive && SelectedEntry.Item is ConsumableItem { AllowQuickUse: true })
				yield return new MenuPrompt("Quick Slot", QuickActions);
		}
	}

	public override void ShowPrompts(IReadOnlyList<MenuPrompt> prompts) => Describe();

	/// <summary>A press on a button is meant for what it says, so it does not wait out the rest of the accept key.</summary>
	private void OnCardPressed(StringName action)
	{
		if (Player == null) return;
		_resting = false;
		if (action == KeyBinding.BackAction) Cancel();
		else Invoke(action);
	}

	public override void Invoke(StringName action)
	{
		if (Player == null || SelectedEntry == null) return;
		if (action == Inspect)
		{
			Card.ShowsPicture = !Card.ShowsPicture;
			return;
		}
		if (Array.IndexOf(QuickActions, action) is >= 0 and int quickSlot)
		{
			if (_reading == null) AssignQuickSlot(quickSlot);
			return;
		}
		if (_resting && action == Accept)
		{
			_resting = false;
			EmitSignalPromptsChanged();
			return;
		}
		_resting = false;
		bool sure = _destroying;
		if (_acts.FirstOrDefault(act => act.Action == action) is not { Enabled: true, Perform: { } perform }) return;
		_destroying = false;
		if (action == Destroy && !sure) _destroying = true;
		else perform();
		if (Player != null) EmitSignalPromptsChanged();
	}

	public override bool Cancel()
	{
		if (_destroying)
		{
			_destroying = false;
			EmitSignalPromptsChanged();
			return true;
		}
		if (Card.PicksQuickSlot)
		{
			EndQuickPick();
			return true;
		}
		if (_reading == null) return false;

		// Reading revealed what the scroll is, so it is spent: backing out for free would identify scrolls at no cost.
		Confirmation.Ask("Stop reading?", "", "Lose Scroll", "Read On");
		return true;
	}

	// ---- What can be done

	/// <summary>What the player can do with the selected item, or, in the middle of a choice, with the choice.</summary>
	private IEnumerable<Act> Acts()
	{
		if (Player == null || SelectedEntry is not { } entry) return [];
		if (_reading != null)
		{
			return [new(_pendingCleanse == null ? "Choose" : "Cleanse", Accept, () => ReadOn(entry), IsTarget(entry)), new("Cancel", KeyBinding.BackAction, null)];
		}
		if (Card.PicksQuickSlot)
		{
			int slot = FocusedQuickSlot;
			string verb = Player.QuickItemController.Holds(slot, (ConsumableItem)entry.Item) ? "Clear" : "Set";
			return [new($"{verb} Slot", Accept, () => AssignQuickSlot(slot)), new("Cancel", KeyBinding.BackAction, null)];
		}
		if (_selected == LoadSlot && LoadedBoltsInCrossbow == null) return [];
		if (Inventory.IsEquipped(entry)) return WornActs(entry);

		IEnumerable<Act> acts = entry.Item switch
		{
			ConsumableItem consumable => UseActs(entry, consumable),
			CrossbowBolt => entry == Inventory.LoadedBolts ? [new("Loaded", Accept, null, false)]
				: [new("Load", Accept, () => Report(Controller.TryLoad(entry)), Slot: LoadSlot.Visible ? LoadSlot : null)],
			SpellCrystal => SocketActs(entry),
			EquipableItem gear => EquipActs(entry, gear),
			_ => [],
		};
		if (entry.Item.IsQuestItem) return acts;
		string sure = entry.Quantity > 1 ? $"Destroy All {entry.Quantity}?" : "Destroy It?";
		return acts.Append(new("Drop", Drop, () => Report(Controller.TryDrop(entry, entry.Quantity)), Quiet: true))
			.Append(new(_destroying ? sure : "Destroy", Destroy, () => Report(Controller.TryDestroy(entry)), Quiet: true));
	}

	private IEnumerable<Act> WornActs(InventoryItemSlot entry)
	{
		yield return new("Unequip", Accept, () => Report(Controller.TryUnequip(entry)), !IsKnownCursed(entry.Item));
		if (entry.Item is Weapon && Inventory.CanSwapHands)
			yield return new("Swap Hands", Alternate, () => Report(Controller.TrySwapHands()), !IsKnownCursed(MainHandSlot.Slot?.Item) && !IsKnownCursed(OffHandSlot.Slot?.Item));
	}

	private IEnumerable<Act> UseActs(InventoryItemSlot entry, ConsumableItem consumable)
	{
		yield return new(consumable is Scroll ? "Read" : consumable is FoodItem { IsDrink: false } ? "Eat" : "Drink", Accept, () => Use(entry));
		if (consumable.AllowQuickUse) yield return new("Quick Slot", Alternate, PickQuickSlot);
	}

	private Act[] SocketActs(InventoryItemSlot entry)
	{
		EquipmentSlot[] hands = [.. Inventory.HandsTaking(entry.Item)];
		return hands.Length == 0 ? [new("Socket", Accept, null, false)] : ForEach(hands, "Socket", hand => new Act("", null,
			() => { if (Report(Controller.TryLoad(entry, hand))) LoadSlot.FocusSlot(); }, !IsKnownCursed(_worn[hand].Slot?.Item), LoadSlot));
	}

	/// <summary>Where a piece of gear can go: a weapon beside the one in hand or in its place, a ring on either of two full hands, anything else to its one place.</summary>
	private Act[] EquipActs(InventoryItemSlot entry, EquipableItem gear)
	{
		if (Inventory.PreferredSlot(gear) is not { } preferred) return [];
		bool ring = Inventory.Fits(gear, EquipmentSlot.LeftRing);
		EquipmentSlot[] places = gear is Weapon weapon && Inventory.CanDualWield(Inventory.EquippedWeapon, weapon) ? [EquipmentSlot.WeaponHand, EquipmentSlot.ShieldHand]
			: ring && RightRingSlot.Slot != null && LeftRingSlot.Slot != null ? [EquipmentSlot.RightRing, EquipmentSlot.LeftRing] : [preferred];
		return ForEach(places, "Equip", place => new Act("", null, () => Report(Controller.TryEquip(entry, place)),
			Controller.ShortfallsIn(gear, place).Length == 0 && !Inventory.DisplacedBy(gear, place).Any(IsKnownCursed), _worn[place]));
	}

	/// <summary>One act per place, on the accept key and then the alternate; two of them are told apart by the names of the places.</summary>
	private static Act[] ForEach(EquipmentSlot[] places, string verb, Func<EquipmentSlot, Act> act) =>
		[.. places.Select((place, i) => act(place) with { Label = places.Length > 1 ? NameOf(place) : verb, Action = i == 0 ? Accept : Alternate })];

	private static string NameOf(EquipmentSlot slot) => slot switch
	{
		EquipmentSlot.WeaponHand => "Main Hand",
		EquipmentSlot.ShieldHand => "Off Hand",
		EquipmentSlot.RightRing => "Right Ring",
		_ => "Left Ring",
	};

	private static bool IsKnownCursed(Item item) => item is ICursable { IsCursed: true, CurseStatusKnown: true };

	/// <summary>Tells the player why something did not happen; what did happen is there to see.</summary>
	private bool Report(ItemOperationResult result)
	{
		if (!result.Success) EmitSignalNotified(Player?.InventoryController.LastOperationMessage ?? "", false);
		return result.Success;
	}

	private void Use(InventoryItemSlot entry, InventoryItemSlot target = null, PlayerInventoryController.CleanseConsent? consent = null)
	{
		if (target == null && entry.Item is Scroll { RequiresTarget: true })
		{
			ChooseTarget(entry);
			return;
		}

		// Drinking takes a moment the paused game cannot play: back to the world, where the hero does it.
		if (Report(Controller.TryBeginItemUse(entry, target, consent)) && Controller.IsItemUseChannelActive) EmitSignalCloseRequested();
	}

	// ---- Quick slots

	private int FocusedQuickSlot => Mathf.Max(0, Card.QuickSlots.ToList().FindIndex(slot => slot.Button.HasFocus()));

	/// <summary>Has the player pick one of the four quick slots for the selected item; the first free one is offered.</summary>
	private void PickQuickSlot()
	{
		Card.PicksQuickSlot = true;
		ShowQuickSlots();
		GearSlotPanel[] slots = [.. Card.QuickSlots];
		(slots.FirstOrDefault(slot => slot.Slot == null) ?? slots[0]).FocusSlot();
	}

	private void ShowQuickSlots()
	{
		GearSlotPanel[] slots = [.. Card.QuickSlots];
		for (int i = 0; i < slots.Length; i++)
		{
			slots[i].SetItem(Player.QuickItemController.EntryIn(i), false);
			slots[i].QuickNumber = i + 1;
			Lead(slots[i], slots[Mathf.Max(0, i - 1)], slots[Mathf.Min(slots.Length - 1, i + 1)], slots[i], slots[i]);
		}
	}

	private void EndQuickPick()
	{
		Card.PicksQuickSlot = false;
		_selected.FocusSlot();
		EmitSignalPromptsChanged();
	}

	private void AssignQuickSlot(int index)
	{
		Player.QuickItemController.ToggleAssignment(index, SelectedEntry.Item as ConsumableItem);
		NumberPack();
		if (Card.PicksQuickSlot) EndQuickPick();
	}

	public override void OnInputDeviceChanged()
	{
		foreach (GearSlotPanel panel in PackPanels.Concat(Card.QuickSlots)) panel.FollowInputDevice();
	}

	/// <summary>Marks each item of the pack with the key of the quick slot it sits in.</summary>
	private void NumberPack()
	{
		foreach (GearSlotPanel panel in PackPanels)
		{
			panel.QuickNumber = panel.Slot?.Item is ConsumableItem item
				? Enumerable.Range(0, PlayerQuickItemController.SlotCount).FirstOrDefault(i => Player.QuickItemController.Holds(i, item), -1) + 1 : 0;
		}
	}

	// ---- Reading a scroll on something

	/// <summary>Whether the scroll being read can act on <paramref name="slot"/>.</summary>
	private bool IsTarget(InventoryItemSlot slot) =>
		slot != null && Inventory.Items.Contains(slot) && slot != _reading && ((Scroll)_reading.Item).Effect.IsValidTarget(Player, slot);

	/// <summary>Has the player pick what a targeted scroll acts on.</summary>
	private void ChooseTarget(InventoryItemSlot source)
	{
		_reading = source;
		if (!Inventory.Items.Any(IsTarget))
		{
			_reading = null;
			EmitSignalNotified(NothingSuitable, false);
			return;
		}

		// Reading far enough to pick a target reveals the scroll itself and spends it, even if the player then backs out.
		Controller.BeginTargeting((Scroll)source.Item);
		AskForTarget();
		ApplyTargeting();
		Targets.FirstOrDefault()?.FocusSlot();
	}

	/// <summary>The niches the scroll being read can act on, in reading order: the worn ones, then the pack.</summary>
	private IEnumerable<GearSlotPanel> Targets => Worn.Append(LoadSlot).Concat(PackPanels).Where(panel => panel.Visible && !panel.IsEcho && IsTarget(panel.Slot));

	private void AskForTarget() => EmitSignalNotified(((Scroll)_reading.Item).Effect.TargetPrompt, true);

	/// <summary>Reads the scroll on <paramref name="target"/>. Where that takes something of the player's, the first press says what.</summary>
	private void ReadOn(InventoryItemSlot target)
	{
		var consent = Controller.PreviewRemoval(_reading, target);
		if (consent is { } preview && consent != _pendingCleanse)
		{
			_pendingCleanse = preview;
			EmitSignalNotified(preview.Warning, true);
			return;
		}
		InventoryItemSlot source = _reading;
		EndTargeting();
		Use(source, target, consent);
		// The next press would act on the item the scroll was read on, with the same key.
		_resting = Player != null;
	}

	/// <summary>The player gives up the scroll being read without choosing a target.</summary>
	private void LoseScroll()
	{
		InventoryItemSlot scroll = _reading;
		EndTargeting();
		Report(Controller.TryAbandonScroll(scroll));
		_selected?.FocusSlot();
	}

	/// <summary>Leaves the choice of a target, made or not.</summary>
	private void EndTargeting()
	{
		_reading = null;
		_pendingCleanse = null;
		EmitSignalNotified("", false);
		ApplyTargeting();
		EmitSignalPromptsChanged();
	}

	/// <summary>While a scroll asks for its target, outlines what it can act on and dims the rest.</summary>
	private void ApplyTargeting()
	{
		foreach (GearSlotPanel panel in Worn.Append(LoadSlot).Concat(PackPanels))
		{
			panel.SetTargetingState(_reading == null ? SlotTargetingState.None
				: !panel.IsEcho && IsTarget(panel.Slot) ? SlotTargetingState.Eligible : SlotTargetingState.Ineligible);
		}
		Hero.Modulate = new Color(1, 1, 1, _reading == null ? 1 : 0.4f);
	}

	// ---- Drawing

	/// <summary>The loaded bolts while a crossbow is wielded: they sit in it, not in the pack.</summary>
	private InventoryItemSlot LoadedBoltsInCrossbow => MainHandSlot.Slot?.Item is RangedWeapon and not MagicStaff ? Inventory.LoadedBolts : null;

	private void Refresh()
	{
		if (Player == null) return;
		ShowWorn();
		ShowPack();
		ApplyTargeting();
		if (Card.PicksQuickSlot) ShowQuickSlots();
		KeepSelection();
		EmitSignalPromptsChanged();
	}

	private void ShowWorn()
	{
		foreach ((EquipmentSlot slot, GearSlotPanel panel) in _worn) panel.SetItem(Inventory.EquippedItems[slot], true, Player);
		InventoryItemSlot main = MainHandSlot.Slot;
		bool twoHanded = main?.Item is Weapon { IsTwoHanded: true };
		if (twoHanded) OffHandSlot.SetItem(main, true, Player);
		OffHandSlot.IsEcho = twoHanded;

		LoadSlot.Visible = main?.Item is RangedWeapon;
		LoadSlot.SetItem(main?.Item is MagicStaff staff ? HeldCrystal(staff) : LoadedBoltsInCrossbow, true, Player);
	}

	private InventoryItemSlot HeldCrystal(MagicStaff staff)
	{
		if (staff.Crystal == null) return null;
		if (_held.Staff != staff || _held.Crystal != staff.Crystal || _held.Quality != staff.CrystalQuality)
			_held = (staff, staff.Crystal, staff.CrystalQuality, new InventoryItemSlot { Item = staff.CreateEjectedCrystal(), Quantity = 1 });
		return _held.Entry;
	}

	/// <summary>
	/// What is carried and not worn, and the places left. Worn gear and loaded bolts keep their place in the backpack, so
	/// they leave no empty niche behind.
	/// </summary>
	private void ShowPack()
	{
		InventoryItemSlot loaded = LoadedBoltsInCrossbow;
		InventoryItemSlot[] carried = [.. Inventory.Items.Where(entry => entry != loaded && !Inventory.IsEquipped(entry))];
		int free = Mathf.Max(0, Inventory.Capacity - Inventory.Items.Count);
		List.SyncSlots(carried.Length + free);
		for (int i = 0; i < carried.Length + free; i++)
		{
			InventoryItemSlot entry = i < carried.Length ? carried[i] : null;
			GearSlotPanel panel = (GearSlotPanel)List.Panel(i);
			panel.CustomMinimumSize = _packSlotSize;
			panel.SetItem(entry, entry != null && entry == Inventory.LoadedBolts, Player);
			panel.Selectable = entry != null;
		}
		List.CountLabel.Text = free > 0 ? $"{free} free" : "Full";
		NumberPack();
	}

	/// <summary>
	/// Keeps the selection on its item wherever that went. When the item is gone, what slid into its niche is selected and
	/// the accept key rests; with nothing there, the last item of the pack or the first worn one.
	/// </summary>
	private void KeepSelection()
	{
		if (_selected == null || _selected == LoadSlot && LoadSlot.Visible || _selected.Slot == _entry && !(_selected is GearSlotPanel { IsEcho: true })) return;
		GearSlotPanel[] filled = [.. Worn.Append(LoadSlot).Concat(PackPanels).Where(panel => panel.Slot != null && !panel.IsEcho && panel.Visible)];
		GearSlotPanel now = _entry == null ? null : filled.FirstOrDefault(panel => panel.Slot == _entry);
		bool gone = now == null;
		if (gone && IsInstanceValid(_selected) && _selected.IsInsideTree() && _selected.Slot != null) now = (GearSlotPanel)_selected;
		now ??= PackPanels.LastOrDefault(panel => panel.Slot != null) ?? filled.FirstOrDefault();
		if (now == null)
		{
			_selected = null;
			_entry = null;
			GetViewport().GuiReleaseFocus();
			return;
		}
		if (_reading == null) now.FocusSlot();
		Select(now);
		_resting = gone;
	}

	private void Describe()
	{
		if (Player == null) return;
		_acts = [.. Acts()];
		InventoryItemSlot entry = SelectedEntry;
		Card.ShowItem(entry?.Item, Player);
		Card.ShowActions([.. _acts.Where(act => !act.Quiet).Select(act => new CardAction(act.Label, act.Action, act.Enabled))],
			[.. _acts.Where(act => act.Quiet).Select(act => new CardAction(act.Label, act.Action))], !_resting);
		Card.Eye.ShowShortcut(Inspect);
		Hint(entry);
		Route();
	}

	/// <summary>Outlines the niches the selected item can go to, and in red what else would have to come off for it.</summary>
	private void Hint(InventoryItemSlot entry)
	{
		GearSlotPanel[] takes = _reading != null || Card.PicksQuickSlot ? [] : [.. _acts.Where(act => act.Enabled && act.Slot != null).Select(act => act.Slot)];
		EquipableItem[] loses = takes.Length > 0 && takes[0] != LoadSlot && entry.Item is EquipableItem gear
			? Inventory.DisplacedBy(gear, _worn.First(worn => worn.Value == takes[0]).Key) : [];
		foreach (GearSlotPanel panel in Worn.Append(LoadSlot))
		{
			panel.Hint = takes.Contains(panel) || _reading != null && IsTarget(panel.Slot) && !panel.IsEcho ? GearSlotHint.Takes
				: !panel.IsEcho && panel.Slot != null && loses.Contains(panel.Slot.Item) ? GearSlotHint.Loses : GearSlotHint.None;
		}
		foreach (GearSlotPanel panel in PackPanels) panel.Hint = _reading != null && IsTarget(panel.Slot) ? GearSlotHint.Takes : GearSlotHint.None;
	}
}