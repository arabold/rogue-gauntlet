using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The run menu's Gear tab: what the hero wears on the left, the hero wearing it in the middle, and every wearable
/// thing in the pack on the right. Standing on a worn slot dims the gear that does not fit it. Choosing an empty slot
/// moves to the first thing that does, and gear equipped from there goes into that slot; otherwise gear goes where it
/// belongs, a hand item to the main hand unless the off hand is asked for. The hero is a <see cref="HeroShowcase"/>
/// on the run's inventory, so it changes as gear does. The crossbow's loaded bolts have a worn slot of their own and
/// their stacks join the list, so switching them works like changing gear: choose the slot, then Load another stack.
/// </summary>
public partial class GearTab : RunMenuTab
{
	[ExportGroup("Worn")]
	[Export] public ItemSlotPanel HelmetSlot { get; set; }
	[Export] public ItemSlotPanel MainHandSlot { get; set; }
	[Export] public ItemSlotPanel ArmorSlot { get; set; }
	[Export] public ItemSlotPanel OffHandSlot { get; set; }
	[Export] public ItemSlotPanel LeftRingSlot { get; set; }
	[Export] public ItemSlotPanel AmuletSlot { get; set; }
	[Export] public ItemSlotPanel RightRingSlot { get; set; }
	/// <summary>The loaded bolts (<see cref="Inventory.LoadedBolts"/>), shown by their effect icon and count.</summary>
	[Export] public ItemSlotPanel BoltsSlot { get; set; }

	[ExportGroup("Hero")]
	[Export] public HeroShowcase Hero { get; set; }
	/// <summary>The hero shown when the run has no class, as when the gameplay scene runs on its own.</summary>
	[Export] public CharacterClass FallbackClass { get; set; }
	[Export] public Label NameLabel { get; set; }
	[Export] public ItemDetailsView Details { get; set; }
	/// <summary>Tint of an empty slot's name.</summary>
	[Export] public Color EmptyTint { get; set; } = new(1f, 1f, 1f, 0.45f);

	[ExportGroup("Stats")]
	[Export] public AttributeReadout Strength { get; set; }
	[Export] public AttributeReadout Dexterity { get; set; }
	[Export] public AttributeReadout Vitality { get; set; }
	[Export] public AttributeReadout Intelligence { get; set; }
	[Export] public Label DamageLabel { get; set; }
	[Export] public Label ArmorLabel { get; set; }
	[Export] public Label CritLabel { get; set; }
	/// <summary>Each element the hero resists or is weak to, one a line; a dash for none.</summary>
	[Export] public Label ResistLabel { get; set; }

	[ExportGroup("Pack")]
	[Export] public Label GearHeading { get; set; }
	[Export] public GridContainer GearGrid { get; set; }
	/// <summary>Shown instead of the list while the pack holds nothing to wear.</summary>
	[Export] public Control EmptyHint { get; set; }

	private static readonly Dictionary<EquipmentSlot, string> SlotNames = new()
	{
		[EquipmentSlot.Head] = "Helmet",
		[EquipmentSlot.Chest] = "Armor",
		[EquipmentSlot.WeaponHand] = "Main Hand",
		[EquipmentSlot.ShieldHand] = "Off Hand",
		[EquipmentSlot.LeftRing] = "Ring",
		[EquipmentSlot.RightRing] = "Ring",
		[EquipmentSlot.Neck] = "Amulet",
	};

	/// <summary>What a worn slot holds: the gear of its equipment slot, or, without one, the loaded bolts.</summary>
	private readonly record struct Place(EquipmentSlot? Equipment)
	{
		public static Place Bolts => new(null);
		public string Name => Equipment is { } slot ? SlotNames[slot] : "Bolts";
		public bool Fits(Item item) => Equipment is { } slot ? item is EquipableItem gear && Inventory.Fits(gear, slot) : item is CrossbowBolt;
	}

	private readonly Dictionary<ItemSlotPanel, Place> _worn = [];
	/// <summary>
	/// The worn slot chosen to be filled, so gear equipped from the list goes into it. Standing on a slot only shows
	/// what fits: the pointer crosses slots on its way to the list without meaning any of them.
	/// </summary>
	private Place? _filling;

	/// <summary>The worn slot whose fit the list shows by dimming the rest: the one stood on, else the one being filled.</summary>
	private Place? Fitting => Selected != null && _worn.TryGetValue(Selected, out Place place) ? place : _filling;

	public override void _Ready()
	{
		_worn[HelmetSlot] = new(EquipmentSlot.Head);
		_worn[MainHandSlot] = new(EquipmentSlot.WeaponHand);
		_worn[ArmorSlot] = new(EquipmentSlot.Chest);
		_worn[OffHandSlot] = new(EquipmentSlot.ShieldHand);
		_worn[LeftRingSlot] = new(EquipmentSlot.LeftRing);
		_worn[AmuletSlot] = new(EquipmentSlot.Neck);
		_worn[RightRingSlot] = new(EquipmentSlot.RightRing);
		_worn[BoltsSlot] = Place.Bolts;
		foreach (ItemSlotPanel panel in _worn.Keys)
		{
			Connect(panel);
		}
	}

	public override void Open(Player player)
	{
		base.Open(player);
		Watch(player.Inventory, Refresh);
		// Worn gear and buffs register their modifiers with the stats, so this covers every change of gear too.
		Watch(player.Stats, RefreshStats);
		Hero.Show(GameSession.Instance?.ActiveCharacterClass ?? FallbackClass, player.Inventory);
		_filling = null;
		Refresh();
		RefreshStats();
	}

