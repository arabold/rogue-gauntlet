using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Handles inventory side effects for a player actor.
/// </summary>
public partial class PlayerInventoryController : Node
{
	[Signal] public delegate void CursedItemEquippedEventHandler(EquipableItem item);

	[Export] public Player Player { get; set; }
	/// <summary>The player's runtime inventory, injected by <see cref="Player"/> when it creates the copy.</summary>
	public Inventory Inventory { get; set; }
	[Export] public ActionManager ActionManager { get; set; }
	[Export] public PlayerStatsController StatsController { get; set; }
	/// <summary>The level the player is in: runtime context, resolved from the tree on entry rather than authored.</summary>
	public Level Level { get; private set; }
	[Export] public PackedScene LootableItemScene { get; set; }
	/// <summary>
	/// Pulls loose loot within a pickup's magnet radius toward the player. Off, loot stays where it lies until the player
	/// walks onto it; the debug menu's Hero tool switches it to stage pickups beside the hero.
	/// </summary>
	[Export] public bool AttractsLoot { get; set; } = true;

	private readonly HashSet<InventoryItemSlot> _reservedSlots = new();
	private ulong _itemUseGeneration = 0;
	private int _suppressBroadcastDepth;

	public bool IsItemUseChannelActive => _reservedSlots.Count > 0;

	public override void _EnterTree() => Level = this.GetAncestorOrNull<Level>();

	public override void _Ready()
	{
		this.SubscribeUntilExit(
			Inventory,
			inventory => inventory.ItemEquipped += OnItemEquipped,
			inventory => inventory.ItemEquipped -= OnItemEquipped);
		this.SubscribeUntilExit(
			Inventory,
			inventory => inventory.ItemUnequipped += OnItemUnequipped,
			inventory => inventory.ItemUnequipped -= OnItemUnequipped);
		this.SubscribeUntilExit(
			Inventory,
			inventory => inventory.ItemDestroyed += OnItemDestroyed,
			inventory => inventory.ItemDestroyed -= OnItemDestroyed);
		this.SubscribeUntilExit(
			Inventory,
			inventory => inventory.EquippedItemChanged += OnEquippedItemChanged,
			inventory => inventory.EquippedItemChanged -= OnEquippedItemChanged);
	}

	/// <summary>Reading a targeted scroll far enough to pick a target reveals its type, even if the player then cancels.</summary>
	public void BeginTargeting(Scroll scroll) => IdentifyItemType(scroll, IdentificationSource.Use);

	/// <summary>Records the item's hidden type with the run its names read from (<see cref="ItemIdentity.RunFor"/>).</summary>
	private void IdentifyItemType(Item item, IdentificationSource source) =>
		ItemIdentity.RunFor(Level)?.IdentifyItemType(item, source);

	/// <summary>Suppresses equipment log broadcasts and equip feedback while applying initial or restored gear.</summary>
	public IDisposable SuppressEquipmentBroadcasts()
	{
		_suppressBroadcastDepth++;
		return new BroadcastSuppressionScope(this);
	}

	private sealed class BroadcastSuppressionScope(PlayerInventoryController controller) : IDisposable
	{
		public void Dispose() => controller._suppressBroadcastDepth--;
	}

	public void AutoEquipItems()
	{
		using var _ = SuppressEquipmentBroadcasts();
		Inventory.EquipAll();
		RefreshClassAction();
	}

	/// <summary>
	/// Puts the hero's class move on L whatever the hands hold, except that a wand in the off hand casts its spell there
	/// while such wands are allowed (<see cref="Inventory.AllowsOffhandWands"/>). A move already there keeps running.
	/// </summary>
	private void RefreshClassAction()
	{
		if (ActionManager == null) return;
		if (Inventory.AllowsOffhandWands && Inventory.EquippedItems[EquipmentSlot.ShieldHand]?.Item is MagicStaff wand)
			ActionManager.AssignClassAction(new SpellCastAction(wand, EquipmentSlot.ShieldHand), wand.Scene);
		else
			ActionManager.AssignClassAction(Player.ClassAction, null);
	}

	public bool IsCommittingItemOperation { get; private set; }
	public string LastOperationMessage { get; private set; } = "";

