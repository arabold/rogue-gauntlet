using System;
using System.Collections.Generic;
using System.Globalization;

/// <summary>How a run stands: still playable, or ended.</summary>
public enum RunOutcome
{
	InProgress = 0,
	/// <summary>The hero died. The slot keeps the run as a record (seed, class and what it reached) but cannot resume it.</summary>
	Died = 1,
	/// <summary>The hero shattered the World-Anchor on Depth 25. Kept as a non-resumable completion record.</summary>
	Won = 2,
}

/// <summary>
/// Versioned save payload for one independent game slot.
/// </summary>
public sealed class SaveGame
{

	public const int CurrentVersion = 228;

	/// <summary>Default class for a new run.</summary>
	public const string DefaultCharacterClassId = "barbarian";

	public int Version { get; set; } = CurrentVersion;
	public int SlotId { get; set; }
	public RunOutcome Outcome { get; set; }
	public string RunId { get; set; } = string.Empty;
	public string CreatedAtUtc { get; set; } = string.Empty;
	public string SavedAtUtc { get; set; } = string.Empty;
	/// <summary>Character class chosen at run start.</summary>
	public string CharacterClassId { get; set; } = DefaultCharacterClassId;
	public ulong Seed { get; set; }
	public uint DungeonDepth { get; set; } = 1;
	/// <summary>What the run recorded about itself, its play time included; a fallen run's record keeps it.</summary>
	public RunStatistics Statistics { get; set; } = new();
	/// <summary>Loot rolls drawn this run; persisted so the seeded drop sequence resumes.</summary>
	public uint LootRollsConsumed { get; set; }
	public PlayerSaveData Player { get; set; } = new();
	public WorldSaveData World { get; set; } = new();
	public IdentificationSaveData Identification { get; set; } = new();
	/// <summary>Chronological player log entries displayed in the Notes tab.</summary>
	public List<NoteEntrySaveData> Notes { get; set; } = [];
}

/// <summary>One persisted entry from the hero's run log (<see cref="NotesTab"/>).</summary>
public sealed class NoteEntrySaveData
{
	public string Message { get; set; } = string.Empty;
	public int Severity { get; set; }
}

/// <summary>
/// Per-run identification state. Stores both which item types the player has
/// discovered and the full type-to-appearance assignment for a same-version round trip.
/// </summary>
public sealed class IdentificationSaveData
{
	public List<string> IdentifiedTypeIds { get; set; } = [];
	public List<AppearanceAssignmentSaveData> Assignments { get; set; } = [];
}

/// <summary>One persisted disguise: which appearance an item type wore this run.</summary>
public sealed class AppearanceAssignmentSaveData
{
	public string TypeId { get; set; } = string.Empty;
	public string AppearanceDescriptor { get; set; } = string.Empty;
}

/// <summary>What a slot holds, for the menu and the death screen.</summary>
public sealed class SaveSlotMetadata
{
	public int SlotId { get; set; }
	public bool HasSave { get; set; }
	/// <summary>The slot reads as a current-version save, playable or ended.</summary>
	public bool CanLoad { get; set; }
	/// <summary>The slot holds a run of the current version, in progress or ended; a new run may take any other slot.</summary>
	public bool HoldsRun => HasSave && CanLoad;
	public RunOutcome Outcome { get; set; }
	public string RunId { get; set; } = string.Empty;
	public string CharacterClassId { get; set; } = string.Empty;
	public string SavedAtUtc { get; set; } = string.Empty;
	/// <summary>When the run was last saved, in UTC; null for a slot without a readable time.</summary>
	public DateTime? SavedAt => DateTime.TryParse(SavedAtUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime saved)
		? saved : null;
	public uint DungeonDepth { get; set; }
	public int XpLevel { get; set; }
	public int Gold { get; set; }
	/// <summary>What the run recorded about itself, for the end screen.</summary>
	public RunStatistics Statistics { get; set; }
}

public sealed class PlayerSaveData
{
	public int ArmorCracks { get; set; }
	public double ArmorRecovery { get; set; }
	public bool ApplyTransform { get; set; } = true;
	public Vector3SaveData Position { get; set; } = new();
	public Vector3SaveData Rotation { get; set; } = new();
	public PlayerStatsSaveData Stats { get; set; } = new();
	public InventorySaveData Inventory { get; set; } = new();
	public PlayerActionSaveData Actions { get; set; } = new();
	public List<ActiveBuffSaveData> Buffs { get; set; } = [];
}

