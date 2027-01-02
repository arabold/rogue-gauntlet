using Godot;
using Godot.Collections;
using System;
using System.Linq;

/// <summary>
/// Equipment slots for equipable items.
/// 
/// We use a bitwise enum to allow items to be equipped in multiple slots.
/// However, for most use cases we will only use a single slot. The values are stable: item resources store them as
/// <see cref="ValidSlots"/> flags, so the gaps left by removed slots (gloves, legs, boots, arrows) stay unused.
/// </summary>
public enum EquipmentSlot
{
	Head = 1 << 0,
	Chest = 1 << 1,
	Neck = 1 << 5,
	LeftRing = 1 << 6,
	RightRing = 1 << 7,
	WeaponHand = 1 << 8,
	ShieldHand = 1 << 9,
}

[GlobalClass]
public partial class Inventory : Resource
{
	[Signal] public delegate void ItemEquippedEventHandler(EquipableItem item, EquipmentSlot slot);
	[Signal] public delegate void ItemUnequippedEventHandler(EquipableItem item, EquipmentSlot slot);
	/// <summary>A worn item changed in place, so listeners re-register its stats; it stays equipped throughout.</summary>
	[Signal] public delegate void EquippedItemChangedEventHandler(EquipableItem item);
	/// <summary>A worn item stopped or resumed doing its job while staying in its slot (<see cref="IsDisabled"/>).</summary>
	[Signal] public delegate void ItemDisabledChangedEventHandler(EquipableItem item, EquipmentSlot slot, bool disabled);
	[Signal] public delegate void ItemConsumedEventHandler(ConsumableItem item);
	[Signal] public delegate void ItemDroppedEventHandler(Item item, int quantity);
	[Signal] public delegate void ItemDestroyedEventHandler(Item item, int quantity);

	public Dictionary<EquipmentSlot, InventoryItemSlot> EquippedItems { get; private set; } = new(){
		{ EquipmentSlot.Head, null },
		{ EquipmentSlot.Chest, null },
		{ EquipmentSlot.Neck, null },
		{ EquipmentSlot.LeftRing, null },
		{ EquipmentSlot.RightRing, null },
		{ EquipmentSlot.WeaponHand, null },
		{ EquipmentSlot.ShieldHand, null },
	};

	/// <summary>The weapon the weapon hand fights with, or null; a disabled one (<see cref="IsDisabled"/>) leaves the hand bare.</summary>
	public Weapon EquippedWeapon => Working(HeldWeapon(EquipmentSlot.WeaponHand));
	public Weapon EquippedOffhandWeapon => Working(HeldWeapon(EquipmentSlot.ShieldHand));

	/// <summary>The weapon in <paramref name="hand"/>, whether it works or not: what occupies the hand.</summary>
	private Weapon HeldWeapon(EquipmentSlot hand) => EquippedItems[hand]?.Item as Weapon;
	private Weapon Working(Weapon weapon) => IsDisabled(weapon) ? null : weapon;

	// Cursed worn items the hero lost the attributes for. Derived from the hero's stats, so it is never saved.
	private readonly System.Collections.Generic.HashSet<EquipableItem> _disabled = [];

	/// <summary>
	/// Whether <paramref name="item"/> is worn without effect: the hero no longer meets its requirements and its curse
	/// keeps it on. It fills its slot and its curse still bites, but otherwise it counts as if it were not worn.
	/// </summary>
	public bool IsDisabled(EquipableItem item) => item != null && _disabled.Contains(item);

	/// <summary>Disables or restores a worn item; <see cref="PlayerInventoryController"/> decides which.</summary>
	internal void SetDisabled(EquipableItem item, bool disabled)
	{
		if (EquippedItems.FirstOrDefault(pair => pair.Value?.Item == item) is not { Value: not null } worn) return;
		if (!(disabled ? _disabled.Add(item) : _disabled.Remove(item))) return;
		using var update = DeferChanges();
		EmitSignalItemDisabledChanged(item, worn.Key, disabled);
		NotifyChanged();
	}