	private ItemOperationResult Report(ItemFailure failure)
	{
		LastOperationMessage = Describe(failure);
		return new(failure);
	}

	/// <summary>What the hero is told when an item operation fails this way; empty for success.</summary>
	public static string Describe(ItemFailure failure) => failure switch
	{
		ItemFailure.None => "",
		ItemFailure.NotAnUpgrade => "Your backpack already holds as much or more.",
		ItemFailure.InsufficientSpace => "Backpack full. Make room or combine supplies.",
		ItemFailure.WorldUnavailable => "Cannot drop an item here.",
		ItemFailure.InvalidTarget => "That item cannot be used on this target.",
		ItemFailure.Cursed => "You can't remove it. It is cursed.",
		ItemFailure.NoFittingWeapon => "Wield a wand or staff that can cast it.",
		_ => "That item is no longer available for this action.",
	};

	/// <summary>
	/// Reports an operation's result. A cursed item blocking the player's own action teaches them it is cursed; checks
	/// inside <see cref="Inventory"/> reveal nothing by themselves.
	/// </summary>
	private ItemOperationResult Report(ItemOperationResult result)
	{
		if (result.Failure == ItemFailure.Cursed)
		{
			(result.Subject as EquipableItem)?.RevealCurseStatus();
		}

		return Report(result.Failure);
	}

	public bool PickupItem(Item item, int quantity = 1) => Acquire(item, quantity, null).Success;
	public ItemOperationResult TryPickup(LootableItem source) => source == null
		? Report(ItemFailure.NotOwned) : Acquire(source.Item, source.Quantity, source);

	/// <summary>
	/// Acquires <paramref name="item"/> like a pickup and runs <paramref name="onCommit"/> inside the same commit, so a
	/// purchase pays as the pack takes the item and no observer or save sees one half without the other.
	/// </summary>
	public ItemOperationResult TryAcquire(Item item, int quantity, Action onCommit) => Acquire(item, quantity, null, onCommit);

	/// <summary>
	/// Takes <paramref name="quantity"/> of <paramref name="source"/> out of the pack and runs <paramref name="onCommit"/>
	/// inside the same commit, for an item that changes hands rather than landing on the floor (a sale).
	/// </summary>
	public ItemOperationResult TryHandOver(InventoryItemSlot source, int quantity, Action onCommit)
	{
		if (IsCommittingItemOperation || _reservedSlots.Contains(source)) { return Report(ItemFailure.Busy); }
		ItemOperationResult removable = Inventory.CanRemove(source, quantity);
		if (removable.Failure == ItemFailure.Cursed) { return Report(removable); }
		if (!removable.Success) { return Report(ItemFailure.NotOwned); }
		if (source.Item.IsQuestItem) { return Report(ItemFailure.ProtectedItem); }
		IsCommittingItemOperation = true;
		try
		{
			using var update = Inventory.DeferChanges();
			Inventory.RemoveItem(source, quantity);
			onCommit();
			return Report(ItemFailure.None);
		}
		finally { IsCommittingItemOperation = false; }
	}

	/// <summary>
	/// Whether the hero can take <paramref name="quantity"/> of <paramref name="item"/> now: the item's own say
	/// (<see cref="Item.CanPickUp"/>), then room in the pack for an item carried there.
	/// </summary>
	public ItemOperationResult CanAcquire(Item item, int quantity)
	{
		ItemOperationResult own = item.CanPickUp(Player);
		return own.Success && item.ShowInInventory ? Inventory.CanAdd(item, quantity) : own;
	}

	private ItemOperationResult Acquire(Item item, int quantity, LootableItem source, Action onCommit = null)
	{
		if (IsCommittingItemOperation) { return Report(ItemFailure.Busy); }
		if (item == null || quantity <= 0 || source?.IsCollected == true) { return Report(ItemFailure.InvalidQuantity); }
		ItemOperationResult check = CanAcquire(item, quantity);
		if (!check.Success) { return Report(check.Failure); }
		IsCommittingItemOperation = true;
		try
		{
			using var update = Inventory.DeferChanges();
			if (item.ShowInInventory)
			{
				check = Inventory.TryAdd(item, quantity);
				if (!check.Success) { return Report(check.Failure); }
			}
			source?.CommitCollected();
			onCommit?.Invoke();
			item.OnPickup(Player, quantity);
			Player?.QuickItemController?.OnItemAcquired(item, quantity);
			SignalBus.EmitItemPickedUp(Player, item, quantity);
			return Report(ItemFailure.None);
		}
		finally { IsCommittingItemOperation = false; }
	}

