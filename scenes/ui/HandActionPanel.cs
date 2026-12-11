using Godot;
using System;
using System.Linq;

[GlobalClass]
public partial class HandActionPanel : PanelContainer
{
	private EquipmentSlot _hand = EquipmentSlot.WeaponHand;
	[Export]
	public EquipmentSlot Hand
	{
		get => _hand;
		set
		{
			_hand = value;
			if (!IsNodeReady()) return;
			ConfigureHand();
			Refresh();
		}
	}
	/// <summary>The held item's icon; dimmed while the hand has nothing it can do.</summary>
	[Export] public ItemIcon Icon { get; set; }
	[Export] public KeyBinding FirstActionKey { get; set; }
	[Export] public KeyBinding SecondActionKey { get; set; }
	[Export] public ProgressBar FirstActionCooldownBar { get; set; }
	[Export] public ProgressBar SecondActionCooldownBar { get; set; }
	/// <summary>What the second action costs: a spell's mana, or the bolts a crossbow has left to fire.</summary>
	[Export] public Label CostLabel { get; set; }
	/// <summary>
	/// The effect icon of the bolt kind a crossbow's heavy shot fires, left of the bolts' count; hidden without a crossbow
	/// or bolts.
	/// </summary>
	[Export] public TextureRect AmmoIcon { get; set; }
	private static readonly Color DimmedColor = new(0.4f, 0.4f, 0.4f, 0.6f);

	private Control _touchSecondary;

	/// <summary>Uses the same equipped item and cooldowns with separately positioned touch targets.</summary>
	public void UseTouchPresentation(Control secondary = null)
	{
		_touchSecondary = secondary;
		FirstActionKey?.Hide();
		SecondActionKey?.Hide();
		if (FirstActionCooldownBar != null) MoveTouchCooldown(FirstActionCooldownBar, this);
		if (secondary != null && SecondActionCooldownBar != null)
			MoveTouchCooldown(SecondActionCooldownBar, secondary);
		Refresh();
	}

