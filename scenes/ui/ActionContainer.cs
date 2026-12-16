using Godot;
using System;
using System.Linq;

public partial class ActionContainer : RoundSlot
{
	[Export] public int Slot { get; set; }
	[Export]
	public string ActionBinding
	{
		get;
		set
		{
			field = value;
			if (IsNodeReady()) { Shortcut.ActionBinding = value; }
		}
	}
	[Export]
	public PackedScene PreviewScene
	{
		get;
		set
		{
			field = value;
			if (IsNodeReady()) Icon.Preview.Scene = value;
		}
	}

	/// <summary>Touch slots share the desktop item state and use the slot itself as the affordance.</summary>
	public void UseTouchPresentation()
	{
		Shortcut.Hide();
		MouseFilter = MouseFilterEnum.Ignore;
	}

	[Export] public RadialCooldown Cooldown { get; set; }
	[Export] public KeyBinding Shortcut { get; set; }
	[Export] public ItemIcon Icon { get; set; }
	[Export] public ItemSlotOverlay Overlay { get; set; }
	private ActionSlot _actionSlot;
	private Player _player;
	private ManaComponent _mana;
	private Action _unsubscribeMana = () => { };

	public override void _Ready()
	{
		Shortcut.ActionBinding = ActionBinding;
		Shortcut.IsDisabled = true;

		Icon.Preview.Scene = PreviewScene;
		Icon.Filled = PreviewScene != null;

		this.SubscribeUntilExit(
			SignalBus.Instance,
			signalBus => signalBus.ItemIdentified += OnItemIdentified,
			signalBus => signalBus.ItemIdentified -= OnItemIdentified);
		this.SubscribeUntilExit(
			SignalBus.Instance,
			signalBus => signalBus.PlayerActionSlotChanged += OnActionSlotChanged,
			signalBus => signalBus.PlayerActionSlotChanged -= OnActionSlotChanged);
		this.SubscribeUntilExit(
			SignalBus.Instance,
			signalBus => signalBus.CooldownUpdated += OnCooldownUpdated,
			signalBus => signalBus.CooldownUpdated -= OnCooldownUpdated);
		this.SubscribeUntilExit(
			SignalBus.Instance,
			signalBus => signalBus.PlayerSpawned += OnPlayerSpawned,
			signalBus => signalBus.PlayerSpawned -= OnPlayerSpawned);

		var player = GetTree()?.GetNodesInGroup("player").OfType<Player>().FirstOrDefault();
		if (player != null)
		{
			OnPlayerSpawned(player);
		}

		OnCooldownUpdated(Slot, 0, 0);
	}

	private void OnPlayerSpawned(Player player)
	{
		_player = player;
		// A spell slot dims while the pool cannot pay for it, so it follows the player's mana.
		_unsubscribeMana();
		_mana = player?.ManaComponent;
		_unsubscribeMana = this.SubscribeUntilExit(_mana, m => m.ManaChanged += OnManaChanged, m => m.ManaChanged -= OnManaChanged);

		var actionSlot = player?.ActionManager?.GetActionSlot(Slot);
		if (actionSlot != null)
		{
			OnActionSlotChanged(Slot, actionSlot);
		}
	}

	private void OnActionSlotChanged(int slotIndex, ActionSlot action)
	{
		if (slotIndex != Slot) return;
		_actionSlot = action;
		// Attack actions (a weapon, or its martial technique) preview the weapon, which lies diagonally like in the inventory.
		Icon.Preview.Diagonal = action?.AssignedAction is ICombatAttackAction;
		// The preview scene is already the run appearance model (see PlayerQuickItemController).
		Icon.Preview.Scene = action?.PreviewScene;
		Icon.Filled = action?.PreviewScene != null;
		Overlay.ShowItem(action?.AssignedAction as Item, action?.Quantity ?? 0);
		RefreshAvailability();
	}

	/// <summary>Learning from another stack or size leaves this slot's assignment and quantity unchanged.</summary>
	private void OnItemIdentified(string typeId)
	{
		if (_actionSlot?.AssignedAction is ConsumableItem item && item.TypeId == typeId)
			Overlay.ShowItem(item, _actionSlot.Quantity);
	}

	private void OnManaChanged(float currentMana, float maxMana)
	{
		if (_actionSlot?.AssignedAction is SpellCastAction) RefreshAvailability();
	}

	private void RefreshAvailability()
	{
		IPlayerAction assigned = _actionSlot?.AssignedAction;
		bool depleted = assigned != null && (_actionSlot.Quantity == 0 || !CanAfford(assigned, _player));
		Icon.Modulate = depleted ? DimmedColor : Colors.White;
		Overlay.EffectIcon.Modulate = Icon.Modulate;
		Shortcut.IsDisabled = Slot != ActionManager.PrimarySlotIndex && (assigned == null || depleted);
		MouseDefaultCursorShape = !UiScale.TouchEnabled && assigned != null ? CursorShape.PointingHand : CursorShape.Arrow;
	}

	private void OnCooldownUpdated(int slotIndex, float remainingTime, float totalTime)
	{
		if (slotIndex == Slot)
		{
			Cooldown.UpdateTime(remainingTime, totalTime);
		}
	}

	public override void _GuiInput(InputEvent @event)
	{
		if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb
			&& mb.Device != -1
			&& !UiScale.TouchEnabled)
		{
			_player?.InputController?.TryUseQuickSlot(Slot);
			AcceptEvent();
		}
	}
}