	/// <summary>Every worn piece of gear once, a two-handed weapon in both hands too.</summary>
	public System.Collections.Generic.IEnumerable<EquipableItem> WornGear =>
		EquippedItems.Values.Select(slot => slot?.Item).OfType<EquipableItem>().Distinct();

	/// <summary>The worn gear that does its job (<see cref="IsDisabled"/>).</summary>
	public System.Collections.Generic.IEnumerable<EquipableItem> WorkingGear => WornGear.Where(item => !IsDisabled(item));

	/// <summary>
	/// The pack the owner wears: its size is the inventory's <see cref="Capacity"/>. Picking up a larger
	/// <see cref="Backpack"/> replaces it, even when every slot is taken; the pack itself takes none.
	/// </summary>
	[Export]
	public Backpack Pack
	{
		get;
		set
		{
			if (field == value) return;
			field = value;
			NotifyChanged();
		}
	}
	/// <summary>How many stacks an inventory without a <see cref="Pack"/> holds, such as a scratch inventory.</summary>
	[Export] public int BaseCapacity { get; set; } = 20;
	/// <summary>How many stacks the inventory holds: the worn pack's size, else <see cref="BaseCapacity"/>.</summary>
	public int Capacity => Pack?.Capacity ?? BaseCapacity;
	/// <summary>
	/// The list of items in the inventory.
	/// </summary>
	[Export] public Array<InventoryItemSlot> Items = new Array<InventoryItemSlot>();

	public bool IsFull => Items.Count >= Capacity;

	/// <summary>The pack's entry, worn or not, holding the item <paramref name="instanceId"/>; null when it is gone.</summary>
	public InventoryItemSlot EntryOf(string instanceId)
	{
		foreach (InventoryItemSlot entry in Items)
			if (entry?.Item?.InstanceId == instanceId) return entry;
		return null;
	}

	private InventoryItemSlot _loadedBolts;

	/// <summary>
	/// The bolt stack a crossbow's heavy shot fires from, null without bolts. Bolts are ammunition the hero owns: the stack
	/// stays in the pack, and swapping crossbows keeps it. A stack that runs out or leaves the pack hands over to the next
	/// bolt stack in pack order, its own kind first; picking up bolts with none loaded loads them.
	/// </summary>
	public InventoryItemSlot LoadedBolts
	{
		get
		{
			if (_loadedBolts == null || !Items.Contains(_loadedBolts))
			{
				string kind = _loadedBolts?.Item?.DefinitionPath;
				_loadedBolts = Items.Where(e => e.Item is CrossbowBolt)
					.OrderByDescending(e => kind != null && e.Item.DefinitionPath == kind)
					.FirstOrDefault();
			}
			return _loadedBolts;
		}
	}

	/// <summary>The hands whose weapon takes <paramref name="load"/>, the main hand first.</summary>
	public System.Collections.Generic.IEnumerable<EquipmentSlot> HandsTaking(Item load) =>
		new[] { EquipmentSlot.WeaponHand, EquipmentSlot.ShieldHand }.Where(hand => (EquippedItems[hand]?.Item as Weapon)?.Accepts(load) == true);

