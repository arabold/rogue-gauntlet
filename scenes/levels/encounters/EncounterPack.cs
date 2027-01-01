using Godot;

/// <summary>
/// One pack a floor's mob factory drew: its member scenes, which spawn together in one room, and whether it lives in
/// water (<see cref="MonsterHabitat.Water"/>), so generation stands it in a pool instead. Land packs that prefer rooms
/// carry each distinct member type's authored spawn preference; a lair's resident carries the room it lives in
/// (<see cref="Lair.RoomId"/>, -1 for every other pack).
/// </summary>
public sealed record EncounterPack(PackedScene[] Members, bool InWater, MonsterSpawnProfile[] SpawnProfiles, int LairRoomId = -1, PackedScene AmbushScene = null,
	PackedScene BuriedScene = null, PackedScene NestScene = null)
{
	/// <summary>Whether <paramref name="member"/> lies in a grave: <see cref="BuriedScene"/> is a variant that inherits its scene.</summary>
	public bool Buries(PackedScene member) => member != null && IsVariantOf(BuriedScene, member.ResourcePath);

	internal static bool IsVariantOf(PackedScene variant, string basePath) =>
		variant?.GetState().GetNodeInstance(0)?.ResourcePath == basePath;
}