	private static void MoveTouchCooldown(ProgressBar bar, Control target)
	{
		// Keep the existing bar and its subscriptions. A plain Control keeps the panel from stretching it.
		var overlay = new Control { MouseFilter = MouseFilterEnum.Ignore };
		target.AddChild(overlay);
		overlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		bar.Reparent(overlay, false);
		bar.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom);
		bar.OffsetLeft = -20;
		bar.OffsetRight = 20;
		bar.OffsetTop = -15;
		bar.OffsetBottom = -10;
	}

	private Player _player;
	private Action _unsubscribePlayer = () => { };
	private bool _secondaryOnCooldown;
	private bool _offhandOnCooldown;

	public override void _Ready()
	{
		ConfigureHand();

		this.SubscribeUntilExit(
			SignalBus.Instance,
			sb => sb.PlayerSpawned += OnPlayerSpawned,
			sb => sb.PlayerSpawned -= OnPlayerSpawned);
		this.SubscribeUntilExit(
			SignalBus.Instance,
			sb => sb.CooldownUpdated += OnCooldownUpdated,
			sb => sb.CooldownUpdated -= OnCooldownUpdated);
		this.SubscribeUntilExit(
			SignalBus.Instance,
			sb => sb.PlayerActionSlotChanged += OnPlayerActionSlotChanged,
			sb => sb.PlayerActionSlotChanged -= OnPlayerActionSlotChanged);

		var player = GetTree()?.GetNodesInGroup("player").OfType<Player>().FirstOrDefault();
		if (player != null)
		{
			BindPlayer(player);
		}
		else
		{
			Refresh();
		}
	}

	private void ConfigureHand()
	{
		if (FirstActionKey != null)
		{
			FirstActionKey.ActionBinding = Hand == EquipmentSlot.WeaponHand ? "primary_action" : "offhand_action";
		}
		if (SecondActionKey != null)
		{
			SecondActionKey.ActionBinding = Hand == EquipmentSlot.WeaponHand ? "secondary_action" : "";
			SecondActionKey.Visible = Hand == EquipmentSlot.WeaponHand && _touchSecondary == null;
		}
		if (SecondActionCooldownBar != null)
		{
			SecondActionCooldownBar.Visible = Hand == EquipmentSlot.WeaponHand;
		}
	}

	private void OnPlayerSpawned(Player player) => BindPlayer(player);

	public void BindPlayer(Player player)
	{
		_unsubscribePlayer();
		_unsubscribePlayer = () => { };
		_player = player;
		if (player?.Inventory != null)
		{
			var inv = player.Inventory;
			var mana = player.ManaComponent;
			// Every change to the pack raises Changed: equipping, and loading, firing and picking up bolts. A change inside an
			// equipped item raises only EquippedItemChanged.
			var changed = this.SubscribeUntilExit(inv, i => i.Changed += Refresh, i => i.Changed -= Refresh);
			var itemChanged = this.SubscribeUntilExit(inv, i => i.EquippedItemChanged += OnEquippedItemChanged, i => i.EquippedItemChanged -= OnEquippedItemChanged);
			Action manaChanged = mana != null
				? this.SubscribeUntilExit(mana, m => m.ManaChanged += OnManaChanged, m => m.ManaChanged -= OnManaChanged)
				: () => { };
			_unsubscribePlayer = () =>
			{
				changed();
				itemChanged();
				manaChanged();
			};
		}
		Refresh();
	}

	private void OnEquippedItemChanged(EquipableItem item) => Refresh();
	private void OnManaChanged(float current, float max) => Refresh();

	private void OnPlayerActionSlotChanged(int slotIndex, ActionSlot slot)
	{
		if (Hand == EquipmentSlot.WeaponHand && (slotIndex == ActionManager.PrimarySlotIndex || slotIndex == ActionManager.SecondarySlotIndex))
		{
			Refresh();
		}
		else if (Hand == EquipmentSlot.ShieldHand && slotIndex == ActionManager.OffhandSlotIndex)
		{
			Refresh();
		}
	}

	private void OnCooldownUpdated(int slotIndex, float remainingTime, float totalTime)
	{
		if (Hand == EquipmentSlot.WeaponHand)
		{
			if (slotIndex != ActionManager.PrimarySlotIndex && slotIndex != ActionManager.SecondarySlotIndex) return;
			float pct = totalTime > 0 ? 100f * remainingTime / totalTime : 0f;
			if (slotIndex == ActionManager.PrimarySlotIndex)
			{
				if (FirstActionCooldownBar != null) FirstActionCooldownBar.Value = pct;
			}
			else
			{
				if (SecondActionCooldownBar != null) SecondActionCooldownBar.Value = pct;
				bool wasCooldown = _secondaryOnCooldown;
				_secondaryOnCooldown = remainingTime > 0;
				if (wasCooldown != _secondaryOnCooldown) Refresh();
			}
		}
		else if (Hand == EquipmentSlot.ShieldHand)
		{
			if (slotIndex != ActionManager.OffhandSlotIndex) return;
			float pct = totalTime > 0 ? 100f * remainingTime / totalTime : 0f;
			if (FirstActionCooldownBar != null) FirstActionCooldownBar.Value = pct;
			bool wasCooldown = _offhandOnCooldown;
			_offhandOnCooldown = remainingTime > 0;
			if (wasCooldown != _offhandOnCooldown) Refresh();
		}
	}

	public void Refresh()
	{
		if (!IsNodeReady()) return;

		Item displayedItem = null;
		if (_player?.Inventory != null)
		{
			if (Hand == EquipmentSlot.WeaponHand)
			{
				displayedItem = _player.Inventory.EquippedWeapon;
			}
			else
			{
				Weapon weapon = _player.Inventory.EquippedWeapon;
				if (weapon != null && weapon.IsTwoHanded)
				{
					// Two-handed equipment projected into off hand
					displayedItem = weapon;
				}
				else if (_player.Inventory.EquippedItems.TryGetValue(EquipmentSlot.ShieldHand, out var shieldSlot))
				{
					displayedItem = shieldSlot?.Item;
				}
			}
		}

		if (Icon != null)
		{
			Icon.Preview.Scene = displayedItem != null ? ItemIdentity.ResolveScene(displayedItem) : null;
			Icon.Preview.Diagonal = displayedItem is Weapon or Armor;
			Icon.Filled = displayedItem != null;
		}

		if (Hand == EquipmentSlot.WeaponHand)
		{
			RefreshMainHand();
		}
		else
		{
			RefreshOffHand(displayedItem);
		}
	}

	private void RefreshMainHand()
	{
		if (Icon != null)
		{
			Icon.Modulate = (_player != null && _player.IsDead) ? DimmedColor : Colors.White;
		}

		if (FirstActionKey != null)
		{
			FirstActionKey.IsDisabled = _player == null || _player.IsDead;
		}

		ActionSlot secondarySlot = _player?.ActionManager?.SecondaryTechniqueSlot;
		IPlayerAction secondaryAction = secondarySlot?.AssignedAction;
		float manaCost = ManaCost(secondaryAction, out bool canAfford);
		InventoryItemSlot bolts = secondaryAction is BoltShotAction ? _player?.Inventory?.LoadedBolts : null;
		bool loaded = secondaryAction is not BoltShotAction || bolts != null;

		if (SecondActionKey != null)
		{
			SecondActionKey.IsDisabled = secondaryAction == null || !canAfford || !loaded || _secondaryOnCooldown || (_player != null && _player.IsDead);
		}

		if (_touchSecondary != null)
			_touchSecondary.Modulate = SecondActionKey?.IsDisabled == true ? DimmedColor : Colors.White;

		if (bolts != null)
		{
			ShowBolts(bolts);
		}
		else
		{
			ShowManaCost(secondaryAction, manaCost, canAfford);
		}
	}

	/// <summary>Shows the loaded bolt kind's effect icon and how many are left.</summary>
	private void ShowBolts(InventoryItemSlot bolts)
	{
		ShowAmmo(bolts.Item);
		if (CostLabel != null)
		{
			CostLabel.Text = bolts.Quantity.ToString();
			CostLabel.SelfModulate = Colors.White;
		}
	}

	private void RefreshOffHand(Item displayedItem)
	{
		bool hasGuard = _player?.GuardComponent?.HasGuard == true;

		ActionSlot offhandSlot = _player?.ActionManager?.OffhandActionSlot;
		IPlayerAction offhandAction = offhandSlot?.AssignedAction;
		float manaCost = ManaCost(offhandAction, out bool canAfford);

		bool actionAvailable = false;
		bool panelDimmed = false;

		if (offhandAction != null)
		{
			// Off-hand spell action (e.g. wand in Slice 2)
			actionAvailable = canAfford && !_offhandOnCooldown && (_player == null || !_player.IsDead);
			panelDimmed = !canAfford || _offhandOnCooldown;
		}
		else if (hasGuard)
		{
			// Guard action available (shield, weapon guard, or fallback innate guard)
			actionAvailable = _player == null || !_player.IsDead;
			panelDimmed = false;
		}
		else
		{
			actionAvailable = false;
			panelDimmed = displayedItem != null;
		}

		if (Icon != null)
		{
			Icon.Modulate = panelDimmed ? DimmedColor : Colors.White;
		}

		if (FirstActionKey != null)
		{
			FirstActionKey.IsDisabled = !actionAvailable;
		}

		ShowManaCost(offhandAction, manaCost, canAfford);
	}

	/// <summary>A spell action's mana per cast, 0 for any other action, and whether the pool can pay it now.</summary>
	private float ManaCost(IPlayerAction action, out bool canAfford)
	{
		float manaCost = (action as SpellCastAction)?.ManaCost ?? 0;
		canAfford = _player?.ManaComponent?.CanSpend(manaCost) ?? manaCost == 0;
		return manaCost;
	}

	/// <summary>
	/// Labels a spell's mana cost, dimmed while the pool cannot pay it, beside its wand's or staff's spell badge; empty for
	/// an action without one.
	/// </summary>
	private void ShowManaCost(IPlayerAction action, float manaCost, bool canAfford)
	{
		ShowAmmo((action as SpellCastAction)?.Focus);
		if (CostLabel == null) return;
		CostLabel.Text = manaCost > 0 ? manaCost.ToString("0") : "";
		CostLabel.SelfModulate = canAfford ? GamePalette.ManaText : DimmedColor;
	}

	/// <summary>Shows <paramref name="item"/>'s effect icon beside the count: a bolt's effect, a spell weapon's badge.</summary>
	private void ShowAmmo(Item item)
	{
		if (AmmoIcon == null) return;
		AmmoIcon.ShowEffectIcon(item);
	}
}