	/// <summary>
	/// Loads <paramref name="entry"/>: one operation for every load, with a policy for each kind. Bolts are the hero's
	/// ammunition: the stack stays in the pack as the loaded one, whatever the hands hold. A crystal goes into the wand or
	/// staff in <paramref name="hand"/> when that one takes it, else into the first wielded one that does, and the crystal
	/// that was there takes its place in the pack; a cursed weapon keeps its crystal. Fails without change when no wielded
	/// weapon takes it.
	/// </summary>
	public ItemOperationResult Load(InventoryItemSlot entry, EquipmentSlot? hand = null)
	{
		if (entry == null || !Items.Contains(entry)) return new(ItemFailure.NotOwned);
		switch (entry.Item)
		{
			case CrossbowBolt:
				if (!ReferenceEquals(entry, LoadedBolts))
				{
					_loadedBolts = entry;
					NotifyChanged();
				}
				return ItemOperationResult.Ok;
			case SpellCrystal crystal:
				EquipmentSlot[] hands = [.. HandsTaking(crystal)];
				if (hands.Length == 0) return new(ItemFailure.NoFittingWeapon);
				InventoryItemSlot focus = EquippedItems[hand is { } chosen && hands.Contains(chosen) ? chosen : hands[0]];
				var staff = (MagicStaff)focus.Item;
				if (staff.IsCursed) return new(ItemFailure.Cursed, staff);
				using (DeferChanges())
				{
					// Crystals do not stack, so the entry is this one crystal: the held one takes its place with its quality.
					entry.Item = staff.CreateEjectedCrystal();
					ChangeItem<MagicStaff>(focus, held => held.Socket(crystal));
					NotifyChanged();
				}
				return new(ItemFailure.None, staff);
			default:
				return new(ItemFailure.InvalidTarget);
		}
	}

	private int _updateDepth;
	private bool _changed;
	private System.Collections.Generic.HashSet<InventoryItemSlot> _changedQuantities;

	/// <summary>Whether a coordinated change is still under way (<see cref="DeferChanges"/>), so what is worn is not final.</summary>
	public bool IsUpdating => _updateDepth > 0;

	/// <summary>Holds UI notifications until a coordinated transfer has committed both owners.</summary>
	public IDisposable DeferChanges()
	{
		_updateDepth++;
		return new UpdateScope(this);
	}

	private sealed class UpdateScope(Inventory inventory) : IDisposable
	{
		public void Dispose()
		{
			if (--inventory._updateDepth == 0 && inventory._changed) inventory.PublishChanges();
		}
	}

	/// <summary>Tells observers of a change now, or when the coordinated one under way ends.</summary>
	internal void NotifyChanged()
	{
		_changed = true;
		if (_updateDepth == 0) PublishChanges();
	}

	/// <summary>Tells observers what changed: every stack whose quantity moved, then the inventory, all at once.</summary>
	private void PublishChanges()
	{
		var quantities = _changedQuantities;
		_changedQuantities = null;
		_changed = false;
		if (quantities != null)
			foreach (var entry in quantities) entry.EmitChanged();
		EmitChanged();
	}

	/// <summary>Changes a stack's quantity; the change is published with the inventory's, so a transfer commits whole.</summary>
	private void ChangeQuantity(InventoryItemSlot entry, int quantity)
	{
		if (entry.Quantity == quantity) return;
		entry.SetQuantityWithoutNotification(quantity);
		(_changedQuantities ??= []).Add(entry);
	}

	public Inventory CreateRuntimeCopy()
	{
		var inventory = new Inventory { Pack = Pack, BaseCapacity = BaseCapacity };
		foreach (var entry in Items)
		{
			foreach (var copy in ItemFactory.CreateBatch(entry.Item, entry.Quantity))
			{
				inventory.Items.Add(new InventoryItemSlot { Item = copy.Item, Quantity = copy.Quantity });
			}
		}
		return inventory;
	}

	/// <summary>Creates a lightweight display snapshot carrying only equipped gear.</summary>
	public Inventory CopyEquipped(bool includeHeld = true, bool duplicateItems = false)
	{
		var snapshot = new Inventory { Pack = Pack, BaseCapacity = BaseCapacity };
		var clonedSlots = new System.Collections.Generic.Dictionary<InventoryItemSlot, InventoryItemSlot>();
		foreach (var pair in EquippedItems)
		{
			if ((!includeHeld && pair.Key is EquipmentSlot.WeaponHand or EquipmentSlot.ShieldHand)
				|| pair.Value?.Item is not EquipableItem item)
			{
				continue;
			}

			if (!clonedSlots.TryGetValue(pair.Value, out InventoryItemSlot slotCopy))
			{
				Item copiedItem = duplicateItems ? (EquipableItem)item.Duplicate(true) : item;
				slotCopy = new InventoryItemSlot { Item = copiedItem, Quantity = duplicateItems ? 1 : pair.Value.Quantity };
				clonedSlots[pair.Value] = slotCopy;
				snapshot.Items.Add(slotCopy);
			}
			snapshot.EquippedItems[pair.Key] = slotCopy;
		}
		return snapshot;
	}

