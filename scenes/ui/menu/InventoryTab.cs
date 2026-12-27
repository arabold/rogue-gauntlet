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
	[Export] public ScrollContainer Effects { get; set; }
	[Export] public Button EffectsToggle { get; set; }
	[Export] public Label EffectLines { get; set; }
	[Export] public Control Model { get; set; }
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

	/// <summary>Two slots that take the same things. The menu tells them apart as (L) and (R) only while both are taken.</summary>
	private readonly record struct SlotPair(EquipmentSlot Left, EquipmentSlot Right);

	private static readonly SlotPair Hands = new(EquipmentSlot.ShieldHand, EquipmentSlot.WeaponHand);
	private static readonly SlotPair Fingers = new(EquipmentSlot.LeftRing, EquipmentSlot.RightRing);

	/// <summary>Something the player can do with a piece of gear, by the words on its button.</summary>
	private readonly record struct GearChoice(string Label, Func<ItemOperationResult> Perform);

	/// <summary>The keys of a piece of gear's choices, in their order.</summary>
	private static readonly StringName[] ChoiceActions = [Accept, Alternate];

	/// <summary>The scroll waiting for the player to choose what it acts on; null outside such a choice.</summary>
	private InventoryItemSlot _reading;
	private PlayerInventoryController.CleanseConsent? _pendingCleanse;
	/// <summary>What was inspected when the pointer went down: the pointer moves the focus on press, before the niche
	/// reports the click on release.</summary>
	private ItemSlotPanel _pressedSelection;

	public override void _Ready()
	{
		base._Ready();
		EffectsToggle.Pressed += ToggleEffects;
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
		Watch(player.Inventory, RefreshStats);
		player.BuffController.BuffsChanged += RefreshStats;
		// Worn gear and buffs register their modifiers with the stats, so this covers every change of gear too.
		Watch(player.Stats, RefreshStats);
		Hero.Show(GameSession.Instance?.ActiveCharacterClass ?? FallbackClass, player.Inventory);
		Refresh();
		RefreshStats();
	}

	public override void Close()
	{
		_reading = null;
		_pendingCleanse = null;
		_pressedSelection = null;
		if (Player != null) Player.BuffController.BuffsChanged -= RefreshStats;
		if (Effects.Visible) ToggleEffects();
		Hero.Clear();
		base.Close();
	}

	private void ToggleEffects()
	{
		Effects.Visible = !Effects.Visible;
		Model.Visible = !Effects.Visible;
		EffectsToggle.Text = Effects.Visible ? "Hero" : "Effects";
		if (Effects.Visible) RefreshStats();
		EmitSignalPromptsChanged();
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
		if (Effects.Visible && (input.IsActionPressed(Down) || input.IsActionPressed(Up)))
			Effects.ScrollVertical += input.IsActionPressed(Down) ? 96 : -96;
		else if (Player.Inventory.Items.Count > 0) base.FocusDefault();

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
			if (Player == null) yield break;
			if (Selected == null)
			{
				yield return new MenuPrompt(EffectsToggle.Text, Alternate);
				yield break;
			}
			InventoryItemSlot entry = Selected.Slot;
			if (_reading != null)
			{
				if (IsTarget(entry)) yield return new MenuPrompt(_pendingCleanse == null ? "Choose" : "Cleanse", Accept);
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
				foreach ((GearChoice choice, StringName action) in GearChoices(entry).Zip(ChoiceActions))
					yield return new MenuPrompt(choice.Label, action);
			}
			if (CanDrop(entry)) yield return new MenuPrompt("Drop", Drop);
		}
	}

	public override void Invoke(StringName action)
	{
		if (Player == null) return;
		if (Selected == null)
		{
			if (action == Alternate) ToggleEffects();
			return;
		}
		InventoryItemSlot entry = Selected.Slot;

		if (_reading != null)
		{
			if (action == Accept && IsTarget(entry))
			{
				InventoryItemSlot source = _reading;
				var consent = Player.InventoryController.PreviewRemoval(source, entry);
				if (consent is { } preview && consent != _pendingCleanse)
				{
					_pendingCleanse = preview;
					EmitSignalNotified(preview.Warning, true);
					EmitSignalPromptsChanged();
					return;
				}
				EndTargeting();
				Use(source, entry, consent);
			}
			return;
		}
		if (entry == null) return;

		int quickSlot = Array.IndexOf(QuickActions, action);
		if (quickSlot >= 0) Player.QuickItemController.ToggleAssignment(quickSlot, entry.Item as ConsumableItem);
		else if (action == Alternate && entry.Item is ConsumableItem { AllowQuickUse: true })
			EmitSignalChoiceRequested(Selected, QuickSlotPrompt.Label, QuickActions);
		else if (action == Accept && entry.Item is ConsumableItem) Use(entry);
		else if (action == Drop && CanDrop(entry)) Report(Player.InventoryController.TryDrop(entry, entry.Quantity));
		else if (entry.Item is not ConsumableItem && Array.IndexOf(ChoiceActions, action) is >= 0 and int choice
			&& GearChoices(entry).ElementAtOrDefault(choice).Perform is { } perform) Report(perform());
	}

	public override bool Cancel()
	{
		if (_reading == null && Selected == null && Effects.Visible)
		{
			ToggleEffects();
			return true;
		}
		if (_reading == null)
		{
			return false;
		}

		EndTargeting();
		return true;
	}

	private void Use(InventoryItemSlot entry, InventoryItemSlot target = null, PlayerInventoryController.CleanseConsent? consent = null)
	{
		if (target == null && entry.Item is Scroll { RequiresTarget: true })
		{
			ChooseTarget(entry);
			return;
		}

		PlayerInventoryController controller = Player.InventoryController;
		ItemOperationResult result = controller.TryBeginItemUse(entry, target, consent);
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
		_pendingCleanse = null;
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
		if (_pendingCleanse != null && panel != Selected)
		{
			_pendingCleanse = null;
			if (_reading?.Item is Scroll scroll) EmitSignalNotified(scroll.Effect.TargetPrompt, true);
		}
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

	/// <summary>The hero, or the selected item in their place. A worn item says so, and which side it is on in a pair.</summary>
	protected override void Describe()
	{
		HeroView.Visible = Selected == null;
		if (Selected == null) RefreshStats();
		// The hidden hero stops posing too: its viewport no longer draws, but its animation would still play on.
		Hero.ProcessMode = Selected == null ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled;
		Inspector.Visible = Selected != null;
		base.Describe();
		if (Selected?.Slot is not { } entry) return;
		if (Player.Inventory.IsEquipped(entry)) Inspector.Details.ShowEquipped(SideOf(entry));
	}

	/// <summary>The hand or finger <paramref name="entry"/> is on while its pair is full; null when it needs no telling.</summary>
	private string SideOf(InventoryItemSlot entry)
	{
		var worn = Player.Inventory.EquippedItems;
		if (Player.Inventory.IsDualWielding)
		{
			if (worn[Hands.Left] == entry) return "Left Hand";
			if (worn[Hands.Right] == entry) return "Right Hand";
		}
		if (worn[Fingers.Left] == null || worn[Fingers.Right] == null) return null;
		return worn[Fingers.Left] == entry ? "Left Ring" : worn[Fingers.Right] == entry ? "Right Ring" : null;
	}

	private void RefreshStats()
	{
		if (Player == null)
		{
			return;
		}

		// Only what the player knows: gear with hidden numbers adds "(+?)" in their place.
		PlayerStats stats = Player.Stats.KnownView(Player.Inventory.WornGear, out var hidden);
		using var basis = stats.Baseline(Player.Class);
		Strength.Display(basis.BaseStrength, stats.Strength, hidden.Contains(StatType.Strength));
		Dexterity.Display(basis.BaseDexterity, stats.Dexterity, hidden.Contains(StatType.Dexterity));
		Vitality.Display(basis.BaseVitality, stats.Vitality, hidden.Contains(StatType.Vitality));
		Intelligence.Display(basis.BaseIntelligence, stats.Intelligence, hidden.Contains(StatType.Intelligence));

		Weapon weapon = Player.Inventory.EquippedWeapon, offhand = Player.Inventory.EquippedOffhandWeapon;
		AttackStats attack = stats.ResolveDirectAttack(weapon, offhand);
		// A weapon's own attack stats count only where its hand attacks: both hands' damage in a pair, the weapon hand's crit.
		Weapon pairedOffhand = PlayerStats.IsEligibleMeleePair(weapon, offhand) ? offhand : null;
		HashSet<StatType> attackHidden = [.. PlayerStats.HiddenAttackStats(weapon)];
		bool damageHidden = hidden.Overlaps(DamageInputs(weapon, pairedOffhand))
			|| attackHidden.Concat(PlayerStats.HiddenAttackStats(pairedOffhand)).Any(stat => stat is StatType.MinDamage or StatType.MaxDamage);
		DamageLabel.Text = HeroStatsView.Range(attack, basis, damageHidden);
		ArmorLabel.Text = $"{stats.Armor:0.##}{HeroStatsView.Delta(stats.Armor - basis.Armor, hidden.Contains(StatType.Armor))}";
		CritLabel.Text = $"{attack.CritChance * 100:0.##}%{HeroStatsView.Delta((attack.CritChance - basis.CritChance) * 100, hidden.Overlaps([StatType.CritChance, StatType.Dexterity]) || attackHidden.Contains(StatType.CritChance), " pp")}";
		foreach (ResistanceReadout resistance in Resistances)
			resistance.Display(stats, ResistanceRules.Stat(resistance.Element) is { } stat && hidden.Contains(stat));
		if (Effects.Visible) EffectLines.Text = string.Join("\n", HeroStatsView.Lines(Player, stats, basis, hidden));
		if (stats != Player.Stats) stats.Dispose();
	}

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
	/// What the player can do with a piece of gear. Equip puts it where it belongs, so a second choice comes up only
	/// where there is one: a weapon beside the one in hand, the two wielded weapons trading hands, or which of two rings
	/// or weapons to replace. Bolts load, and a crystal goes into the wand that takes it.
	/// </summary>
	private IEnumerable<GearChoice> GearChoices(InventoryItemSlot entry)
	{
		Inventory inventory = Player.Inventory;
		PlayerInventoryController controller = Player.InventoryController;
		if (entry.Item is CrossbowBolt)
		{
			return ReferenceEquals(entry, inventory.LoadedBolts) ? [] : [new("Load", () => controller.TryLoad(entry))];
		}
		if (entry.Item is SpellCrystal crystal)
		{
			return inventory.HandsTaking(crystal).Count() > 1 ? Sides("Socket", Hands, hand => controller.TryLoad(entry, hand))
				: [new("Socket", () => controller.TryLoad(entry))];
		}
		if (entry.Item is not EquipableItem item) return [];
		if (inventory.IsEquipped(entry))
		{
			var unequip = new GearChoice("Unequip", () => controller.TryUnequip(entry));
			return item is Weapon && inventory.CanSwapHands ? [unequip, new("Swap", controller.TrySwapHands)] : [unequip];
		}

		ItemOperationResult PutIn(EquipmentSlot slot) => controller.TryEquip(entry, slot);
		var equip = new GearChoice("Equip", () => controller.TryEquip(entry));
		if (item is Weapon weapon)
		{
			bool pairs = Inventory.CanDualWield(inventory.EquippedWeapon, weapon);
			if (!inventory.IsDualWielding) return pairs ? [equip, new("Dual Wield", () => PutIn(Hands.Left))] : [equip];
			return pairs && Inventory.CanDualWield(weapon, inventory.EquippedOffhandWeapon) ? Sides("Replace", Hands, PutIn) : [equip];
		}
		bool fingersFull = inventory.EquippedItems[Fingers.Left] != null && inventory.EquippedItems[Fingers.Right] != null;
		return fingersFull && Inventory.Fits(item, Fingers.Left) ? Sides("Replace", Fingers, PutIn) : [equip];
	}

	/// <summary>The same thing done to either side of a pair.</summary>
	private static GearChoice[] Sides(string verb, SlotPair pair, Func<EquipmentSlot, ItemOperationResult> perform) =>
		[new($"{verb} (L)", () => perform(pair.Left)), new($"{verb} (R)", () => perform(pair.Right))];

	/// <summary>Only what is in the pack drops, not a crystal in its wand; worn things come off first, and quest items stay.</summary>
	private bool CanDrop(InventoryItemSlot entry) =>
		Player.Inventory.Items.Contains(entry) && !Player.Inventory.IsEquipped(entry) && !entry.Item.IsQuestItem;

	/// <summary>Tells the player why an item operation did not happen.</summary>
	private void Report(ItemOperationResult? result)
	{
		if (result?.Success != true)
		{
			EmitSignalNotified(Player?.InventoryController.LastOperationMessage ?? "", false);
		}
	}
}