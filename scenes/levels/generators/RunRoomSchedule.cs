using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// The rooms a run draws for itself across all realms: its rare rooms (<see cref="RoomRole.Rare"/>) and its dens
/// (<see cref="RoomRole.Den"/>). Each stands on a floor of its own, and no realm holds two of a kind, so a run never has
/// them all. Drawn from the run seed alone, so every floor and every layout attempt of a run agree on them.
/// </summary>
public static class RunRoomSchedule
{
	/// <summary>One room the run can still draw, with the depths open to it.</summary>
	private sealed record Entry(RoomDefinition Room, Realm Realm, float Weight, List<uint> Depths);

	/// <summary>
	/// The run's rooms by depth, on floors <paramref name="eligible"/> leaves open: <see cref="WorldAtlas.RareRooms"/> rare
	/// rooms first, then as many dens as the run rolls between <see cref="WorldAtlas.MinimumDens"/> and
	/// <see cref="WorldAtlas.MaximumDens"/>, fewer when no realm has a floor left for one.
	/// </summary>
	public static Dictionary<uint, RoomDefinition> Draw(WorldAtlas atlas, IReadOnlyList<RoomDefinition> catalog, ulong runSeed, Func<uint, bool> eligible)
	{
		var drawn = new Dictionary<uint, RoomDefinition>();
		Draw(drawn, atlas, catalog, runSeed, eligible, RoomRole.Rare, "rare", atlas.RareRooms);
		using var rng = GenerationRandom.Create(runSeed, GenerationRandom.RealmContent, "dens");
		Draw(drawn, atlas, catalog, runSeed, eligible, RoomRole.Den, "den", rng.RandiRange(atlas.MinimumDens, Mathf.Max(atlas.MinimumDens, atlas.MaximumDens)));
		return drawn;
	}

	/// <summary>
	/// Adds <paramref name="count"/> rooms of <paramref name="role"/> to <paramref name="drawn"/>. Each is drawn by weight
	/// from the candidates with a floor left in their window, then one of those floors, and its realm draws no other.
	/// </summary>
	private static void Draw(Dictionary<uint, RoomDefinition> drawn, WorldAtlas atlas, IReadOnlyList<RoomDefinition> catalog, ulong runSeed,
		Func<uint, bool> eligible, RoomRole role, string stream, int count)
	{
		var candidates = RealmFloor.Placements(catalog).Where(candidate => candidate.Placement.Role == role).ToList();
		if (candidates.Count == 0) return;
		var open = new List<Entry>();
		foreach (var realm in atlas.Realms.Where(realm => realm != null))
		{
			var here = candidates.Where(candidate => candidate.Room.SupportsLook(realm.Look)).ToList();
			var places = here.Count == 0 ? [] : atlas.PlacesOf(realm, runSeed)
				.Where(place => place != null && !drawn.ContainsKey(place.Depth) && eligible(place.Depth)).ToList();
			foreach (var (room, placement, key) in here)
				if (places.Where(place => placement.Admits(place, key)).Select(place => place.Depth).ToList() is { Count: > 0 } depths)
					open.Add(new(room, realm, placement.Weight, depths));
		}
		for (int index = 0; index < count && open.Count > 0; index++)
		{
			using var rng = GenerationRandom.Create(runSeed, GenerationRandom.RealmContent, $"{stream}:{index}");
			var pick = Weighted.Pick(open, entry => entry.Weight, rng);
			drawn[pick.Depths[rng.RandiRange(0, pick.Depths.Count - 1)]] = pick.Room;
			open.RemoveAll(entry => entry.Realm == pick.Realm || entry.Room == pick.Room);
		}
	}
}
