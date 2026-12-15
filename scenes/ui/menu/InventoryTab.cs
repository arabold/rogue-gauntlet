using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>One selection across worn gear and the whole pack. With no selection the inspector
/// shows the live hero. Both the buttons and shortcuts use the same item prompts.</summary>
public partial class InventoryTab : ItemGridTab
{
	[ExportGroup("Hero")]
	[Export] public HeroShowcase Hero { get; set; }
	/// <summary>The hero shown when the run has no class, as when the gameplay scene runs on its own.</summary>
	[Export] public CharacterClass FallbackClass { get; set; }
	[Export] public Control HeroView { get; set; }
	[Export] public Control Inspector { get; set; }
	[ExportGroup("Stats")]
	[Export] public AttributeReadout Strength { get; set; }
	[Export] public AttributeReadout Dexterity { get; set; }
	[Export] public AttributeReadout Vitality { get; set; }
	[Export] public AttributeReadout Intelligence { get; set; }
	[Export] public Label DamageLabel { get; set; }
	[Export] public Label ArmorLabel { get; set; }
	[Export] public Label CritLabel { get; set; }
	[Export] public ResistanceReadout[] Resistances { get; set; } = [];

	/// <summary>Holds the quick slots in order; clicking one gives it the selected item.</summary>
	[Export] public Container QuickRow { get; set; }

	[Signal] public delegate void QuickSlotsRequestedEventHandler(Control anchor);

	private static readonly StringName[] QuickActions = ["quick_item_1", "quick_item_2", "quick_item_3", "quick_item_4"];
	private static readonly StringName Left = "ui_left", Right = "ui_right", Up = "ui_up", Down = "ui_down";
	public static readonly MenuPrompt QuickSlotPrompt = new("Quick Slot", QuickActions);

	/// <summary>The scroll waiting for the player to choose what it acts on; null outside such a choice.</summary>
	private InventoryItemSlot _reading;

	private static readonly Dictionary<EquipmentSlot, string> SlotNames = new()
	{
		[EquipmentSlot.Head] = "Helmet",
		[EquipmentSlot.Chest] = "Armor",
		[EquipmentSlot.WeaponHand] = "Main Hand",
		[EquipmentSlot.ShieldHand] = "Off Hand",
		[EquipmentSlot.LeftRing] = "Left Ring",
		[EquipmentSlot.RightRing] = "Right Ring",
		[EquipmentSlot.Neck] = "Amulet",
	};

	public override void _Ready()
	{
		base._Ready();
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
		// Worn gear and buffs register their modifiers with the stats, so this covers every change of gear too.
		Watch(player.Stats, RefreshStats);
		Hero.Show(GameSession.Instance?.ActiveCharacterClass ?? FallbackClass, player.Inventory);
		Refresh();
		RefreshStats();
	}

	public override void Close()
	{
		_reading = null;
		_pressedSelection = null;
		Hero.Clear();
		base.Close();
	}

	public override void FocusDefault()
	{
		GetViewport().GuiReleaseFocus();
		PackScroll.ScrollVertical = 0;
	}

	/// <summary>The first directional input enters the grid without preselecting an item on open.</summary>
	public override void _UnhandledInput(InputEvent input)
	{
		if (Player == null || Selected != null || !(input.IsActionPressed(Left) || input.IsActionPressed(Right)
			|| input.IsActionPressed(Down) || input.IsActionPressed(Up) || input.IsActionPressed(Accept))) return;
		if (Player.Inventory.Items.Count > 0) base.FocusDefault();

		GetViewport().SetInputAsHandled();
	}

	// Pointer presses only inspect. A scroll target is chosen directly.
	protected override void Choose(ItemSlotPanel panel)
	{
		if (Dragged) return;
		if (_reading == null && (panel.Slot == null || panel == _pressedSelection))
		{
			ShowHero();
			return;
		}
		if (Selected != panel) Select(panel);
		if (_reading != null) Invoke(Accept);
	}

	// Focus changes on pointer down, before the button reports the click on release.
	private ItemSlotPanel _pressedSelection;
	public override void _Input(InputEvent input)
	{
		if (input is InputEventMouseButton { Pressed: true }) _pressedSelection = Selected;
		if (input is InputEventJoypadButton { Pressed: true }) _pressedSelection = null;
		base._Input(input);
	}

	private void ShowHero()
	{
		_pressedSelection = null;
		GetViewport().GuiReleaseFocus();
		Select(null);
	}

	protected override bool HasCancelAction => _reading != null;

	public override IEnumerable<MenuPrompt> Prompts
	{
		get
		{
			if (Player == null || Selected == null) yield break;
			InventoryItemSlot entry = Selected.Slot;
			if (_reading != null)
			{
				if (IsTarget(entry)) yield return new MenuPrompt("Choose", Accept);
				yield break;
			}
			if (entry == null) yield break;
			if (entry.Item is ConsumableItem consumable)
			{
				yield return new MenuPrompt(consumable is Scroll ? "Read" : consumable is FoodItem { IsDrink: false } ? "Eat" : "Drink", Accept);
				// The D-pad moves focus, so X opens a slot picker instead of assigning on navigation.
				if (consumable.AllowQuickUse) yield return KeyBinding.GamepadActive
					? new MenuPrompt(QuickSlotPrompt.Label, Alternate) : QuickSlotPrompt;
			}
			else if (NeedsRingChoice(entry))
			{
				yield return new MenuPrompt("Left Ring", Accept);
				yield return new MenuPrompt("Right Ring", Alternate);
			}
			else
			{
				foreach (MenuPrompt prompt in WearPrompts(entry)) yield return prompt;
			}
			if (CanDrop(entry)) yield return new MenuPrompt("Drop", Drop);
		}
	}

