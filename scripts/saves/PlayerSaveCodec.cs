using System;
using System.Linq;
using Godot;

/// <summary>
/// Captures and restores a live player: stats, inventory, quick slots and combat timers, and optionally its transform.
/// <see cref="Apply"/> takes a record the save service already validated and preflights it again, so a mismatch throws
/// before the player changes.
/// </summary>
public static class PlayerSaveCodec
{
	/// <param name="includeTransform">False for level travel, where the next floor's arrival places the player.</param>
	public static PlayerSaveData Capture(Player player, bool includeTransform)
	{
		// A committed teleport must not be lost if saving midway through its presentation.
		player.WorldEffects?.CompleteSurfaceTransitions();
		string wardSourceId = string.Empty;
		float wardCapacity = 0f;
		if (player.Inventory != null && player.SpellCaster != null)
		{
			if (player.Inventory.EquippedWeapon is MagicStaff main && player.SpellCaster.TryGetSpell(main, out var sm) && sm is MagicGuardSpell { RemainingCapacity: > 0 } wm)
			{
				wardSourceId = main.InstanceId;
				wardCapacity = wm.RemainingCapacity;
			}
			else if (player.Inventory.EquippedOffhandWeapon is MagicStaff off && player.SpellCaster.TryGetSpell(off, out var so) && so is MagicGuardSpell { RemainingCapacity: > 0 } wo)
			{
				wardSourceId = off.InstanceId;
				wardCapacity = wo.RemainingCapacity;
			}
		}

		var data = new PlayerSaveData
		{
			ApplyTransform = includeTransform,
			Stats = player.Stats.CreateSaveData(),
			Inventory = InventorySaveCodec.Capture(player.Inventory),
			Actions = CaptureActions(player),
			Buffs = BuffSaveCodec.Capture(player),
			WardSourceItemInstanceId = wardSourceId,
			WardCapacity = wardCapacity,
		};
		if (includeTransform)
		{
			data.Position = CaptureVector3(player.GlobalPosition);
			data.Rotation = CaptureVector3(player.Rotation);
		}

		return data;
	}

	public static void Apply(Player player, PlayerSaveData data)
	{
		if (data?.Stats == null || data.ApplyTransform && (data.Position == null || data.Rotation == null))
		{
			throw new InvalidOperationException("Incomplete saved player; a new run is required.");
		}
		Inventory restored = InventorySaveCodec.Restore(data.Inventory);
		ValidateWard(data, restored);
		data.Actions?.ValidateCombatTimers();
		var buffs = BuffSaveCodec.Prepare(player, data.Buffs);

		player.BuffController.ClearBuffs();
		ApplyInventory(player, restored, data.Inventory);
		ApplyActions(player, data.Actions);
		player.Stats.ApplySaveData(data.Stats);
		foreach (var buff in buffs) player.BuffController.RestoreBuff(buff.Effect, buff.Source, buff.Remaining, buff.TickProgress, buff.Hit);
		// After equipment and buffs, so saved health and mana meet their final maximums.
		player.StatsController.RestoreHealth(data.Stats.Health);
		player.StatsController.RestoreMana(data.Stats.Mana);
		player.StatsController.SyncStats();
		// After equipping, so the ward rises on the spell node its weapon just bound.
		if (data.WardCapacity > 0)
		{
			MagicStaff sourceStaff = FindEquippedStaff(player.Inventory, data.WardSourceItemInstanceId);
			if (sourceStaff != null && player.SpellCaster != null && player.SpellCaster.TryGetSpell(sourceStaff, out var s) && s is MagicGuardSpell ward)
			{
				ward.Restore(player, sourceStaff.SpellLevel, data.WardCapacity);
			}
			else
			{
				GD.PushError("The saved ward could not be raised again; the player continues without it.");
			}
		}
		if (data.ApplyTransform)
		{
			player.GlobalPosition = ToVector3(data.Position);
			player.Rotation = ToVector3(data.Rotation);
			player.ResetPhysicsInterpolation();
		}
		StairAutoWalk.Cancel(player);
		player.MovementComponent?.Stop();
	}

	/// <summary>A saved ward needs a finite capacity and an equipped spell weapon to rise on again.</summary>
	private static MagicStaff FindEquippedStaff(Inventory inventory, string instanceId = null)
	{
		if (inventory?.EquippedWeapon is MagicStaff main && (instanceId == null || main.InstanceId == instanceId)) return main;
		if (inventory?.EquippedOffhandWeapon is MagicStaff off && (instanceId == null || off.InstanceId == instanceId)) return off;
		return null;
	}

	private static void ValidateWard(PlayerSaveData data, Inventory restored)
	{
		if (data.WardCapacity == 0) return;
		if (!float.IsFinite(data.WardCapacity) || data.WardCapacity < 0 || string.IsNullOrEmpty(data.WardSourceItemInstanceId))
		{
			throw new InvalidOperationException("Saved ward without an equipped spell weapon; a new run is required.");
		}
		var equippedRecord = data.Inventory?.EquippedItems
			?.FirstOrDefault(e => e.ItemInstanceId == data.WardSourceItemInstanceId
				&& (e.Slot == nameof(EquipmentSlot.WeaponHand) || e.Slot == nameof(EquipmentSlot.ShieldHand)));
		if (equippedRecord == null
			|| restored.Items.FirstOrDefault(i => i.Item.InstanceId == data.WardSourceItemInstanceId)?.Item is not MagicStaff staff
			|| !staff.CanBind(staff.BoundSpell))
		{
			throw new InvalidOperationException("Saved ward without an equipped spell weapon; a new run is required.");
		}
	}