	public ItemOperationResult CanAdd(Item item, int quantity = 1)
	{
		if (item == null || quantity <= 0 || (!item.CanStack && quantity != 1))
		{ return new(ItemFailure.InvalidQuantity); }
		if (Items.Any(e => e.Item == item || e.Item.InstanceId == item.InstanceId && item.IsRuntimeInstance))
		{ return new(ItemFailure.NotOwned); }
		long remaining = quantity;
		if (item.CanStack)
		{
			foreach (var entry in Items.Where(e => CanMerge(e.Item, item)))
			{ remaining -= Math.Max(0, item.MaxStackSize - entry.Quantity); }
		}
		int cap = item.CanStack ? item.MaxStackSize : 1;
		long slots = Math.Max(0, (remaining + cap - 1) / cap);
		return slots <= Math.Max(0, Capacity - Items.Count) ? ItemOperationResult.Ok : new(ItemFailure.InsufficientSpace);
	}

	private static bool CanMerge(Item a, Item b) => a.CanStack && b.CanStack
		&& !string.IsNullOrEmpty(a.DefinitionPath) && a.DefinitionPath == b.DefinitionPath;

	public ItemOperationResult TryAdd(Item item, int quantity = 1)
	{
		ItemOperationResult check = CanAdd(item, quantity);
		if (!check.Success) { return check; }
		if (!item.IsRuntimeInstance) { item = ItemFactory.Create(item); }
		int remaining = quantity;
		if (item.CanStack)
		{
			foreach (var entry in Items.Where(e => CanMerge(e.Item, item)))
			{
				int count = Math.Min(remaining, Math.Max(0, item.MaxStackSize - entry.Quantity));
				ChangeQuantity(entry, entry.Quantity + count);
				remaining -= count;
				if (remaining == 0) { break; }
			}
		}
		bool first = true;
		while (remaining > 0)
		{
			int count = Math.Min(remaining, item.CanStack ? item.MaxStackSize : 1);
			Items.Add(new InventoryItemSlot { Item = first ? item : ItemFactory.CopyDefinition(item), Quantity = count });
			first = false;
			remaining -= count;
		}
		NotifyChanged();
		return ItemOperationResult.Ok;
	}

	public void AddItem(Item item, int quantity = 1) => TryAdd(item, quantity);

	/// <summary>Whether a quantity can leave the backpack; a worn cursed item cannot (<see cref="ItemFailure.Cursed"/>).</summary>
	public ItemOperationResult CanRemove(InventoryItemSlot entry, int quantity)
	{
		if (entry == null || !Items.Contains(entry)) { return new(ItemFailure.NotOwned); }
		if (quantity <= 0 || quantity > entry.Quantity) { return new(ItemFailure.InvalidQuantity); }
		return quantity == entry.Quantity ? CanVacate(SlotsOf(entry)) : ItemOperationResult.Ok;
	}

	public void RemoveItem(InventoryItemSlot entry, int quantity)
	{
		if (!CanRemove(entry, quantity).Success) { return; }
		if (quantity == entry.Quantity) { ReleaseEntry(entry); Items.Remove(entry); }
		else { ChangeQuantity(entry, entry.Quantity - quantity); }
		NotifyChanged();
	}

	public ItemOperationResult TrySplit(InventoryItemSlot entry, int quantity)
	{
		if (!CanRemove(entry, quantity).Success) { return new(ItemFailure.NotOwned); }
		if (!entry.Item.CanStack || quantity >= entry.Quantity) { return new(ItemFailure.InvalidQuantity); }
		if (IsFull) { return new(ItemFailure.InsufficientSpace); }
		entry.Quantity -= quantity;
		Items.Add(new InventoryItemSlot { Item = ItemFactory.CopyDefinition(entry.Item), Quantity = quantity });
		NotifyChanged();
		return ItemOperationResult.Ok;
	}

