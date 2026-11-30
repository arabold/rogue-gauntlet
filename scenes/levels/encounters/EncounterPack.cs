using Godot;

/// <summary>
/// One pack a floor's mob factory drew: its member scenes, which spawn together in one room, and whether it lives in
/// water (<see cref="MonsterHabitat.Water"/>), so generation stands it in a pool instead. Land packs carry each
/// distinct member type's authored spawn preference, when present.
/// </summary>
public sealed record EncounterPack(PackedScene[] Members, bool InWater, MonsterSpawnProfile[] SpawnProfiles);
