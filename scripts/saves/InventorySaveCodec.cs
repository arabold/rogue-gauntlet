using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Preflights the whole inventory before callers replace a live player's state.</summary>
public static class InventorySaveCodec
{
	public static InventorySaveData Capture(Inventory inventory)
	{
		var data = new InventorySaveData { PackPath = inventory.Pack?.DefinitionPath ?? string.Empty };
		foreach (var entry in inventory.Items) { data.Items.Add(ItemSaveCodec.Capture(entry.Item, entry.Quantity)); }
		foreach (var pair in inventory.EquippedItems.Where(p => p.Value != null))
		{
			data.EquippedItems.Add(new EquippedItemSaveData { Slot = pair.Key.ToString(), ItemInstanceId = pair.Value.Item.InstanceId });
		}
		data.LoadedBoltsInstanceId = inventory.LoadedBolts?.Item.InstanceId ?? string.Empty;
		return data;
	}

	public static Inventory Restore(InventorySaveData data)
	{
		// The hero always wears a pack, and it holds everything carried.
		var pack = string.IsNullOrEmpty(data?.PackPath) ? null : ResourceLoader.Load(data.PackPath) as Backpack;
		if (pack == null || data.Items.Count > pack.Capacity)
		{ throw new InvalidOperationException("Invalid saved backpack."); }
		var inventory = new Inventory { Pack = pack };
		var ids = new HashSet<string>();
		foreach (var record in data.Items)
		{
			Item item = ItemSaveCodec.Restore(record);
			if (!ids.Add(item.InstanceId)) { throw new InvalidOperationException("Duplicate saved item identity."); }
			inventory.Items.Add(new InventoryItemSlot { Item = item, Quantity = record.Quantity });
		}
		var slots = new HashSet<EquipmentSlot>();
		var equippedIds = new HashSet<string>();
		foreach (var record in data.EquippedItems)
		{
			var entry = inventory.Items.FirstOrDefault(e => e.Item.InstanceId == record.ItemInstanceId);
			if (!Enum.TryParse(record.Slot, out EquipmentSlot slot) || !inventory.EquippedItems.ContainsKey(slot)
				|| !slots.Add(slot) || !equippedIds.Add(record.ItemInstanceId) || entry?.Item is not EquipableItem equipment || ((int)equipment.ValidSlots & (int)slot) == 0)
			{ throw new InvalidOperationException("Invalid saved equipment reference."); }
		}
		var weapon = data.EquippedItems.FirstOrDefault(e => e.Slot == nameof(EquipmentSlot.WeaponHand));
		if (weapon != null && inventory.Items.First(e => e.Item.InstanceId == weapon.ItemInstanceId).Item is Weapon { IsTwoHanded: true }
			&& slots.Contains(EquipmentSlot.ShieldHand)) { throw new InvalidOperationException("Conflicting saved hand equipment."); }
		if (!string.IsNullOrEmpty(data.LoadedBoltsInstanceId))
		{
			var bolts = inventory.Items.FirstOrDefault(e => e.Item.InstanceId == data.LoadedBoltsInstanceId);
			if (bolts?.Item is not CrossbowBolt || !inventory.Load(bolts).Success)
			{ throw new InvalidOperationException("Invalid saved loaded bolts."); }
		}
		return inventory;
	}
}