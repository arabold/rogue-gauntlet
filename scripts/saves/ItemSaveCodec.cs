using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>One current-format codec for carried and world item records. Restoration never rolls.</summary>
public static class ItemSaveCodec
{
	public static ItemEntrySaveData Capture(Item item, int quantity)
	{
		if (!item.IsRuntimeInstance || string.IsNullOrEmpty(item.DefinitionPath) || quantity <= 0
			|| quantity > (item.CanStack ? item.MaxStackSize : 1))
		{ throw new InvalidOperationException("Cannot save an uninitialized or unresolved item."); }
		var data = new ItemEntrySaveData
		{
			ItemPath = item.DefinitionPath, InstanceId = item.InstanceId, Quantity = quantity,
			Food = item is FoodItem food ? new FoodItemSaveData { IsPoisoned = food.IsPoisoned } : null,
		};
		if (item is IQualityItem qualityItem)
			data.Quality = (int)qualityItem.Quality;
		if (item is EquipableItem equipment)
		{
			data.MagnitudeScale = equipment.MagnitudeScale;
			data.QualityAdjective = equipment.QualityAdjective;
			data.AttributesKnown = equipment.AttributesKnown;
			data.MagicSensed = equipment.MagicSensed;
			data.Familiarity = equipment.Familiarity;
			data.RareName = equipment.RareName;
			data.Affixes = CaptureAffixes(equipment.Affixes);
		}
		if (item is ICursable cursable)
		{
			data.CurseId = cursable.Curse?.Id;
			if (item is Weapon volatileWeapon) data.VolatilityHits = volatileWeapon.VolatilityHits;
			data.IsBargain = cursable.IsBargain;
			data.CurseStatusKnown = cursable.CurseStatusKnown;
		}
		if (item is Weapon { Coating: { } coating } coated)
		{
			data.CoatingPath = coating.DefinitionPath;
			data.CoatingHits = coated.CoatingHits;
		}
		if (item is MagicStaff staff)
		{
			data.CrystalPath = staff.Crystal?.ResourcePath ?? "";
			data.CrystalQuality = (int)staff.CrystalQuality;
		}
		return data;
	}

	public static Item Restore(ItemEntrySaveData data)
	{
		if (data == null || string.IsNullOrEmpty(data.InstanceId) || data.Quantity <= 0)
		{ throw new InvalidOperationException("Invalid saved item identity or quantity."); }
		Item definition = ResourceLoader.Load<Item>(data.ItemPath)
			?? throw new InvalidOperationException($"Missing item definition: {data.ItemPath}");
		Item item = ItemFactory.CopyDefinition(definition, data.InstanceId);
		if ((data.CurseId != null && item is not ICursable) || (data.IsBargain && data.CurseId == null))
			throw new InvalidOperationException("Invalid saved curse state.");
		if (item is EquipableItem equipment)
		{
			if (!Enum.IsDefined(typeof(ItemQuality), data.Quality) || !float.IsFinite(data.MagnitudeScale) || data.MagnitudeScale <= 0f)
			{ throw new InvalidOperationException("Invalid saved equipment quality."); }
			equipment.Quality = (ItemQuality)data.Quality;
			equipment.MagnitudeScale = data.MagnitudeScale;
			equipment.QualityAdjective = data.QualityAdjective ?? "";
			equipment.AttributesKnown = data.AttributesKnown;
			equipment.MagicSensed = data.MagicSensed;
			if (!float.IsFinite(data.Familiarity) || data.Familiarity < 0f || data.Familiarity > 1f)
			{ throw new InvalidOperationException("Invalid saved equipment familiarity."); }
			equipment.Familiarity = data.Familiarity;
			equipment.RareName = data.RareName ?? "";
			equipment.Affixes = BuildAffixes(data.Affixes);
		}
		if (item is ICursable cursable)
		{
			if (data.CurseId != null)
			{
				var policy = ResourceLoader.Load<ItemCreationPolicy>("res://scenes/items/dungeon_item_policy.tres");
				var profile = policy.CurseProfiles.SingleOrDefault(p => p.Id == data.CurseId);
				if (profile == null || !profile.Accepts(cursable) || data.IsBargain && item is EquipableItem { AlwaysCursed: true })
					throw new InvalidOperationException("Invalid curse for saved gear.");
				cursable.Curse = profile;
				cursable.IsBargain = data.IsBargain;
			}
			cursable.CurseStatusKnown = data.CurseStatusKnown;
		}
		if (item is SpellCrystal crystalEntry)
			crystalEntry.Quality = ParseCrystalQuality(data.Quality, "Invalid saved crystal quality.");
		if (item is MagicStaff staff)
		{
			staff.Crystal = RestoreCrystal(data.CrystalPath, staff);
			staff.CrystalQuality = ParseCrystalQuality(data.CrystalQuality, "Invalid saved socketed crystal quality.");
		}
		if (item is FoodItem food)
		{
			if (data.Food == null) { throw new InvalidOperationException("Missing saved food state."); }
			food.RestorePoison(data.Food.IsPoisoned);
		}
		int cap = item.CanStack ? item.MaxStackSize : 1;
		if (data.Quantity > cap) { throw new InvalidOperationException("Invalid saved stack quantity."); }
		if (data.VolatilityHits != 0)
		{
			if (item is not Weapon { Curse.Family: CurseFamily.Volatility } volatileWeapon
				|| data.VolatilityHits < 0 || data.VolatilityHits >= volatileWeapon.Curse.Count)
				throw new InvalidOperationException("Invalid Volatility progress. A new run is required.");
			volatileWeapon.VolatilityHits = data.VolatilityHits;
		}
		if (!string.IsNullOrEmpty(data.CoatingPath) || data.CoatingHits != 0)
		{
			if (item is not Weapon { TakesCoating: true } coated || !ResourceLoader.Exists(data.CoatingPath)
				|| ResourceLoader.Load(data.CoatingPath) is not ConsumableItem { CanCoat: true } coating
				|| data.CoatingHits < 1 || data.CoatingHits > coating.CoatingHits)
				throw new InvalidOperationException("Invalid saved weapon coating.");
			coated.Coat(coating, data.CoatingHits);
		}
		return item;
	}