	public ItemOperationResult TryMerge(InventoryItemSlot source, InventoryItemSlot target)
	{
		if (source == target || !Items.Contains(source) || !Items.Contains(target)) { return new(ItemFailure.NotOwned); }
		if (!CanMerge(source.Item, target.Item) || source.Quantity > target.Item.MaxStackSize - target.Quantity)
		{ return new(ItemFailure.IncompatibleStack); }
		target.Quantity += source.Quantity;
		Items.Remove(source);
		NotifyChanged();
		return ItemOperationResult.Ok;
	}

	public bool IsEquipped(InventoryItemSlot itemSlot) => SlotsOf(itemSlot).Any();

	/// <summary>Equips where the item goes by itself (<see cref="PreferredSlot"/>).</summary>
	public ItemOperationResult Equip(InventoryItemSlot itemSlot)
	{
		if (itemSlot == null || !Items.Contains(itemSlot) || itemSlot.Item is not EquipableItem item) { return new(ItemFailure.NotOwned); }
		if (PreferredSlot(item) is not { } slot)
		{
			GD.PrintErr($"{item.Name} cannot be equipped");
			return new(ItemFailure.InvalidTarget);
		}
		return Equip(itemSlot, slot);
	}

	/// <summary>
	/// Where <paramref name="item"/> goes when nobody says: the first free valid slot, else the first valid one; a weapon
	/// always takes the weapon hand. Null for an item that fits nowhere. The choice ignores curses, so a hidden cursed
	/// occupant blocks the swap and reveals itself instead of being skipped.
	/// </summary>
	public EquipmentSlot? PreferredSlot(EquipableItem item)
	{
		var validSlots = (int)item.ValidSlots;
		if (validSlots == 0) return null;
		if (item is Weapon) return EquipmentSlot.WeaponHand;

		EquipmentSlot[] candidates = item is PortableLightItem
			? new[] { EquipmentSlot.ShieldHand, EquipmentSlot.WeaponHand }.Where(slot => (validSlots & (int)slot) != 0).ToArray()
			: Enum.GetValues<EquipmentSlot>().Where(slot => (validSlots & (int)slot) != 0).ToArray();
		return candidates.FirstOrDefault(slot => EquippedItems[slot] == null, candidates[0]);
	}

	/// <summary>Wears everything wearable in the pack, in pack order, as a hero setting out does.</summary>
	public void EquipAll()
	{
		foreach (InventoryItemSlot entry in Items.Where(entry => entry.Item is EquipableItem).ToArray())
		{
			Equip(entry);
		}
	}

	/// <summary>
	/// Whether a wand may go into the off hand and cast from L in place of the class's move. Off while the class moves are
	/// played: a wand still goes into any class's weapon hand.
	/// </summary>
	public static bool AllowsOffhandWands { get; set; }

	/// <summary>
	/// <see cref="CanEquip"/>'s rules as a plain answer, for an interface deciding what to offer: it logs nothing.
	/// </summary>
	public static bool Fits(EquipableItem item, EquipmentSlot equipSlot) =>
		((int)item.ValidSlots & (int)equipSlot) != 0
		&& !(item is PortableLightItem light && (light.HeldScene == null || light.GripFor(equipSlot) == null))
		&& !(item is Weapon { IsTwoHanded: true } && equipSlot != EquipmentSlot.WeaponHand)
		&& (AllowsOffhandWands || item is not MagicStaff || equipSlot != EquipmentSlot.ShieldHand);