	public override void Close()
	{
		Hero.Clear();
		base.Close();
	}

	public override void FocusDefault() => MainHandSlot.FocusSlot();

	public override IEnumerable<MenuPrompt> Prompts
	{
		get
		{
			if (Player == null || Selected == null)
			{
				yield break;
			}
			// An empty worn slot chooses what goes in it, and the loaded bolts move on to the other stacks.
			if (Selected.Slot is not { Item: not null } entry || Selected == BoltsSlot)
			{
				if (FirstFitting() != null)
				{
					yield return new MenuPrompt(Selected == BoltsSlot ? "Switch" : "Choose", Accept);
				}
			}
			else
			{
				foreach (MenuPrompt prompt in WearPrompts(entry, _filling != null))
				{
					yield return prompt;
				}
			}
			if (Selected.Slot is { Item: not null } held && CanDrop(held))
			{
				yield return new MenuPrompt("Drop", Drop);
			}
		}
	}

	public override void Invoke(StringName action)
	{
		if (Player == null || Selected == null)
		{
			return;
		}
		// An empty worn slot, or the loaded bolts: on to the first thing in the pack that fits it, which then goes into it.
		InventoryItemSlot entry = Selected.Slot;
		if (action == Accept && (entry == null || Selected == BoltsSlot))
		{
			if (FirstFitting() is { } first)
			{
				_filling = Fitting;
				first.FocusSlot();
			}
		}
		else if (action == Accept)
		{
			ToggleEquip(entry, _filling?.Equipment);
		}
		else if (entry != null)
		{
			InvokeCommon(action, entry);
		}
	}

	/// <summary>The first thing in the list that fits the slot stood on or being filled and is not already worn or loaded.</summary>
	private ItemSlotPanel FirstFitting() => Fitting is not { } place ? null : GearGrid.GetChildren().OfType<ItemSlotPanel>()
		.FirstOrDefault(panel => panel.Slot?.Item is { } item && place.Fits(item) && !panel.IsEquipped);

	protected override void Select(ItemSlotPanel panel)
	{
		base.Select(panel);
		// Filling a slot lasts only while the selection stays on gear in the list that fits it.
		if (_filling is { } place && (_worn.ContainsKey(panel) || panel.Slot?.Item is not { } item || !place.Fits(item)))
		{
			_filling = null;
		}
		ApplyFitting();
		Describe();
		EmitSignalPromptsChanged();
	}

	private void Refresh()
	{
		if (Player == null)
		{
			return;
		}

		Inventory inventory = Player.Inventory;
		InventoryItemSlot loaded = inventory.LoadedBolts;
		BoltsSlot.SetItem(loaded, loaded != null);
		foreach ((ItemSlotPanel panel, Place place) in _worn)
		{
			if (place.Equipment is not { } slot) continue;
			InventoryItemSlot entry = inventory.EquippedItems[slot];
			// A two-handed weapon fills both hands: the off hand shows it too, faded.
			bool isSecondHand = entry == null && slot == EquipmentSlot.ShieldHand && inventory.EquippedWeapon is { IsTwoHanded: true };
			if (isSecondHand)
			{
				entry = inventory.EquippedItems[EquipmentSlot.WeaponHand];
			}
			panel.SetItem(entry, entry != null);
			panel.Dimmed = isSecondHand;
		}

		// Gear first, then the bolt stacks, the loaded one lit like worn gear.
		List<InventoryItemSlot> gear = [.. inventory.Items.Where(entry => entry.Item is EquipableItem or CrossbowBolt)
			.OrderBy(entry => entry.Item is CrossbowBolt)];
		bool lostSelection = SyncSlots(GearGrid, gear.Count);
		for (int i = 0; i < gear.Count; i++)
		{
			GearGrid.GetChild<ItemSlotPanel>(i).SetItem(gear[i], inventory.IsEquipped(gear[i]) || ReferenceEquals(gear[i], loaded));
		}
		EmptyHint.Visible = gear.Count == 0;

		ApplyFitting();
		if (lostSelection)
		{
			(gear.Count > 0 ? GearGrid.GetChild<ItemSlotPanel>(gear.Count - 1) : MainHandSlot).FocusSlot();
		}
		Describe();
		EmitSignalPromptsChanged();
	}

	private void ApplyFitting()
	{
		Place? fitting = Fitting;
		GearHeading.Text = fitting?.Name ?? "Gear";
		foreach (ItemSlotPanel panel in GearGrid.GetChildren().OfType<ItemSlotPanel>())
		{
			panel.Dimmed = fitting is { } place && panel.Slot?.Item is { } item && !place.Fits(item);
		}
	}

	/// <summary>Names the selected item, or the empty slot stood on, with the item's lines beneath.</summary>
	private void Describe()
	{
		Item item = Selected?.Slot?.Item;
		if (item == null && Selected != null && _worn.TryGetValue(Selected, out Place place))
		{
			NameLabel.Text = place.Name;
			NameLabel.SelfModulate = EmptyTint;
			NameLabel.GetAncestorOrNull<AutoScrollViewport>()?.ResetScroll();
		}
		else
		{
			ShowName(NameLabel, item);
		}
		Details.SetItem(item, Player);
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
		var resistances = ResistanceRules.Elements.Select(element => (element, Resistance: stats.Resistance(element)))
			.Where(entry => entry.Resistance != 0).Select(entry => $"{entry.element} {StatModifier.FormatValue(entry.Resistance, isFraction: true)}").ToArray();
		ResistLabel.Text = resistances.Length > 0 ? string.Join("\n", resistances) : "—";
	}
}