/// <summary>One lasting effect's activation on the player: its kind and settings, its look, its clock and its source.</summary>
public sealed class ActiveBuffSaveData
{
	/// <summary>The effect's kind and the settings that kind adds (<see cref="LastingEffect.CaptureSaveData"/>).</summary>
	public LastingEffectSaveData Effect { get; set; }
	public string Name { get; set; } = "";
	/// <summary>The effect's own end line (<see cref="LastingEffect.EndMessage"/>); its start has already been said.</summary>
	public string EndMessage { get; set; } = "";
	/// <summary>The look's file; empty for an effect without one.</summary>
	public string ConditionPath { get; set; } = "";
	public string SourcePath { get; set; } = "";
	public bool HasSource { get; set; }
	public bool Permanent { get; set; }
	public double Remaining { get; set; }
	public double TickProgress { get; set; }
	/// <summary>Ticks a timed effect may still deal (<see cref="ActiveBuff.Dose.TicksLeft"/>).</summary>
	public int TicksLeft { get; set; }
	/// <summary>Seconds the hero's kills may still add (<see cref="ActiveBuff.ExtendOnKill"/>).</summary>
	public float KillSecondsLeft { get; set; }
	/// <summary>What set it (<see cref="ActiveBuff.Credit"/>), so a loaded poison still names its monster.</summary>
	public DamageCredit Credit { get; set; }
}

public sealed class PlayerActionSaveData
{
	public List<QuickItemBindingSaveData> QuickSlots { get; set; } = [];
	public Dictionary<string, float> VarietyCooldowns { get; set; } = [];
	public int DodgeChargesRemaining { get; set; }
	public float DodgeRechargeRemaining { get; set; }
	public float DodgeIntervalRemaining { get; set; }
	public float ClassActionRechargeRemaining { get; set; }
	public float RecoveryLockoutRemaining { get; set; }
	public void ValidateCombatTimers()
	{
		if (DodgeChargesRemaining < 0
			|| !float.IsFinite(DodgeRechargeRemaining) || DodgeRechargeRemaining < 0
			|| !float.IsFinite(DodgeIntervalRemaining) || DodgeIntervalRemaining < 0
			|| !float.IsFinite(ClassActionRechargeRemaining) || ClassActionRechargeRemaining < 0
			|| !float.IsFinite(RecoveryLockoutRemaining) || RecoveryLockoutRemaining < 0)
			throw new System.Text.Json.JsonException("Invalid combat cooldown or recovery duration in current-version save.");
	}
}

public sealed class QuickItemBindingSaveData
{
	public int SlotIndex { get; set; }
	public string Kind { get; set; } = "Unassigned";
	public string DefinitionPath { get; set; } = string.Empty;
	public string InstanceId { get; set; } = string.Empty;
}

public sealed class PlayerStatsSaveData
{
	public float Health { get; set; }
	public float Mana { get; set; }
	public int Xp { get; set; }
	public int XpLevel { get; set; }
	public int Gold { get; set; }

	// Primary attributes with standard new-character defaults.
	public float BaseStrength { get; set; } = 10;
	public float BaseDexterity { get; set; } = 10;
	public float BaseVitality { get; set; } = 10;
	public float BaseIntelligence { get; set; } = 10;

	public float BaseSpeed { get; set; }
	public float BaseMaxHealth { get; set; }
	public float BaseMaxMana { get; set; }
	public float ManaRegenRate { get; set; }
	public float BaseMinDamage { get; set; }
	public float BaseMaxDamage { get; set; }
	public float BaseCritChance { get; set; }
	public float BaseArmor { get; set; }
	public float XpModifier { get; set; } = 1f;
	public float GoldModifier { get; set; } = 1f;
}

public sealed class InventorySaveData
{
	/// <summary>The worn <see cref="Backpack"/>'s definition, which sets the capacity.</summary>
	public string PackPath { get; set; } = string.Empty;
	public List<ItemEntrySaveData> Items { get; set; } = [];
	public List<EquippedItemSaveData> EquippedItems { get; set; } = [];
	/// <summary>The instance id of the bolt stack a crossbow's heavy shot fires from; empty without bolts.</summary>
	public string LoadedBoltsInstanceId { get; set; } = string.Empty;
}

public sealed class ItemEntrySaveData
{
	public string ItemPath { get; set; } = string.Empty;
	public string InstanceId { get; set; } = string.Empty;
	public FoodItemSaveData Food { get; set; }
	public int Quantity { get; set; }

