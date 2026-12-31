using Godot;
using System;
using System.Linq;

/// <summary>
/// A round action slot of the HUD. The main hand's shows its weapon, for the attack (J) and the technique (K). The off
/// hand's belongs to the class: it shows the class move's glyph on L whatever the hand holds, or the wand that casts there
/// instead (<see cref="Inventory.AllowsOffhandWands"/>).
/// </summary>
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
	/// <summary>
	/// The held item's icon; dimmed while the hand has nothing it can do. A main hand holding nothing shows the empty hand,
	/// faded.
	/// </summary>
	[Export] public ItemIcon Icon { get; set; }
	/// <summary>The hero's empty right hand, shown by the main hand while it holds nothing (it still punches and slams).</summary>
	[Export] public PackedScene EmptyMainHand { get; set; }
	/// <summary>The class move's glyph, in the item icon's place.</summary>
	[Export] public TextureRect ClassGlyph { get; set; }
	/// <summary>
	/// How large the empty hand is framed, as a share of an item's size. Items fill their slot to read at a glance; a hand
	/// that large crowds the slot it only marks as free.
	/// </summary>
	[Export(PropertyHint.Range, "0.3,1,0.01")] public float EmptyHandSize { get; set; } = 0.72f;
	/// <summary>
	/// The glyphs of the touch technique button, which has no item to show. The main hand's slot needs none: the item, or the
	/// empty hand, says what the hand does.
	/// </summary>
	[Export] public ActionGlyphProfile Glyphs { get; set; }
	[Export] public KeyBinding FirstActionKey { get; set; }
	[Export] public KeyBinding SecondActionKey { get; set; }
	[Export] public RadialCooldown Cooldown { get; set; }
	/// <summary>Only ammunition has a numeric count. Spells keep their element and shape badge.</summary>
	[Export] public ItemSlotOverlay Overlay { get; set; }

	private const float UpgradeFlashScale = 1.7f, UpgradeFlashSeconds = 1.2f;
	/// <summary>Overbright: it lifts the glyph's gold toward white.</summary>
	private static readonly Color UpgradeFlashColor = new(2.4f, 2.4f, 2.4f);
	private Tween _upgradeFlash;

	private RoundSlot _touchSecondary;
	private TextureRect _touchSecondaryGlyph;
	/// <summary>Whether the slot shows an empty hand; set by <see cref="Refresh"/>.</summary>
	private bool _showsFaded;
	/// <summary>The icon's authored framing, which items keep.</summary>
	private float _itemPadding;

	/// <summary>
	/// Uses the same equipped item and cooldowns with separately positioned touch targets. The main hand's technique gets
	/// its own button, <paramref name="secondary"/>, showing the technique's glyph in <paramref name="secondaryGlyph"/>.
	/// </summary>
	public void UseTouchPresentation(RoundSlot secondary = null, TextureRect secondaryGlyph = null)
	{
		_touchSecondary = secondary;
		_touchSecondaryGlyph = secondaryGlyph;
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
		? ActionManager.SecondarySlotIndex : ActionManager.ClassActionSlotIndex;

	public override void _Ready()
	{
		if (Icon != null) _itemPadding = Icon.Preview.Padding;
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
		this.SubscribeUntilExit(
			SignalBus.Instance,
			sb => sb.ClassMoveUpgraded += OnClassMoveUpgraded,
			sb => sb.ClassMoveUpgraded -= OnClassMoveUpgraded);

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
			FirstActionKey.ActionBinding = Hand == EquipmentSlot.WeaponHand ? "primary_action" : "class_action";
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

	/// <summary>The glyph swells and flares once, so the player looks at the move that just improved.</summary>
	private void OnClassMoveUpgraded(string line)
	{
		if (ClassGlyph?.Texture == null) return;
		_upgradeFlash?.Kill();
		ClassGlyph.PivotOffset = ClassGlyph.Size / 2;
		ClassGlyph.Scale = Vector2.One * UpgradeFlashScale;
		ClassGlyph.SelfModulate = UpgradeFlashColor;
		_upgradeFlash = CreateTween().SetParallel().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
		_upgradeFlash.TweenProperty(ClassGlyph, "scale", Vector2.One, UpgradeFlashSeconds);
		_upgradeFlash.TweenProperty(ClassGlyph, "self_modulate", Colors.White, UpgradeFlashSeconds);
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
		// The primary and technique share a weapon. Mark only the binding that owns the timer: K's there, L's here.
		bool recharging = remaining > 0, main = Hand == EquipmentSlot.WeaponHand;
		if (FirstActionKey != null) FirstActionKey.Recharging = !main && recharging;
		if (SecondActionKey != null) SecondActionKey.Recharging = main && recharging;
		if (ClassGlyph != null) ClassGlyph.Modulate = !main && recharging ? DimmedColor : Colors.White;
	}

	public void Refresh()
	{
		if (!IsNodeReady()) return;

		var action = TimedAction;
		// L is the class's own move unless an off-hand wand casts there.
		Texture2D glyph = action is ClassActionComponent move ? move.Action?.Glyph : null;
		if (ClassGlyph != null) ClassGlyph.Texture = glyph;
		Item displayedItem = Hand == EquipmentSlot.WeaponHand ? _player?.Inventory?.EquippedWeapon
			: action is SpellCastAction ? _player?.Inventory?.EquippedOffhandWeapon : null;
		_showsFaded = Hand == EquipmentSlot.WeaponHand && displayedItem == null;
		if (Icon != null)
		{
			// Framed before the model changes, so the new model renders once at its size.
			Icon.Preview.Padding = _showsFaded ? _itemPadding / EmptyHandSize : _itemPadding;
			Icon.Preview.Scene = _showsFaded ? EmptyMainHand : displayedItem != null ? ItemIdentity.ResolveScene(displayedItem) : null;
			Icon.Preview.Diagonal = displayedItem is Weapon or Armor;
			Icon.Filled = Icon.Preview.Scene != null || glyph != null;
		}

		var bolts = action is BoltShotAction && Hand == EquipmentSlot.WeaponHand ? _player?.Inventory?.LoadedBolts : null;
		// Loaded ammunition takes priority over the crossbow's own damage bonus.
		Overlay.ShowItem(bolts?.Item ?? displayedItem, bolts?.Quantity ?? 0);
		if (Hand == EquipmentSlot.WeaponHand && _touchSecondaryGlyph != null) _touchSecondaryGlyph.Texture = Glyphs?.For(action);
		RefreshAvailability(action, bolts);
	}

	private void RefreshAvailability(IPlayerAction action, InventoryItemSlot bolts)
	{
		bool dead = _player?.IsDead == true;
		bool affordable = CanAfford(action, _player);
		if (Hand == EquipmentSlot.WeaponHand)
		{
			if (Icon != null) Icon.Modulate = (dead ? DimmedColor : Colors.White) * (_showsFaded ? FadedColor : Colors.White);
			if (FirstActionKey != null) FirstActionKey.IsDisabled = _player == null || dead;
			bool disabled = dead || action == null || !affordable || (action is BoltShotAction && bolts == null);
			if (SecondActionKey != null) SecondActionKey.IsDisabled = disabled;
			if (_touchSecondary != null) _touchSecondary.Dimmed = disabled;
			return;
		}

		bool usable = affordable && action is SpellCastAction or ClassActionComponent { Action: not null };
		if (Icon != null) Icon.Modulate = usable ? Colors.White : DimmedColor;
		if (FirstActionKey != null) FirstActionKey.IsDisabled = dead || !usable;
	}
}