	public readonly record struct CleanseConsent(Item Target, string Warning);

	/// <summary>Reveal no hidden properties when asking for consent to lose a benefit.</summary>
	public CleanseConsent? PreviewRemoval(InventoryItemSlot source, InventoryItemSlot target)
	{
		if (source?.Item is not Scroll { Effect: RemoveCurseScrollEffect } || target?.Item is not ICursable item) return null;
		if (!item.CurseStatusKnown)
			return new(target.Item, "Cleansing also removes any dark bargain.");
		return item.IsBargain
			? new(target.Item, $"Lose “{item.Curse.BenefitText}”? Other properties stay.") : null;
	}

	public ItemOperationResult TryBeginItemUse(InventoryItemSlot source, InventoryItemSlot target = null, CleanseConsent? consent = null)
	{
		if (IsCommittingItemOperation || _reservedSlots.Contains(source)) { return Report(ItemFailure.Busy); }
		if (!Inventory.CanRemove(source, 1).Success || source.Item is not ConsumableItem consumable)
		{ return Report(ItemFailure.NotOwned); }
		Scroll scroll = consumable as Scroll;
		if (scroll?.RequiresTarget == true && (target == source || !Inventory.Items.Contains(target)
			|| !scroll.Effect.IsValidTarget(Player, target))) { return Report(ItemFailure.InvalidTarget); }
		if (PreviewRemoval(source, target) != consent) return Report(ItemFailure.InvalidTarget);
		if (scroll?.RequiresTarget != true && !consumable.CanPerformAction(Player)) return Report(ItemFailure.InvalidTarget);

		if (Player?.QuickItemController?.IsVarietyOnCooldown(consumable.DefinitionPath) == true)
		{
			return Report(ItemFailure.Busy);
		}

		ActorActionLease lease = ActorActionLease.None;
		if (Player?.ActionGate != null)
		{
			var gateResult = Player.ActionGate.TryAcquire(
				ActorActionKind.ItemUse,
				ActorActionPhase.Channeling,
				reason => CancelItemUse(reason),
				out lease);
			if (gateResult != ActorActionRequestResult.Success)
			{
				return Report(ItemFailure.Busy);
			}
		}

		_reservedSlots.Add(source);
		if (consumable.CooldownDuration > 0)
		{
			Player?.QuickItemController?.StartVarietyCooldown(consumable.DefinitionPath, consumable.CooldownDuration);
		}

		ulong generation = ++_itemUseGeneration;
		double duration = consumable.Delay + consumable.PerformDuration;

		if (duration <= 0)
		{
			_reservedSlots.Remove(source);
			if (Player?.ActionGate != null) Player.ActionGate.Release(lease);
			return TryCommitItemUse(source, consumable, target, consent);
		}

		ExecuteItemUseChannel(generation, source, consumable, target, lease, duration, consent);
		return Report(ItemFailure.None);
	}

	private async void ExecuteItemUseChannel(
		ulong generation,
		InventoryItemSlot source,
		ConsumableItem consumable,
		InventoryItemSlot target,
		ActorActionLease lease,
		double duration, CleanseConsent? consent)
	{
		await ToSignal(GetTree().CreateTimer(duration, false, true), SceneTreeTimer.SignalName.Timeout);

		if (generation != _itemUseGeneration || Player == null || Player.IsDead)
		{
			_reservedSlots.Remove(source);
			if (Player?.ActionGate != null) Player.ActionGate.Release(lease);
			return;
		}

		_reservedSlots.Remove(source);
		if (Player?.ActionGate != null) Player.ActionGate.Release(lease);

		if (Inventory.CanRemove(source, 1).Success)
		{
			TryCommitItemUse(source, consumable, target, consent);
		}
	}

	public void CancelItemUse(ActionInterruptReason reason)
	{
		_itemUseGeneration++;
		_reservedSlots.Clear();
	}

