using Godot;
using System;
using System.Linq;

[GlobalClass]
public partial class HandActionPanel : RoundSlot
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
	[Export] public RadialCooldown Cooldown { get; set; }
	/// <summary>Only ammunition has a numeric count. Spells keep their element and shape badge.</summary>
	[Export] public Label BoltCount { get; set; }
	[Export] public TextureRect EffectIcon { get; set; }

	private Control _touchSecondary;

	/// <summary>Uses the same equipped item and cooldowns with separately positioned touch targets.</summary>
	public void UseTouchPresentation(Control secondary = null)
	{
		_touchSecondary = secondary;
		MouseFilter = MouseFilterEnum.Ignore;
		FirstActionKey?.Hide();
		SecondActionKey?.Hide();
		if (secondary != null)
		{
			Cooldown.Reparent(secondary, false);
			secondary.MoveChild(Cooldown, 0);
		}
		Refresh();
	}

	private Player _player;
	private Action _unsubscribePlayer = () => { };
	private int TimedSlot => Hand == EquipmentSlot.WeaponHand
		? ActionManager.SecondarySlotIndex : ActionManager.OffhandSlotIndex;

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
		RefreshCooldown(0, 0);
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
	private void OnManaChanged(float current, float max)
	{
		// Regeneration changes affordability, never the preview, effect badge or count.
		if (TimedAction is SpellCastAction spell) RefreshAvailability(spell, null);
	}

	private IPlayerAction TimedAction => _player?.ActionManager?.GetAction(TimedSlot);

	private void OnPlayerActionSlotChanged(int slotIndex, ActionSlot slot)
	{
		if (slotIndex == TimedSlot) RefreshCooldown((float)slot.RemainingTime, (float)slot.TotalDuration);
		else if (Hand != EquipmentSlot.WeaponHand || slotIndex != ActionManager.PrimarySlotIndex) return;
		Refresh();
	}

	private void OnCooldownUpdated(int slotIndex, float remainingTime, float totalTime)
	{
		if (slotIndex == TimedSlot) RefreshCooldown(remainingTime, totalTime);
	}

	private void RefreshCooldown(float remaining, float total)
	{
		Cooldown.UpdateTime(remaining, total);
		// The primary and technique share a weapon. Mark only the binding that owns the timer.
		if (SecondActionKey != null) SecondActionKey.Recharging = Hand == EquipmentSlot.WeaponHand && remaining > 0;
	}

	public void Refresh()
	{
		if (!IsNodeReady()) return;

		Item displayedItem = DisplayedItem;
		if (Icon != null)
		{
			Icon.Preview.Scene = displayedItem != null ? ItemIdentity.ResolveScene(displayedItem) : null;
			Icon.Preview.Diagonal = displayedItem is Weapon or Armor;
			Icon.Filled = displayedItem != null;
		}

		var action = TimedAction;
		var bolts = action is BoltShotAction && Hand == EquipmentSlot.WeaponHand ? _player?.Inventory?.LoadedBolts : null;
		ShowEffect(action, bolts);
		RefreshAvailability(action, bolts);
	}

	private Item DisplayedItem
	{
		get
		{
			if (_player?.Inventory is not { } inventory) return null;
			var weapon = inventory.EquippedWeapon;
			if (Hand == EquipmentSlot.WeaponHand || weapon?.IsTwoHanded == true) return weapon;
			return inventory.EquippedItems.TryGetValue(EquipmentSlot.ShieldHand, out var slot) ? slot?.Item : null;
		}
	}

	private void RefreshAvailability(IPlayerAction action, InventoryItemSlot bolts)
	{
		bool dead = _player?.IsDead == true;
		bool affordable = CanAfford(action, _player?.ManaComponent);
		if (Hand == EquipmentSlot.WeaponHand)
		{
			if (Icon != null) Icon.Modulate = dead ? DimmedColor : Colors.White;
			if (FirstActionKey != null) FirstActionKey.IsDisabled = _player == null || dead;
			bool disabled = dead || action == null || !affordable || (action is BoltShotAction && bolts == null);
			if (SecondActionKey != null) SecondActionKey.IsDisabled = disabled;
			if (_touchSecondary != null) _touchSecondary.Modulate = disabled ? DimmedColor : Colors.White;
			return;
		}

		bool usable = action != null ? affordable : _player?.GuardComponent?.HasGuard == true;
		bool dim = !usable && (action != null || DisplayedItem != null);
		if (Icon != null) Icon.Modulate = dim ? DimmedColor : Colors.White;
		if (FirstActionKey != null) FirstActionKey.IsDisabled = dead || !usable;
	}

	private void ShowEffect(IPlayerAction action, InventoryItemSlot bolts = null)
	{
		EffectIcon?.ShowEffectIcon(bolts?.Item ?? (action as SpellCastAction)?.Focus);
		if (BoltCount == null) return;
		BoltCount.Visible = bolts != null;
		BoltCount.Text = bolts?.Quantity.ToString() ?? "";
	}
}