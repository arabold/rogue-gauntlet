using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The rare rooms of a run (<see cref="RoomRole.Rare"/>): <see cref="WorldAtlas.RareRooms"/> of all the realms' candidates,
/// each on a floor of its own in a realm of its own, so most runs miss most of them. Drawn from the run seed alone, so
/// every floor and every layout attempt of a run agree on them.
/// </summary>
public static class RareRoomSchedule
{
	/// <summary>One room the run can still draw, with the depths open to it.</summary>
	private sealed record Entry(RoomDefinition Room, Realm Realm, float Weight, List<uint> Depths);

	/// <summary>
	/// The run's rare room by depth. A room is drawn by weight from the candidates that <paramref name="eligible"/> leaves
	/// a floor in their window, then one of those floors, and its realm draws no other.
	/// </summary>
	public static Dictionary<uint, RoomDefinition> Draw(WorldAtlas atlas, IReadOnlyList<RoomDefinition> catalog, ulong runSeed, Func<uint, bool> eligible)
	{
		var drawn = new Dictionary<uint, RoomDefinition>();
		var candidates = RealmFloor.Placements(catalog).Where(candidate => candidate.Placement.Role == RoomRole.Rare).ToList();
		if (candidates.Count == 0) return drawn;
		var open = new List<Entry>();
		foreach (var realm in atlas.Realms.Where(realm => realm != null))
		{
			var here = candidates.Where(candidate => candidate.Room.SupportsLook(realm.Look)).ToList();
			var places = here.Count == 0 ? [] : atlas.PlacesOf(realm, runSeed).Where(place => place != null && eligible(place.Depth)).ToList();
			foreach (var (room, placement, key) in here)
				if (places.Where(place => placement.Admits(place, key)).Select(place => place.Depth).ToList() is { Count: > 0 } depths)
					open.Add(new(room, realm, placement.Weight, depths));
		}
		for (int index = 0; index < atlas.RareRooms && open.Count > 0; index++)
		{
			using var rng = GenerationRandom.Create(runSeed, GenerationRandom.RealmContent, $"rare:{index}");
			var pick = Weighted.Pick(open, entry => entry.Weight, rng);
			drawn[pick.Depths[rng.RandiRange(0, pick.Depths.Count - 1)]] = pick.Room;
			open.RemoveAll(entry => entry.Realm == pick.Realm || entry.Room == pick.Room);
		}
		return drawn;
	}
}