	private ItemOperationResult TryCommitItemUse(InventoryItemSlot source, ConsumableItem consumable, InventoryItemSlot target, CleanseConsent? consent)
	{
		if (IsCommittingItemOperation) { return Report(ItemFailure.Busy); }
		Scroll scroll = consumable as Scroll;
		if (source.Item != consumable || PreviewRemoval(source, target) != consent
			|| (scroll?.RequiresTarget == true && (!Inventory.Items.Contains(target) || !scroll.Effect.IsValidTarget(Player, target))))
			return Report(ItemFailure.InvalidTarget);
		IsCommittingItemOperation = true;
		try
		{
			using var update = Inventory.DeferChanges();
			Inventory.RemoveItem(source, 1);
			// Using an item reveals its type before anyone observes the consumption.
			IdentifyItemType(consumable, IdentificationSource.Use);
			Inventory.NotifyConsumed(consumable);
			SignalBus.EmitItemConsumed(Player, consumable);
			if (scroll?.RequiresTarget == true) { scroll.Effect.ApplyToTarget(Player, target); }
			else { consumable.PerformAction(Player); }
			return Report(ItemFailure.None);
		}
		finally { IsCommittingItemOperation = false; }
	}

	/// <summary>Uses <paramref name="source"/>, on <paramref name="target"/> when it asks for one: reads, eats or drinks it.</summary>
	public ItemOperationResult TryUse(InventoryItemSlot source, InventoryItemSlot target = null) => TryBeginItemUse(source, target);

	/// <summary>
	/// Loads <paramref name="source"/> at once (<see cref="Inventory.Load"/>), into <paramref name="hand"/>'s weapon when it
	/// takes it: bolts become the loaded stack, and a crystal goes into a wielded wand or staff, whose new spell the hero
	/// casts and knows from then on. A cursed crystal curses the weapon it goes into, unless that takes no curses.
	/// </summary>
	public ItemOperationResult TryLoad(InventoryItemSlot source, EquipmentSlot? hand = null)
	{
		if (IsCommittingItemOperation || _reservedSlots.Contains(source)) { return Report(ItemFailure.Busy); }
		IsCommittingItemOperation = true;
		try
		{
			bool cursing = source?.Item is SpellCrystal { IsCursed: true };
			ItemOperationResult loaded = Inventory.Load(source, hand);
			if (loaded.Success && cursing && loaded.Subject is MagicStaff { IsCursed: true } staff) { OnCursedCrystalSocketed(staff); }
			return Report(loaded);
		}
		finally { IsCommittingItemOperation = false; }
	}

	/// <summary>The curse a socketed crystal carried now holds the weapon.</summary>
	private void OnCursedCrystalSocketed(MagicStaff staff)
	{
		SignalBus.EmitPlayerStatusMessage(staff.CurseAnnouncement, LogSeverity.Warning);
		EmitSignalCursedItemEquipped(staff);
	}

	public ItemOperationResult TryDrop(InventoryItemSlot source, int quantity)
	{
		if (IsCommittingItemOperation || _reservedSlots.Contains(source)) { return Report(ItemFailure.Busy); }
		ItemOperationResult removable = Inventory.CanRemove(source, quantity);
		if (removable.Failure == ItemFailure.Cursed) { return Report(removable); }
		if (!removable.Success) { return Report(ItemFailure.NotOwned); }
		if (source.Item.IsQuestItem) { return Report(ItemFailure.ProtectedItem); }
		if (Level == null || LootableItemScene == null || ItemIdentity.ResolveScene(source.Item) == null)
		{ return Report(ItemFailure.WorldUnavailable); }
		// Prepare off-tree first: failure cannot remove equipment or inventory contents.
		Node prepared = LootableItemScene.Instantiate();
		if (prepared is not LootableItem pickup) { prepared.Free(); return Report(ItemFailure.WorldUnavailable); }
		Item item = quantity == source.Quantity ? source.Item : ItemFactory.CopyDefinition(source.Item);
		pickup.Item = item;
		pickup.Quantity = quantity;
		pickup.WaitForPlayerExited = true;
		IsCommittingItemOperation = true;
		try
		{
			using var update = Inventory.DeferChanges();
			Inventory.RemoveItem(source, quantity);
			Level.AddWorldNode(pickup, Player.GlobalPosition);
			item.OnDropped(Player, quantity);
			Inventory.NotifyDropped(item, quantity);
			SignalBus.EmitItemDropped(Player, item, quantity);
			return Report(ItemFailure.None);
		}
		finally { IsCommittingItemOperation = false; }
	}

