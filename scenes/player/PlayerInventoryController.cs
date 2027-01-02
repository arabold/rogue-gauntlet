using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Handles inventory side effects for a player actor.
/// </summary>
public partial class PlayerInventoryController : Node
{
	/// <summary>Heard for whatever an item's own <see cref="Item.Sounds"/> leaves empty.</summary>
	[Export] public ItemSoundProfile DefaultSounds { get; set; }
	/// <summary>Plays on top of the equip sound as a cursed item takes hold.</summary>
	[Export] public SoundCueProfile CurseCue { get; set; }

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
	private bool _enforcing;

	public bool IsItemUseChannelActive => _reservedSlots.Count > 0;
	/// <summary>Whether the hero is using this pack entry right now, however the use began.</summary>
	public bool IsUsing(InventoryItemSlot entry) => entry != null && _reservedSlots.Contains(entry);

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
		this.SubscribeUntilExit(
			Inventory,
			inventory => inventory.ItemDisabledChanged += OnItemDisabledChanged,
			inventory => inventory.ItemDisabledChanged -= OnItemDisabledChanged);
		// Attributes can fall at any time; a swap settles only once the inventory has.
		this.SubscribeUntilExit(
			Player.Stats,
			stats => stats.Changed += EnforceRequirements,
			stats => stats.Changed -= EnforceRequirements);
		this.SubscribeUntilExit(
			Inventory,
			inventory => inventory.Changed += EnforceRequirements,
			inventory => inventory.Changed -= EnforceRequirements);
	}

	/// <summary>Reading a targeted scroll far enough to pick a target reveals its type, even if the player then abandons it.</summary>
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
		if (Inventory.AllowsOffhandWands && Inventory.EquippedOffhandWeapon is MagicStaff wand)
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
		ItemFailure.RequirementsUnmet => "You cannot handle it.",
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
			if (onCommit == null) (item.Sounds?.PickupCue ?? DefaultSounds?.PickupCue)?.EmitFrom(Player);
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

		(consumable.Sounds?.UseCue ?? DefaultSounds?.UseCue)?.EmitFrom(Player);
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
			scroll?.EffectCue?.EmitFrom(Player);
			return Report(ItemFailure.None);
		}
		finally { IsCommittingItemOperation = false; }
	}

	/// <summary>Spends a targeted scroll the player stopped reading: it is gone, and nothing happens.</summary>
	public ItemOperationResult TryAbandonScroll(InventoryItemSlot source)
	{
		if (IsCommittingItemOperation || _reservedSlots.Contains(source)) return Report(ItemFailure.Busy);
		if (!Inventory.CanRemove(source, 1).Success || source.Item is not Scroll { RequiresTarget: true } scroll) return Report(ItemFailure.NotOwned);
		Inventory.RemoveItem(source, 1);
		SignalBus.EmitItemConsumed(Player, scroll);
		return Report(ItemFailure.None);
	}

	/// <summary>Uses <paramref name="source"/>, on <paramref name="target"/> when it asks for one: reads, eats or drinks it.</summary>
	public ItemOperationResult TryUse(InventoryItemSlot source, InventoryItemSlot target = null) => TryBeginItemUse(source, target);

	/// <summary>
	/// Loads <paramref name="source"/> at once (<see cref="Inventory.Load"/>), into <paramref name="hand"/>'s weapon when it
	/// takes it: bolts become the loaded stack, and a crystal goes into a wielded wand or staff, whose new spell the hero
	/// casts and knows from then on. A cursed crystal curses the weapon it goes into.
	/// </summary>
	public ItemOperationResult TryLoad(InventoryItemSlot source, EquipmentSlot? hand = null)
	{
		if (IsCommittingItemOperation || _reservedSlots.Contains(source)) { return Report(ItemFailure.Busy); }
		IsCommittingItemOperation = true;
		try
		{
			bool cursing = source?.Item is SpellCrystal { IsCursed: true };
			ItemOperationResult loaded = Inventory.Load(source, hand);
			if (loaded.Success && cursing && loaded.Subject is MagicStaff staff) { OnCursedCrystalSocketed(staff); }
			return Report(loaded);
		}
		finally { IsCommittingItemOperation = false; }
	}

	/// <summary>The weapon in hand that a potion can coat; null for bare hands, a wand or a staff.</summary>
	public Weapon CoatableWeapon => Inventory.EquippedWeapon is { TakesCoating: true } weapon ? weapon : null;

	/// <summary>
	/// Empties one of <paramref name="source"/> over the weapon in hand, at once, in place of any coating it had. The hero
	/// does so only with a potion they know.
	/// </summary>
	public ItemOperationResult TryCoat(InventoryItemSlot source)
	{
		if (IsCommittingItemOperation || _reservedSlots.Contains(source)) return Report(ItemFailure.Busy);
		if (!Inventory.CanRemove(source, 1).Success) return Report(ItemFailure.NotOwned);
		if (source.Item is not ConsumableItem { IsKnownCoating: true } || CoatableWeapon is not { } weapon) return Report(ItemFailure.InvalidTarget);
		var potion = (ConsumableItem)source.Item;
		IsCommittingItemOperation = true;
		try
		{
			using var update = Inventory.DeferChanges();
			Inventory.RemoveItem(source, 1);
			weapon.Coat(potion, potion.CoatingHits);
			SignalBus.EmitWeaponCoated(Player, weapon, potion);
			(weapon.Sounds?.EquipCue ?? DefaultSounds?.EquipCue)?.EmitFrom(Player);
			return Report(ItemFailure.None);
		}
		finally { IsCommittingItemOperation = false; }
	}

	/// <summary>A curse makes itself known: the screen flashes and the item howls.</summary>
	private void TakeHold(EquipableItem item)
	{
		EmitSignalCursedItemEquipped(item);
		CurseCue?.EmitFrom(Player);
	}

	/// <summary>The curse a socketed crystal carried now holds the weapon.</summary>
	private void OnCursedCrystalSocketed(MagicStaff staff)
	{
		SignalBus.EmitPlayerStatusMessage(staff.CurseAnnouncement, LogSeverity.Warning);
		TakeHold(staff);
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
		pickup.IsKnownIfExplored = true;
		IsCommittingItemOperation = true;
		try
		{
			using var update = Inventory.DeferChanges();
			Inventory.RemoveItem(source, quantity);
			Level.AddWorldNode(pickup, Player.GlobalPosition);
			item.OnDropped(Player, quantity);
			Inventory.NotifyDropped(item, quantity);
			SignalBus.EmitItemDropped(Player, item, quantity);
			(item.Sounds?.DropCue ?? DefaultSounds?.DropCue)?.EmitFrom(Player);
			return Report(ItemFailure.None);
		}
		finally { IsCommittingItemOperation = false; }
	}

	/// <summary>Destroys the whole stack in <paramref name="source"/> for good: nothing lands on the floor and nothing is paid. A wand or staff leaves its crystal in the pack.</summary>
	public ItemOperationResult TryDestroy(InventoryItemSlot source)
	{
		if (IsCommittingItemOperation || _reservedSlots.Contains(source)) { return Report(ItemFailure.Busy); }
		ItemOperationResult removable = Inventory.CanRemove(source, source?.Quantity ?? 0);
		if (removable.Failure == ItemFailure.Cursed) { return Report(removable); }
		if (!removable.Success) { return Report(ItemFailure.NotOwned); }
		if (source.Item.IsQuestItem) { return Report(ItemFailure.ProtectedItem); }
		IsCommittingItemOperation = true;
		try
		{
			Inventory.DestroyItem(source);
			return Report(ItemFailure.None);
		}
		finally { IsCommittingItemOperation = false; }
	}

	/// <summary>
	/// The attributes the hero lacks to wear <paramref name="item"/>, none when it can: a worn item as it is, any other
	/// with what it would displace gone. An item that fits several slots needs only one that works; when none does, the
	/// shortfall is that of the slot it would go to by itself.
	/// </summary>
	public RequirementShortfall[] Shortfalls(EquipableItem item)
	{
		if (item == null || !item.HasRequirements) return [];
		if (Inventory.WornGear.Contains(item)) return Player.Stats.Shortfalls(item);
		if (Inventory.PreferredSlot(item) is not { } preferred) return [];
		RequirementShortfall[] shortfalls = ShortfallsIn(item, preferred);
		// Beside the weapon in hand instead of in its place, which keeps that weapon's own bonuses.
		return shortfalls.Length > 0 && item is Weapon weapon && Inventory.CanDualWield(Inventory.EquippedWeapon, weapon)
			&& ShortfallsIn(item, EquipmentSlot.ShieldHand).Length == 0 ? [] : shortfalls;
	}

	/// <summary>The attributes the hero lacks to put <paramref name="item"/> into <paramref name="slot"/>.</summary>
	public RequirementShortfall[] ShortfallsIn(EquipableItem item, EquipmentSlot slot) =>
		Player.Stats.Shortfalls(item, Inventory.DisplacedBy(item, slot));

	/// <summary>
	/// Puts <paramref name="source"/> on, in <paramref name="targetSlot"/> or where it goes by itself. Refused while the
	/// hero lacks an attribute it asks for, counted without its own bonuses and without what it displaces. Equipment
	/// callbacks run under the same save/transfer guard as consumables.
	/// </summary>
	public ItemOperationResult TryEquip(InventoryItemSlot source, EquipmentSlot? targetSlot = null)
	{
		if (IsCommittingItemOperation) { return Report(ItemFailure.Busy); }
		if (!Inventory.Items.Contains(source) || source.Item is not EquipableItem item) { return Report(ItemFailure.NotOwned); }
		if ((targetSlot ?? Inventory.PreferredSlot(item)) is { } slot && ShortfallsIn(item, slot) is { Length: > 0 } shortfalls)
		{
			LastOperationMessage = $"You cannot handle it: it needs {EquipmentRequirements.Describe(shortfalls)}.";
			return new(ItemFailure.RequirementsUnmet, item);
		}
		IsCommittingItemOperation = true;
		try { using var update = Inventory.DeferChanges(); return Report(targetSlot.HasValue
			? Inventory.Equip(source, targetSlot.Value) : Inventory.Equip(source)); }
		finally { IsCommittingItemOperation = false; }
	}

	/// <summary>
	/// Takes off worn gear the hero lacks the attributes for (<see cref="PlayerStats.MeetsRequirements"/>), one item at a
	/// time, since each may have lent another its attributes. A cursed item stays on and stops working instead, and works
	/// again once the hero meets it; losing its curse meanwhile, it comes off. Restoring comes first and only once, so the
	/// rest always runs out. A coordinated change is judged when it ends.
	/// </summary>
	private void EnforceRequirements()
	{
		if (_enforcing || !IsInsideTree()) return;
		if (Inventory.IsUpdating) { Inventory.NotifyChanged(); return; }
		_enforcing = true;
		try
		{
			while (FindWorn(item => Inventory.IsDisabled(item) && Player.Stats.MeetsRequirements(item)) is { } recovered)
			{
				var item = (EquipableItem)recovered.Item;
				Inventory.SetDisabled(item, false);
				AnnounceRequirement(item, true);
			}
			while (FindWorn(item => !(Inventory.IsDisabled(item) && item.IsCursed) && !Player.Stats.MeetsRequirements(item)) is { } unmet)
			{
				var item = (EquipableItem)unmet.Item;
				AnnounceRequirement(item, false);
				if (item.IsCursed) Inventory.SetDisabled(item, true);
				else Inventory.Unequip(unmet);
			}
		}
		finally { _enforcing = false; }
	}

	private InventoryItemSlot FindWorn(Func<EquipableItem, bool> matches) =>
		Inventory.EquippedItems.Values.FirstOrDefault(entry => entry?.Item is EquipableItem { HasRequirements: true } item && matches(item));

	private void AnnounceRequirement(EquipableItem item, bool met)
	{
		if (_suppressBroadcastDepth == 0) SignalBus.EmitEquipmentRequirementChanged(Player, item, met);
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
			(item.Sounds?.EquipCue ?? DefaultSounds?.EquipCue)?.EmitFrom(Player);
			if (item.IsCursed) TakeHold(item);
		}

		AssignHandActions(item, slot);
	}

	/// <summary>
	/// A worn item stopped working, which takes back everything it grants as taking it off would, or works again. It never
	/// leaves its slot, so its model stays and its curse goes on.
	/// </summary>
	private void OnItemDisabledChanged(EquipableItem item, EquipmentSlot slot, bool disabled)
	{
		if (disabled) item.OnUnequipped(Player);
		else item.OnEquipped(Player);
		SyncEquipment();
		AssignHandActions(item, slot);
	}

	/// <summary>Gives the hands what they fight with after <paramref name="item"/> changed in <paramref name="slot"/>: its attacks, or bare fists.</summary>
	private void AssignHandActions(EquipableItem item, EquipmentSlot slot)
	{
		if (item is Weapon && slot == EquipmentSlot.WeaponHand)
		{
			Weapon weapon = Inventory.EquippedWeapon;
			ActionManager.AssignPrimary(weapon ?? (ICombatAttackAction)UnarmedAttackAction.Instance, weapon?.Scene);
			ActionManager.AssignSecondary(weapon?.CreateSecondaryAction() ?? new MartialTechniqueAction(null), weapon?.Scene);
		}
		RefreshClassAction();
	}

	/// <summary>
	/// A worn item changed in place (enchanted, uncursed, a new crystal): it re-registers what it grants, and a new
	/// crystal's spell is learned as wearing it would be. One that lost its curse no longer stays on by it.
	/// </summary>
	private void OnEquippedItemChanged(EquipableItem item)
	{
		if (!Inventory.IsDisabled(item)) item.OnChangedWhileWorn(Player);
		SyncEquipment();
		IdentifyItemType(item, IdentificationSource.Wear);
		EnforceRequirements();
	}

	private void OnItemUnequipped(EquipableItem item, EquipmentSlot slot)
	{
		item.OnUnequipped(Player);
		SyncEquipment();
		if (_suppressBroadcastDepth == 0)
		{
			SignalBus.EmitItemUnequipped(Player, item);
		}

		AssignHandActions(item, slot);
	}

	private void OnItemDestroyed(Item item, int quantity)
	{
		item.OnDestroyed(Player, quantity);
		SignalBus.EmitItemDestroyed(Player, item, quantity);
	}
}