	/// <summary>Validates a persisted crystal rarity against <see cref="SpellCrystal.IsAllowedQuality"/>.</summary>
	private static ItemQuality ParseCrystalQuality(int raw, string message) =>
		Enum.IsDefined(typeof(ItemQuality), raw) && SpellCrystal.IsAllowedQuality((ItemQuality)raw)
			? (ItemQuality)raw
			: throw new InvalidOperationException(message);

	/// <summary>The saved crystal, which must exist and hold a spell the weapon can cast.</summary>
	private static SpellCrystal RestoreCrystal(string path, MagicStaff staff)
	{
		var crystal = !string.IsNullOrEmpty(path) && ResourceLoader.Exists(path) ? ResourceLoader.Load(path) as SpellCrystal : null;
		return staff.Accepts(crystal) ? crystal : throw new InvalidOperationException($"Invalid saved crystal: {path}");
	}

	internal static List<RolledAffixSaveData> CaptureAffixes(Godot.Collections.Array<RolledAffix> affixes)
	{
		var list = new List<RolledAffixSaveData>();
		foreach (RolledAffix affix in affixes ?? new Godot.Collections.Array<RolledAffix>())
		{
			if (affix != null)
			{
				list.Add(CaptureAffix(affix));
			}
		}

		return list;
	}

	internal static Godot.Collections.Array<RolledAffix> BuildAffixes(List<RolledAffixSaveData> saved)
	{
		var affixes = new Godot.Collections.Array<RolledAffix>();
		foreach (RolledAffixSaveData data in saved ?? [])
		{
			affixes.Add(BuildAffix(data));
		}

		return affixes;
	}

	private static RolledAffixSaveData CaptureAffix(RolledAffix affix) => new()
	{
		NameFragment = affix.NameFragment,
		Group = affix.Group,
		Kind = (int)affix.Kind,
		Modifiers = CaptureModifiers(affix.Modifiers),
	};

	private static RolledAffix BuildAffix(RolledAffixSaveData data)
	{
		if (!Enum.IsDefined(typeof(AffixKind), data.Kind)) { throw new InvalidOperationException("Invalid saved affix kind."); }
		return new RolledAffix
		{
			NameFragment = data.NameFragment,
			Group = data.Group ?? "",
			Kind = (AffixKind)data.Kind,
			Modifiers = BuildModifiers(data.Modifiers),
		};
	}

	internal static List<StatModifierSaveData> CaptureModifiers(IEnumerable<StatModifier> modifiers) =>
		(modifiers ?? []).Where(modifier => modifier != null)
			.Select(modifier => new StatModifierSaveData { Stat = (int)modifier.Stat, Op = (int)modifier.Op, Value = modifier.Value })
			.ToList();

	internal static StatModifier[] BuildModifiers(List<StatModifierSaveData> saved) => (saved ?? []).Select(modifier =>
		Enum.IsDefined(typeof(StatType), modifier.Stat) && Enum.IsDefined(typeof(ModifierOp), modifier.Op) && float.IsFinite(modifier.Value)
			? new StatModifier { Stat = (StatType)modifier.Stat, Op = (ModifierOp)modifier.Op, Value = modifier.Value }
			: throw new InvalidOperationException("Invalid saved modifier.")).ToArray();

}