	/// <summary>Equipment callbacks run under the same save/transfer guard as consumables.</summary>
	public ItemOperationResult TryEquip(InventoryItemSlot source, EquipmentSlot? targetSlot = null)
	{
		if (IsCommittingItemOperation) { return Report(ItemFailure.Busy); }
		if (!Inventory.Items.Contains(source) || source.Item is not EquipableItem) { return Report(ItemFailure.NotOwned); }
		IsCommittingItemOperation = true;
		try { using var update = Inventory.DeferChanges(); return Report(targetSlot.HasValue
			? Inventory.Equip(source, targetSlot.Value) : Inventory.Equip(source)); }
		finally { IsCommittingItemOperation = false; }
	}

	public ItemOperationResult TryUnequip(InventoryItemSlot source)
	{
		if (IsCommittingItemOperation) { return Report(ItemFailure.Busy); }
		if (!Inventory.Items.Contains(source)) { return Report(ItemFailure.NotOwned); }
		IsCommittingItemOperation = true;
		try { using var update = Inventory.DeferChanges(); return Report(Inventory.Unequip(source)); }
		finally { IsCommittingItemOperation = false; }
	}

	/// <summary>Exchanges the two wielded weapons (<see cref="Inventory.SwapHands"/>).</summary>
	public ItemOperationResult TrySwapHands()
	{
		if (IsCommittingItemOperation) { return Report(ItemFailure.Busy); }
		IsCommittingItemOperation = true;
		try { using var update = Inventory.DeferChanges(); return Report(Inventory.SwapHands()); }
		finally { IsCommittingItemOperation = false; }
	}

	private void SyncEquipment()
	{
		if (Player.Curses != null) Player.Curses.Reconcile();
		else StatsController.SyncStats();
	}

	private void OnItemEquipped(EquipableItem item, EquipmentSlot slot)
	{
		var run = ItemIdentity.RunFor(Level);
		string priorName = ItemIdentity.ComposeDisplayName(item, run?.Identification);
		item.OnEquipped(Player);
		SyncEquipment();
		// Wearing an item reveals its type, auto-equipped starting gear included.
		run?.IdentifyItemType(item, IdentificationSource.Wear, priorName);
		if (_suppressBroadcastDepth == 0)
		{
			SignalBus.EmitItemEquipped(Player, item, priorName);
			if (item.IsCursed)
			{
				EmitSignalCursedItemEquipped(item);
			}
		}

		if (item is Weapon weapon && slot == EquipmentSlot.WeaponHand)
		{
			ActionManager.AssignPrimary(weapon, weapon.Scene);
			ActionManager.AssignSecondary(weapon.CreateSecondaryAction(), weapon.Scene);
		}
		RefreshClassAction();
	}

	/// <summary>
	/// A worn item changed in place (enchanted, uncursed, a new crystal): it re-registers what it grants, and a new
	/// crystal's spell is learned as wearing it would be.
	/// </summary>
	private void OnEquippedItemChanged(EquipableItem item)
	{
		item.OnChangedWhileWorn(Player);
		SyncEquipment();
		IdentifyItemType(item, IdentificationSource.Wear);
	}

	private void OnItemUnequipped(EquipableItem item, EquipmentSlot slot)
	{
		item.OnUnequipped(Player);
		SyncEquipment();
		if (_suppressBroadcastDepth == 0)
		{
			SignalBus.EmitItemUnequipped(Player, item);
		}

		if (item is Weapon && slot == EquipmentSlot.WeaponHand)
		{
			ActionManager.AssignPrimary(UnarmedAttackAction.Instance, null);
			ActionManager.AssignSecondary(new MartialTechniqueAction(null), null);
		}
		RefreshClassAction();
	}

	private void OnItemDestroyed(Item item, int quantity)
	{
		item.OnDestroyed(Player, quantity);
		SignalBus.EmitItemDestroyed(Player, item, quantity);
	}
}