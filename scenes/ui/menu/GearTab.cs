using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The run menu's Gear tab: what the hero wears on the left, the hero wearing it in the middle, and every wearable
/// thing in the pack on the right. Standing on a worn slot dims the gear that does not fit it. Choosing an empty slot
/// moves to the first thing that does, and gear equipped from there goes into that slot; otherwise gear goes where it
/// belongs, a hand item to the main hand unless the off hand is asked for. The hero is a <see cref="HeroShowcase"/>
/// on the run's inventory, so it changes as gear does. Above each hand sits what feeds its special
/// (<see cref="Inventory.LoadOf"/>), shown while the hand's weapon takes one: a crossbow's loaded bolts, the crystal of a
/// wand or staff. Bolt stacks and crystals join the list, so switching a load works like changing gear: choose the slot
/// above the hand, then Load another stack or Socket another crystal.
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
	/// <summary>What feeds the main hand's special: a crossbow's loaded bolts, or the crystal in its wand or staff.</summary>
	[Export] public ItemSlotPanel MainLoadSlot { get; set; }
	/// <summary>What feeds the off hand's special: the crystal in an off-hand wand.</summary>
	[Export] public ItemSlotPanel OffLoadSlot { get; set; }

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

	/// <summary>What a worn slot holds: the gear of its equipment slot, or, for a load, what feeds that hand's special.</summary>
	private readonly record struct Place(EquipmentSlot Slot, bool IsLoad = false);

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
		_worn[MainLoadSlot] = new(EquipmentSlot.WeaponHand, IsLoad: true);
		_worn[OffLoadSlot] = new(EquipmentSlot.ShieldHand, IsLoad: true);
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
			// An empty worn slot chooses what goes in it, and a load moves on to the others that fit.
			if (Selected.Slot is not { Item: not null } entry || IsLoadSlot(Selected))
			{
				if (FirstFitting() != null)
				{
					yield return new MenuPrompt(IsLoadSlot(Selected) ? "Switch" : "Choose", Accept);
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
		// An empty worn slot, or a load: on to the first thing in the pack that fits it, which then goes into it.
		InventoryItemSlot entry = Selected.Slot;
		if (action == Accept && (entry == null || IsLoadSlot(Selected)))
		{
			if (FirstFitting() is { } first)
			{
				_filling = Fitting;
				first.FocusSlot();
			}
		}
		else if (action == Accept)
		{
			ToggleEquip(entry, _filling?.Slot);
		}
		else if (entry != null)
		{
			InvokeCommon(action, entry);
		}
	}

	/// <summary>The first thing in the list that fits the slot stood on or being filled and is not already worn or loaded.</summary>
	private ItemSlotPanel FirstFitting() => Fitting is not { } place ? null : GearGrid.GetChildren().OfType<ItemSlotPanel>()
		.FirstOrDefault(panel => panel.Slot?.Item is { } item && Fits(place, item) && !panel.IsEquipped);

	private bool IsLoadSlot(ItemSlotPanel panel) => _worn.TryGetValue(panel, out Place place) && place.IsLoad;

	/// <summary>The weapon in a load's hand when it takes a load; the load's slot shows only then.</summary>
	private Weapon LoadTaker(Place place) =>
		place.IsLoad && Player.Inventory.EquippedItems[place.Slot]?.Item is Weapon { LoadName: not null } weapon ? weapon : null;

	/// <summary>Whether <paramref name="item"/> can go into <paramref name="place"/>: gear its slot fits, a load its hand's weapon takes.</summary>
	private bool Fits(Place place, Item item) => place.IsLoad
		? LoadTaker(place)?.Accepts(item) == true
		: item is EquipableItem gear && Inventory.Fits(gear, place.Slot);

	/// <summary>
	/// What feeds <paramref name="taker"/>'s special: the hero's loaded bolts for a crossbow, or the crystal a wand or staff
	/// holds, in an entry of its own outside the pack.
	/// </summary>
	private InventoryItemSlot LoadIn(Weapon taker) => taker switch
	{
		MagicStaff staff => new InventoryItemSlot { Item = staff.Crystal },
		RangedWeapon => Player.Inventory.LoadedBolts,
		_ => null,
	};

	/// <summary>The slot's name, or what the hand's weapon takes ("Bolts", "Crystal").</summary>
	private string PlaceName(Place place) => place.IsLoad ? LoadTaker(place)?.LoadName ?? "" : SlotNames[place.Slot];

	protected override void Select(ItemSlotPanel panel)
	{
		base.Select(panel);
		// Filling a slot lasts only while the selection stays on gear in the list that fits it.
		if (_filling is { } place && (_worn.ContainsKey(panel) || panel.Slot?.Item is not { } item || !Fits(place, item)))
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
		foreach ((ItemSlotPanel panel, Place place) in _worn)
		{
			EquipmentSlot slot = place.Slot;
			if (place.IsLoad)
			{
				// The slot keeps its place in the grid while hidden, so the worn slots never shift.
				Weapon taker = LoadTaker(place);
				panel.Visible = taker != null;
				InventoryItemSlot load = LoadIn(taker);
				panel.SetItem(load, load != null);
				continue;
			}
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

		// Gear first, then the bolt stacks, the loaded one lit like worn gear, then the crystals.
		List<InventoryItemSlot> gear = [.. inventory.Items.Where(entry => entry.Item is EquipableItem || IsLoad(entry.Item))
			.OrderBy(entry => entry.Item switch { EquipableItem => 0, CrossbowBolt => 1, _ => 2 })];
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
		GearHeading.Text = fitting is { } heading ? PlaceName(heading) : "Gear";
		foreach (ItemSlotPanel panel in GearGrid.GetChildren().OfType<ItemSlotPanel>())
		{
			panel.Dimmed = fitting is { } place && panel.Slot?.Item is { } item && !Fits(place, item);
		}
	}

	/// <summary>Names the selected item, or the empty slot stood on, with the item's lines beneath.</summary>
	private void Describe()
	{
		Item item = Selected?.Slot?.Item;
		Place? place = Selected != null && _worn.TryGetValue(Selected, out Place worn) ? worn : null;
		if (item == null && place is { } empty)
		{
			NameLabel.Text = PlaceName(empty);
			NameLabel.SelfModulate = EmptyTint;
			NameLabel.GetAncestorOrNull<AutoScrollViewport>()?.ResetScroll();
		}
		else
		{
			ShowName(NameLabel, item);
		}
		// A crystal above a hand reads at that hand's wand or staff.
		Details.SetItem(item, Player, place is { } at ? LoadTaker(at) as MagicStaff : null);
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