	internal static PlayerActionSaveData CaptureActions(Player player)
	{
		var data = new PlayerActionSaveData();
		if (player.QuickItemController != null)
		{
			for (int i = 0; i < PlayerQuickItemController.SlotCount; i++)
			{
				var binding = player.QuickItemController.GetBinding(i);
				data.QuickSlots.Add(new QuickItemBindingSaveData
				{
					SlotIndex = i,
					Kind = binding.Kind.ToString(),
					DefinitionPath = binding.DefinitionPath,
					InstanceId = binding.InstanceId
				});
			}

			foreach (var kvp in player.QuickItemController.GetVarietyCooldowns())
			{
				data.VarietyCooldowns[kvp.Key] = kvp.Value;
			}
		}

		data.DodgeChargesRemaining = player.DodgeComponent?.ChargesRemaining ?? 0;
		data.DodgeRechargeRemaining = player.DodgeComponent?.RechargeRemaining ?? 0f;
		data.DodgeIntervalRemaining = player.DodgeComponent?.IntervalRemaining ?? 0f;
		data.ParryRearmRemaining = player.GuardComponent?.ParryRearmRemaining ?? 0f;
		data.ShoveRechargeRemaining = (float)(player.AttackController?.ShoveRechargeRemaining ?? 0);
		data.ShoveRechargeTotal = (float)(player.AttackController?.ShoveRechargeTotal ?? 0);
		data.RecoveryLockoutRemaining = Mathf.Max(player.ActionGate?.StaggerRemaining ?? 0,
			Mathf.Max(player.AttackController?.RecoveryRemaining ?? 0,
			Mathf.Max(player.DodgeComponent?.RecoveryRemaining ?? 0, player.GuardComponent?.RecoveryRemaining ?? 0)));

		return data;
	}

	internal static void ApplyActions(Player player, PlayerActionSaveData data)
	{
		if (data == null) return;
		data.ValidateCombatTimers();
		if (player.QuickItemController == null) return;
		player.QuickItemController.IsRestoringSave = true;
		try
		{
			if (data.QuickSlots != null)
			{
				foreach (var slotData in data.QuickSlots)
				{
					if (slotData.SlotIndex < 0 || slotData.SlotIndex >= PlayerQuickItemController.SlotCount) continue;
					if (Enum.TryParse<QuickItemBindingKind>(slotData.Kind, out var kind))
					{
						switch (kind)
						{
							case QuickItemBindingKind.Variety:
								player.QuickItemController.RestoreSlot(slotData.SlotIndex, QuickItemBinding.ForVariety(slotData.DefinitionPath));
								break;
							case QuickItemBindingKind.Instance:
								player.QuickItemController.RestoreSlot(slotData.SlotIndex, QuickItemBinding.ForInstance(slotData.InstanceId, slotData.DefinitionPath));
								break;
							default:
								player.QuickItemController.RestoreSlot(slotData.SlotIndex, QuickItemBinding.Unassigned());
								break;
						}
					}
				}
			}

			if (data.VarietyCooldowns != null)
			{
				player.QuickItemController.RestoreVarietyCooldowns(data.VarietyCooldowns);
			}

			player.QuickItemController.RefreshCounts();
		}
		finally
		{
			player.QuickItemController.IsRestoringSave = false;
		}

		player.ActionGate?.CancelCurrent(ActionInterruptReason.Invalidated);
		player.AttackController?.CancelAttack();
		player.MovementComponent?.ResetTransientMotion();
		player.DodgeComponent?.RestoreCharges(data.DodgeChargesRemaining, data.DodgeRechargeRemaining, data.DodgeIntervalRemaining);
		player.GuardComponent?.RestoreCooldown(data.ParryRearmRemaining);
		player.AttackController?.RestoreShoveRecharge(data.ShoveRechargeRemaining, data.ShoveRechargeTotal);
		player.ActionManager?.OffhandActionSlot?.ResumeRecharge();
		player.InputController?.RequireFreshDefenseInput();
		if (data.RecoveryLockoutRemaining > 0) player.ActionGate?.TryStagger(data.RecoveryLockoutRemaining);
	}

	private static void ApplyInventory(Player player, Inventory restored, InventorySaveData saveData)
	{
		using var _ = player.InventoryController?.SuppressEquipmentBroadcasts();
		Inventory inventory = player.Inventory;
		player.ActionManager.ClearActions();
		inventory.ReleaseAll();
		inventory.Items.Clear();
		inventory.Pack = restored.Pack;
		foreach (InventoryItemSlot entry in restored.Items) { inventory.Items.Add(entry); }
		foreach (EquippedItemSaveData equipment in saveData.EquippedItems)
		{
			var entry = inventory.Items.First(i => i.Item.InstanceId == equipment.ItemInstanceId);
			inventory.Equip(entry, Enum.Parse<EquipmentSlot>(equipment.Slot));
		}
		inventory.EmitChanged();
	}

	private static Vector3SaveData CaptureVector3(Vector3 vector) => new() { X = vector.X, Y = vector.Y, Z = vector.Z };

	private static Vector3 ToVector3(Vector3SaveData vector) => new(vector.X, vector.Y, vector.Z);
}