	/// <summary>
	/// Whether <paramref name="item"/> can be worn in <paramref name="equipSlot"/> at all: a slot it fits, a hand a light
	/// has a grip for, and the weapon hand for a two-handed weapon. What the slot displaces is checked by the equip itself.
	/// It says why not in the log; <see cref="Fits"/> asks the same without.
	/// </summary>
	public static ItemOperationResult CanEquip(EquipableItem item, EquipmentSlot equipSlot)
	{
		if (((int)item.ValidSlots & (int)equipSlot) == 0)
		{
			GD.PrintErr($"{item.Name} cannot be equipped in {equipSlot}");
			return new(ItemFailure.InvalidTarget);
		}
		if (item is PortableLightItem light && (light.HeldScene == null || light.GripFor(equipSlot) == null))
		{
			GD.PushError($"{item.Name}: assign HeldScene and the selected hand's grip before equipping.");
			return new(ItemFailure.InvalidTarget);
		}
		if (item is Weapon { IsTwoHanded: true } && equipSlot != EquipmentSlot.WeaponHand)
		{
			GD.PrintErr($"{item.Name} must be equipped in {EquipmentSlot.WeaponHand}");
			return new(ItemFailure.InvalidTarget);
		}
		if (!Fits(item, equipSlot)) return new(ItemFailure.InvalidTarget);
		return ItemOperationResult.Ok;
	}

	/// <summary>
	/// Whether two weapons work together, <paramref name="main"/> in the main hand and <paramref name="offhand"/> in the
	/// other: melee weapons strike as one, and an off-hand wand casts by itself while those are allowed.
	/// </summary>
	public static bool CanDualWield(Weapon main, Weapon offhand) => PlayerStats.IsEligibleMeleePair(main, offhand)
		|| (AllowsOffhandWands && main is { IsTwoHanded: false } && offhand is MagicStaff { IsTwoHanded: false });

	/// <summary>Whether the hero holds a working pair of weapons.</summary>
	public bool IsDualWielding => CanDualWield(EquippedWeapon, EquippedOffhandWeapon);

	/// <summary>
	/// Equips into <paramref name="equipSlot"/>, first removing whatever that displaces: the slot's occupant, the item's
	/// own current slot, the other hand for two-handed combinations, and an off-hand weapon the new main weapon cannot
	/// pair with, which would do nothing. Fails without any change when a displaced item is cursed, naming it as the
	/// result's subject.
	/// </summary>
	public ItemOperationResult Equip(InventoryItemSlot itemSlot, EquipmentSlot equipSlot)
	{
		if (itemSlot == null || !Items.Contains(itemSlot) || itemSlot.Item is not EquipableItem item) { return new(ItemFailure.NotOwned); }
		ItemOperationResult wearable = CanEquip(item, equipSlot);
		if (!wearable.Success)
		{
			return wearable;
		}

		if (EquippedItems[equipSlot] == itemSlot)
		{
			return ItemOperationResult.Ok;
		}

		EquipmentSlot[] displaced = [.. SlotsClearedFor(item, equipSlot)];
		ItemOperationResult vacate = CanVacate(displaced);
		if (!vacate.Success)
		{
			return vacate;
		}

		using var update = DeferChanges();
		foreach (EquipmentSlot slot in displaced)
		{
			Release(slot);
		}

		Place(itemSlot, equipSlot);
		return ItemOperationResult.Ok;
	}

	/// <summary>The slots that empty when <paramref name="item"/> goes into <paramref name="equipSlot"/> (<see cref="Equip(InventoryItemSlot, EquipmentSlot)"/>).</summary>
	private System.Collections.Generic.IEnumerable<EquipmentSlot> SlotsClearedFor(EquipableItem item, EquipmentSlot equipSlot)
	{
		var cleared = EquippedItems.Where(pair => pair.Value?.Item == item).Select(pair => pair.Key).Append(equipSlot);
		if (item is Weapon { IsTwoHanded: true } || (equipSlot == EquipmentSlot.WeaponHand
			&& HeldWeapon(EquipmentSlot.ShieldHand) is { } offhand && !CanDualWield(item as Weapon, offhand)))
			return cleared.Append(EquipmentSlot.ShieldHand);
		return equipSlot == EquipmentSlot.ShieldHand && HeldWeapon(EquipmentSlot.WeaponHand) is { IsTwoHanded: true }
			? cleared.Append(EquipmentSlot.WeaponHand) : cleared;
	}

