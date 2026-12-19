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
	/// <summary>The worn pack, beside the list's heading: the pack sets how many niches the list has.</summary>
	[Export] public ItemIcon PackIcon { get; set; }

	private static readonly StringName[] QuickActions = ["quick_item_1", "quick_item_2", "quick_item_3", "quick_item_4"];
	private static readonly StringName Left = "ui_left", Right = "ui_right", Up = "ui_up", Down = "ui_down";
	private static readonly MenuPrompt QuickSlotPrompt = new("Quick Slot", QuickActions);

	/// <summary>Two slots that take the same things; the player picks one by name.</summary>
	private readonly record struct SlotPair(EquipmentSlot First, EquipmentSlot Second);

	private static readonly SlotPair Hands = new(EquipmentSlot.WeaponHand, EquipmentSlot.ShieldHand);
	private static readonly SlotPair[] Pairs = [Hands, new(EquipmentSlot.LeftRing, EquipmentSlot.RightRing)];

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

	/// <summary>The scroll waiting for the player to choose what it acts on; null outside such a choice.</summary>
	private InventoryItemSlot _reading;
	/// <summary>What was inspected when the pointer went down: the pointer moves the focus on press, before the niche
	/// reports the click on release.</summary>
	private ItemSlotPanel _pressedSelection;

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
		List.Reset();
	}

	/// <summary>The D-pad navigates the pack, so only number keys assign quick slots here, and only their hints show.</summary>
	public override void OnInputDeviceChanged()
	{
		foreach (ActionContainer slot in QuickRow.GetChildren().OfType<ActionContainer>())
		{
			slot.Shortcut.Visible = KeyBinding.HintsShown && !KeyBinding.GamepadActive;
			slot.Shortcut.UseGamepad = false;
		}
	}

	/// <summary>The first directional input enters the grid without preselecting an item on open.</summary>
	public override void _UnhandledInput(InputEvent input)
	{
		if (Player == null || Selected != null || !(input.IsActionPressed(Left) || input.IsActionPressed(Right)
			|| input.IsActionPressed(Down) || input.IsActionPressed(Up) || input.IsActionPressed(Accept))) return;
		if (Player.Inventory.Items.Count > 0) base.FocusDefault();

		GetViewport().SetInputAsHandled();
	}

	public override void _Input(InputEvent input)
	{
		if (Player == null) return;
		if (input is InputEventMouseButton { Pressed: true }) _pressedSelection = Selected;
		else if (input is InputEventKey { Pressed: true } or InputEventJoypadButton { Pressed: true }) _pressedSelection = null;
	}

	/// <summary>
	/// A click or the accept key on a niche inspects its item; on the item already inspected, or on an empty niche, it
	/// goes back to the hero. While a scroll waits for its target, it reads the scroll on the niche's item.
	/// </summary>
	protected override void Choose(ItemSlotPanel panel)
	{
		if (_reading == null && (panel.Slot == null || panel == _pressedSelection))
		{
			ShowHero();
			return;
		}
		if (Selected != panel) Select(panel);
		if (_reading != null) Invoke(Accept);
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
			else
			{
				foreach (MenuPrompt prompt in WearPrompts(entry)) yield return prompt;
			}
			if (CanDrop(entry)) yield return new MenuPrompt("Drop", Drop);
		}
	}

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
		if (entry == null) return;

		int quickSlot = Array.IndexOf(QuickActions, action);
		if (quickSlot >= 0) Player.QuickItemController.ToggleAssignment(quickSlot, entry.Item as ConsumableItem);
		else if (action == Alternate && entry.Item is ConsumableItem { AllowQuickUse: true })
			EmitSignalChoiceRequested(Selected, QuickSlotPrompt.Label, QuickActions);
		else if (action == Alternate && PairFor(entry) is { } pair) PutIn(entry, OtherOf(entry, pair));
		else if (action == Accept && entry.Item is ConsumableItem) Use(entry);
		else if (action == Accept) ToggleWear(entry, PairFor(entry)?.First);
		else if (action == Drop && CanDrop(entry)) Report(Player.InventoryController.TryDrop(entry, entry.Quantity));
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
		List.Panels.FirstOrDefault(panel => panel.Slot != null && IsTarget(panel.Slot))?.FocusSlot();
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
		foreach (ItemSlotPanel panel in List.Panels)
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
		PackIcon.Preview.ShowItem(Player.Inventory.Pack);
		ApplyTargeting();
		KeepSelection();
		Describe();
		EmitSignalPromptsChanged();
	}

	/// <summary>The hero, or the selected item in their place. A worn item names its slot, which its model cannot show.</summary>
	protected override void Describe()
	{
		HeroView.Visible = Selected == null;
		// The hidden hero stops posing too: its viewport no longer draws, but its animation would still play on.
		Hero.ProcessMode = Selected == null ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled;
		Inspector.Visible = Selected != null;
		base.Describe();
		if (Selected?.Slot is not { } entry) return;
		EquipmentSlot[] worn = [.. Player.Inventory.SlotsOf(entry)];
		if (worn.Length > 0)
		{
			Inspector.Details.ShowEquipped(entry.Item is Weapon { IsTwoHanded: true } ? "Both Hands" : SlotNames[worn[0]]);
		}
	}

	private void RefreshStats()
	{
		if (Player == null)
		{
			return;
		}

		// Only what the player knows: gear with hidden numbers adds "(+?)" in their place.
		PlayerStats stats = Player.Stats.KnownView(Player.Inventory.WornGear, out var hidden);
		Strength.Display(stats.BaseStrength, stats.Strength, hidden.Contains(StatType.Strength));
		Dexterity.Display(stats.BaseDexterity, stats.Dexterity, hidden.Contains(StatType.Dexterity));
		Vitality.Display(stats.BaseVitality, stats.Vitality, hidden.Contains(StatType.Vitality));
		Intelligence.Display(stats.BaseIntelligence, stats.Intelligence, hidden.Contains(StatType.Intelligence));

		Weapon weapon = Player.Inventory.EquippedWeapon, offhand = Player.Inventory.EquippedOffhandWeapon;
		AttackStats attack = stats.ResolveAttack(weapon, offhand);
		// A weapon's own attack stats count only where its hand attacks: both hands' damage in a pair, the weapon hand's crit.
		Weapon pairedOffhand = PlayerStats.IsEligibleMeleePair(weapon, offhand) ? offhand : null;
		HashSet<StatType> attackHidden = [.. PlayerStats.HiddenAttackStats(weapon)];
		bool damageHidden = hidden.Overlaps(DamageInputs(weapon, pairedOffhand))
			|| attackHidden.Concat(PlayerStats.HiddenAttackStats(pairedOffhand)).Any(stat => stat is StatType.MinDamage or StatType.MaxDamage);
		DamageLabel.Text = AttackStats.FormatRange(attack.MinDamage, attack.MaxDamage) + HiddenMark(damageHidden);
		ArmorLabel.Text = $"{stats.Armor:F0}{HiddenMark(hidden.Contains(StatType.Armor))}";
		CritLabel.Text = $"{attack.CritChance * 100:F0}%{HiddenMark(hidden.Overlaps([StatType.CritChance, StatType.Dexterity]) || attackHidden.Contains(StatType.CritChance))}";
		foreach (ResistanceReadout resistance in Resistances)
			resistance.Display(stats, ResistanceRules.Stat(resistance.Element) is { } stat && hidden.Contains(stat));
	}

	private static string HiddenMark(bool hidden) => hidden ? " (+?)" : "";

	/// <summary>
	/// The hero-wide stats an attack's damage depends on (<see cref="PlayerStats.ResolveAttack"/>): the damage range, the
	/// attribute that scales it, and every attribute either attacking hand asks for, since missing one softens its hits.
	/// </summary>
	private static IEnumerable<StatType> DamageInputs(Weapon weapon, Weapon pairedOffhand)
	{
		yield return StatType.MinDamage;
		yield return StatType.MaxDamage;
		yield return weapon is MagicStaff ? StatType.Intelligence : StatType.Strength;
		foreach (Weapon hand in new[] { weapon, pairedOffhand })
			foreach (StatType attribute in EquipmentRequirements.Attributes)
				if (hand != null && EquipmentRequirements.Required(hand, attribute) > 0) yield return attribute;
	}

	/// <summary>
	/// What wearing offers for <paramref name="entry"/>. Something either slot of a pair takes names the slots instead of
	/// Equip, and once worn offers the other one, so it changes sides without coming off. Bolts load and a crystal goes
	/// into the wand that takes it.
	/// </summary>
	private IEnumerable<MenuPrompt> WearPrompts(InventoryItemSlot entry)
	{
		bool worn = Player.Inventory.IsEquipped(entry);
		if (PairFor(entry) is { } pair)
		{
			yield return new MenuPrompt(worn ? "Unequip" : SlotNames[pair.First], Accept);
			yield return new MenuPrompt(SlotNames[OtherOf(entry, pair)], Alternate);
		}
		else if (entry.Item is CrossbowBolt)
		{
			if (!ReferenceEquals(entry, Player.Inventory.LoadedBolts)) yield return new MenuPrompt("Load", Accept);
		}
		else if (entry.Item is SpellCrystal)
		{
			yield return new MenuPrompt("Socket", Accept);
		}
		else if (entry.Item is EquipableItem)
		{
			yield return new MenuPrompt(worn ? "Unequip" : "Equip", Accept);
		}
	}

	/// <summary>
	/// The pair of slots the player picks between for <paramref name="entry"/>: the hands or the ring fingers when the
	/// item fits both, or the hands when both hold a wand that takes the crystal. Null when there is nothing to pick.
	/// </summary>
	private SlotPair? PairFor(InventoryItemSlot entry)
	{
		if (entry.Item is SpellCrystal crystal) return Player.Inventory.HandsTaking(crystal).Count() > 1 ? Hands : null;
		if (entry.Item is not EquipableItem gear) return null;
		foreach (SlotPair pair in Pairs)
		{
			if (Inventory.Fits(gear, pair.First) && Inventory.Fits(gear, pair.Second)) return pair;
		}
		return null;
	}

	/// <summary>The slot of <paramref name="pair"/> the alternate action puts <paramref name="entry"/> in: the second, or the first for what the second holds.</summary>
	private EquipmentSlot OtherOf(InventoryItemSlot entry, SlotPair pair) =>
		Player.Inventory.EquippedItems[pair.Second] == entry ? pair.First : pair.Second;

	/// <summary>Whether <paramref name="item"/> feeds a weapon's special rather than being worn: bolts and crystals.</summary>
	private static bool IsLoad(Item item) => item is CrossbowBolt or SpellCrystal;

	/// <summary>Only what is in the pack drops, not a crystal in its wand; worn things come off first, and quest items stay.</summary>
	private bool CanDrop(InventoryItemSlot entry) =>
		Player.Inventory.Items.Contains(entry) && !Player.Inventory.IsEquipped(entry) && !entry.Item.IsQuestItem;

	/// <summary>Puts <paramref name="entry"/> in <paramref name="slot"/>: wears it there, or loads it into what that hand holds.</summary>
	private void PutIn(InventoryItemSlot entry, EquipmentSlot slot) => Report(IsLoad(entry.Item)
		? Player.InventoryController.TryLoad(entry, slot) : Player.InventoryController.TryEquip(entry, slot));

	/// <summary>
	/// Wears <paramref name="entry"/>, or takes it off when it is worn; loads bolts or sockets a crystal. It goes to
	/// <paramref name="preferred"/>, else to the main hand when it can, else wherever it belongs.
	/// </summary>
	private void ToggleWear(InventoryItemSlot entry, EquipmentSlot? preferred)
	{
		if (IsLoad(entry.Item))
		{
			Report(Player.InventoryController.TryLoad(entry, preferred));
		}
		else if (entry.Item is EquipableItem item)
		{
			Report(Player.Inventory.IsEquipped(entry) ? Player.InventoryController.TryUnequip(entry)
				: Player.InventoryController.TryEquip(entry, preferred ?? (Inventory.Fits(item, EquipmentSlot.WeaponHand) ? EquipmentSlot.WeaponHand : null)));
		}
	}

	/// <summary>Tells the player why an item operation did not happen.</summary>
	private void Report(ItemOperationResult? result)
	{
		if (result?.Success != true)
		{
			EmitSignalNotified(Player?.InventoryController.LastOperationMessage ?? "", false);
		}
	}
}