	private bool NeedsRingChoice(InventoryItemSlot entry) => !Player.Inventory.IsEquipped(entry)
		&& entry.Item is EquipableItem gear && Inventory.Fits(gear, EquipmentSlot.LeftRing) && Inventory.Fits(gear, EquipmentSlot.RightRing);

	public override void Invoke(StringName action)
	{
		if (Player == null || Selected == null) return;
		InventoryItemSlot entry = Selected.Slot;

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

		if (entry != null)
		{
			int quickSlot = Array.IndexOf(QuickActions, action);
			if (quickSlot >= 0)
			{
				Player.QuickItemController.ToggleAssignment(quickSlot, entry.Item as ConsumableItem);
			}
			else if (action == Alternate && entry.Item is ConsumableItem { AllowQuickUse: true })
				EmitSignalQuickSlotsRequested(Selected);
			else if ((action == Accept || action == Alternate) && NeedsRingChoice(entry))
				ToggleEquip(entry, action == Accept ? EquipmentSlot.LeftRing : EquipmentSlot.RightRing);
			else if (action != Accept) InvokeCommon(action, entry);
			else if (entry.Item is ConsumableItem) Use(entry);
			else ToggleEquip(entry);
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
		if (target == null && entry.Item is Scroll { RequiresTarget: true })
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

	/// <summary>Whether the scroll being read can act on <paramref name="slot"/>.</summary>
	private bool IsTarget(InventoryItemSlot slot) =>
		slot != null && Player.Inventory.Items.Contains(slot) && slot != _reading && ((Scroll)_reading.Item).Effect.IsValidTarget(Player, slot);

	/// <summary>Has the player pick what a targeted scroll acts on.</summary>
	private void ChooseTarget(InventoryItemSlot source)
	{
		_reading = source;
		var scroll = (Scroll)source.Item;
		if (!Player.Inventory.Items.Any(IsTarget))
		{
			_reading = null;
			EmitSignalNotified("Nothing suitable. The scroll stays rolled up.", false);
			return;
		}

		// Reading far enough to pick a target reveals the scroll itself, even if the player then backs out.
		Player.InventoryController.BeginTargeting(scroll);
		EmitSignalNotified(scroll.Effect.TargetPrompt, true);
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
			panel.SetTargetingState(_reading == null ? SlotTargetingState.None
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
		if (Player == null) return;
		ShowPack();
		ApplyTargeting();
		KeepSelection();
		Describe();
		EmitSignalPromptsChanged();
	}

	/// <summary>Equipment stays in the pack. Name the exact slot even when the model cannot show it.</summary>
	protected override void Describe()
	{
		HeroView.Visible = Selected == null;
		// The hidden hero stops posing too: its viewport no longer draws, but its animation would still play on.
		Hero.ProcessMode = Selected == null ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled;
		Inspector.Visible = Selected != null;
		base.Describe();
		if (Selected?.Slot?.Item is not EquipableItem candidate) return;
		foreach ((EquipmentSlot slot, InventoryItemSlot entry) in Player.Inventory.EquippedItems)
		{
			if (entry == Selected.Slot)
			{
				Details.ShowEquipped(candidate is Weapon { IsTwoHanded: true } ? "Both Hands" : SlotNames[slot]);
				break;
			}
		}
	}

	private void RefreshStats()
	{
		if (Player == null)
		{
			return;
		}

		PlayerStats stats = Player.Stats;
		Strength.Display(stats.BaseStrength, stats.Strength);
		Dexterity.Display(stats.BaseDexterity, stats.Dexterity);
		Vitality.Display(stats.BaseVitality, stats.Vitality);
		Intelligence.Display(stats.BaseIntelligence, stats.Intelligence);

		AttackStats attack = stats.ResolveAttack(Player.Inventory.EquippedWeapon, Player.Inventory.EquippedOffhandWeapon);
		DamageLabel.Text = $"{attack.MinDamage:F0}–{attack.MaxDamage:F0}";
		ArmorLabel.Text = $"{stats.Armor:F0}";
		CritLabel.Text = $"{attack.CritChance * 100:F0}%";
		foreach (ResistanceReadout resistance in Resistances) resistance.Display(stats);
	}

	/// <summary>Whether either hand can hold <paramref name="item"/>, so the player has to say which.</summary>
	private static bool GoesInEitherHand(EquipableItem item) =>
		Inventory.Fits(item, EquipmentSlot.WeaponHand) && Inventory.Fits(item, EquipmentSlot.ShieldHand);

	/// <summary>
	/// What wearing offers for <paramref name="entry"/>: Equip, or Unequip once it is worn. What either hand can hold
	/// names the hands instead and always offers the other one, so a worn weapon can change hands without coming off.
	/// A load
	/// offers loading instead (<see cref="LoadPrompts"/>).
	/// </summary>
	private IEnumerable<MenuPrompt> WearPrompts(InventoryItemSlot entry)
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
	private static bool IsLoad(Item item) => item is CrossbowBolt or SpellCrystal;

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
	private bool CanDrop(InventoryItemSlot entry) =>
		Player.Inventory.Items.Contains(entry) && !Player.Inventory.IsEquipped(entry) && !entry.Item.IsQuestItem;

	/// <summary>Does what every tab of items offers alike: the other hand, for gear and crystals, and drop. False for any other action.</summary>
	private bool InvokeCommon(StringName action, InventoryItemSlot entry)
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
	private void Report(ItemOperationResult? result)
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
	private void ToggleEquip(InventoryItemSlot entry, EquipmentSlot? preferred = null)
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