	/// <summary>The gear that comes off when <paramref name="item"/> goes into <paramref name="equipSlot"/>.</summary>
	public EquipableItem[] DisplacedBy(EquipableItem item, EquipmentSlot equipSlot) =>
		[.. SlotsClearedFor(item, equipSlot).Select(slot => EquippedItems[slot]?.Item).OfType<EquipableItem>().Distinct()];

	/// <summary>
	/// Whether <paramref name="item"/> beats what it would replace by at least a whole point of
	/// <see cref="EquipableItem.KnownRating"/>. An empty slot and a disabled item count as nothing; a shield and an
	/// off-hand weapon do not compare, nor does an item already worn.
	/// Gear that also takes something working off another slot, as a two-handed weapon does a shield, does not compare
	/// either: the trade is the player's to judge.
	/// </summary>
	public bool IsBetterThanWorn(EquipableItem item)
	{
		if (item == null || WornGear.Contains(item) || PreferredSlot(item) is not { } slot || item.KnownRating is not { } rating) return false;
		var worn = EquippedItems[slot]?.Item as EquipableItem;
		float? current = IsDisabled(worn) ? null : worn?.KnownRating;
		if (current != null && worn is Weapon != item is Weapon) return false;
		if (DisplacedBy(item, slot).Any(other => other != worn && !IsDisabled(other))) return false;
		return rating >= (current ?? 0) + 1;
	}

	/// <summary>
	/// Takes an entry off wherever it is worn; fails without change when it is cursed. Taking the main weapon out of a
	/// pair moves the other one to the main hand, since it would do nothing alone in the off hand; a curse holds it there.
	/// </summary>
	public ItemOperationResult Unequip(InventoryItemSlot itemSlot)
	{
		ItemOperationResult vacate = CanVacate(SlotsOf(itemSlot));
		if (vacate.Success)
		{
			using var update = DeferChanges();
			InventoryItemSlot remaining = EquippedItems[EquipmentSlot.WeaponHand] == itemSlot
				&& HeldWeapon(EquipmentSlot.ShieldHand) is { IsCursed: false } offhand
				&& CanDualWield(HeldWeapon(EquipmentSlot.WeaponHand), offhand) ? EquippedItems[EquipmentSlot.ShieldHand] : null;
			ReleaseEntry(itemSlot);
			if (remaining != null)
			{
				Release(EquipmentSlot.ShieldHand);
				Place(remaining, EquipmentSlot.WeaponHand);
			}
		}

		return vacate;
	}

	/// <summary>Whether the two wielded weapons also work with their hands exchanged.</summary>
	public bool CanSwapHands => IsDualWielding && CanDualWield(EquippedOffhandWeapon, EquippedWeapon);

	/// <summary>Exchanges the two wielded weapons; fails without change when either is cursed, which holds it in its hand.</summary>
	public ItemOperationResult SwapHands()
	{
		if (!CanSwapHands) { return new(ItemFailure.InvalidTarget); }
		ItemOperationResult vacate = CanVacate([EquipmentSlot.WeaponHand, EquipmentSlot.ShieldHand]);
		if (vacate.Success)
		{
			using var update = DeferChanges();
			InventoryItemSlot main = EquippedItems[EquipmentSlot.WeaponHand], offhand = EquippedItems[EquipmentSlot.ShieldHand];
			Release(EquipmentSlot.WeaponHand);
			Release(EquipmentSlot.ShieldHand);
			Place(offhand, EquipmentSlot.WeaponHand);
			Place(main, EquipmentSlot.ShieldHand);
		}

		return vacate;
	}

