using Godot;

/// <summary>
/// One pack a floor's mob factory drew: its member scenes, which spawn together in one room, and whether it lives in
/// water (<see cref="MonsterHabitat.Water"/>), so generation stands it in a pool instead.
/// </summary>
public sealed record EncounterPack(PackedScene[] Members, bool InWater);