	// Quality state: EquipableItem and SpellCrystal (IQualityItem) records persist Quality; non-quality items leave it at -1.
	public int Quality { get; set; } = -1;
	public string QualityAdjective { get; set; } = string.Empty;
	public bool AttributesKnown { get; set; } = true;
	public int VolatilityHits { get; set; }
	/// <summary>The potion a weapon is coated with, empty for none, and the hits it still lasts.</summary>
	public string CoatingPath { get; set; } = string.Empty;
	public int CoatingHits { get; set; }
	public string CurseId { get; set; }
	public bool IsBargain { get; set; }
	public bool CurseStatusKnown { get; set; } = true;
	/// <summary>Whether Detect Magic sensed the equipment's magic, so every property shows its name.</summary>
	public bool MagicSensed { get; set; }
	/// <summary>How far wearing the equipment has taught its hidden numbers, from 0 to 1.</summary>
	public float Familiarity { get; set; }
	/// <summary>A Rare's own name; empty for every other item.</summary>
	public string RareName { get; set; } = string.Empty;
	public float MagnitudeScale { get; set; }
	public List<RolledAffixSaveData> Affixes { get; set; } = [];
	/// <summary>The crystal definition a wand or staff holds; empty for other items.</summary>
	public string CrystalPath { get; set; } = string.Empty;
	/// <summary>Rarity of the socketed crystal on a wand or staff.</summary>
	public int CrystalQuality { get; set; } = (int)ItemQuality.Normal;
}

public sealed class RolledAffixSaveData
{
	public string NameFragment { get; set; } = string.Empty;
	public string Group { get; set; } = string.Empty;
	public int Kind { get; set; }
	public List<StatModifierSaveData> Modifiers { get; set; } = [];
}

public sealed class StatModifierSaveData
{
	public int Stat { get; set; }
	public int Op { get; set; }
	public float Value { get; set; }
}

public sealed class EquippedItemSaveData
{
	public string ItemInstanceId { get; set; } = string.Empty;
	public string Slot { get; set; } = string.Empty;
}

public sealed class Vector3SaveData
{
	public float X { get; set; }
	public float Y { get; set; }
	public float Z { get; set; }
}

public sealed class WorldSaveData
{
	public List<LevelItemDeltaSaveData> ItemChanges { get; set; } = [];
	public List<string> ClearedEntityIds { get; set; } = [];
	public List<RevealedLevelSaveData> RevealedLevels { get; set; } = [];
}

public sealed class LevelItemDeltaSaveData
{
	public uint Depth { get; set; }
	public List<string> RemovedItemIds { get; set; } = [];
	public List<WorldItemSaveData> Overrides { get; set; } = [];
	public List<WorldItemSaveData> AddedItems { get; set; } = [];
	public List<RewardSourceSaveData> ActivatedSources { get; set; } = [];
}

public sealed class WorldItemSaveData
{
	public ItemEntrySaveData Item { get; set; }
	public Vector3SaveData Position { get; set; }
}

/// <summary>Only activated sources need a descriptor; their item outcomes still regenerate from their seed.</summary>
public sealed class RewardSourceSaveData
{
	public string SourceId { get; set; }
	public string TablePath { get; set; }
	public string PolicyPath { get; set; }
	public float Chance { get; set; }
	public int CountMin { get; set; }
	public int CountMax { get; set; }
	/// <summary>The hero's pack capacity when the source opened: replays reroll the same outgrown packs, even after an upgrade.</summary>
	public int PackCapacity { get; set; }
	public Vector3SaveData Position { get; set; }
}

/// <summary>
/// Exploration deltas for one dungeon depth. The map regenerates deterministically
/// from its seed; explored tiles, door access and found plates are replayed on top.
/// </summary>
public sealed class RevealedLevelSaveData
{
	public uint DungeonDepth { get; set; }
	/// <summary>Row-major indices in the eight-samples-per-tile discovery grid.</summary>
	public List<int> ExploredSamples { get; set; } = [];
	public List<DoorAccessSaveData> Doors { get; set; } = [];
	public List<string> DiscoveredPlateIds { get; set; } = [];
	/// <summary>Whether the hero mapped this floor (<see cref="FloorDiscovery.Map"/>).</summary>
	public bool Mapped { get; set; }
}

public sealed class FoodItemSaveData
{
	public bool IsPoisoned { get; set; }
}
/// <summary>Access deviation from a seeded floor, independent of explored-space history.</summary>
public sealed class DoorAccessSaveData
{
	public string ConnectionId { get; set; } = "";
	public bool IsDiscovered { get; set; } = true;
	public bool IsLocked { get; set; }
	public bool IsOpen { get; set; }
	public void Validate()
	{
		if (string.IsNullOrWhiteSpace(ConnectionId) || IsOpen && (!IsDiscovered || IsLocked))
			throw new System.InvalidOperationException("Invalid saved door access state.");
	}
}