	/// <summary>Empties an equipment slot; fails without change when its occupant is cursed.</summary>
	public ItemOperationResult Unequip(EquipmentSlot equipSlot)
	{
		ItemOperationResult vacate = CanVacate([equipSlot]);
		if (vacate.Success)
		{
			Release(equipSlot);
		}

		return vacate;
	}

	/// <summary>The equipment slots <paramref name="entry"/> is worn in.</summary>
	public System.Collections.Generic.IEnumerable<EquipmentSlot> SlotsOf(InventoryItemSlot entry) =>
		EquippedItems.Where(pair => pair.Value == entry).Select(pair => pair.Key);

	/// <summary>The sticky-curse rule: emptying these slots fails, naming the first cursed occupant, or succeeds.</summary>
	private ItemOperationResult CanVacate(System.Collections.Generic.IEnumerable<EquipmentSlot> slots) =>
		slots.Select(slot => EquippedItems[slot]?.Item).OfType<EquipableItem>().FirstOrDefault(item => item.IsCursed) is { } cursed
			? new(ItemFailure.Cursed, cursed) : ItemOperationResult.Ok;

	/// <summary>
	/// Changes an owned item of type <typeparamref name="T"/> in place, curses aside, as Enchant and Remove Curse do. The
	/// item keeps its instance and its slots; when worn, <see cref="EquippedItemChanged"/> lets listeners re-register its
	/// stats. Item views relabel from the item's own <c>Changed</c>.
	/// </summary>
	public void ChangeItem<T>(InventoryItemSlot entry, Action<T> change) where T : class
	{
		if (entry?.Item is not { IsRuntimeInstance: true } runtime || runtime is not T item || !Items.Contains(entry)) { return; }
		change(item);
		if (runtime is EquipableItem worn && IsEquipped(entry))
		{
			EmitSignalEquippedItemChanged(worn);
		}
	}

	/// <summary>Empties every equipment slot, curses aside. Only for replacing the whole state on restore.</summary>
	internal void ReleaseAll()
	{
		using var update = DeferChanges();
		foreach (EquipmentSlot slot in EquippedItems.Keys.ToArray())
		{
			Release(slot);
		}
	}

	private void ReleaseEntry(InventoryItemSlot entry)
	{
		foreach (EquipmentSlot slot in SlotsOf(entry).ToArray())
		{
			Release(slot);
		}
	}

	private void Place(InventoryItemSlot entry, EquipmentSlot slot)
	{
		EquippedItems[slot] = entry;
		EmitSignalItemEquipped((EquipableItem)entry.Item, slot);
		NotifyChanged();
	}

	private void Release(EquipmentSlot equipSlot)
	{
		var invSlot = EquippedItems[equipSlot];
		if (invSlot == null)
		{
			return;
		}

		var item = invSlot.Item as EquipableItem;
		GD.Print($"{item.Name} unequipped from {equipSlot}");
		EquippedItems[equipSlot] = null;
		_disabled.Remove(item);
		EmitSignalItemUnequipped(item, equipSlot);
		NotifyChanged();
	}

	internal void NotifyConsumed(ConsumableItem item) => EmitSignalItemConsumed(item);
	internal void NotifyDropped(Item item, int quantity) => EmitSignalItemDropped(item, quantity);

	/// <summary>Destroys a whole stack for good. A wand or staff breaks instead: its crystal takes its place in the pack.</summary>
	public void DestroyItem(InventoryItemSlot entry)
	{
		if (entry == null || entry.Item?.IsQuestItem != false || !CanRemove(entry, entry.Quantity).Success) { return; }
		using var update = DeferChanges();
		Item item = entry.Item;
		int count = entry.Quantity;
		if (item is MagicStaff { Crystal: not null } staff)
		{
			ReleaseEntry(entry);
			entry.Item = staff.CreateEjectedCrystal();
			NotifyChanged();
		}
		else RemoveItem(entry, count);
		EmitSignalItemDestroyed(item, count);
	}

	public void SplitItem(InventoryItemSlot entry, int quantity) => TrySplit(entry, quantity);
}