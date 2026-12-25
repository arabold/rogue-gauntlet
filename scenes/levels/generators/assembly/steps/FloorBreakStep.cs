using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Another floor material breaking through in the room's corners, such as slabs cracked open over lava: each patch takes
/// a corner tile and spreads along its walls. Cosmetic and walked across. Put it after the furniture, which it keeps
/// clear of, as of doorways.
/// </summary>
[Tool, GlobalClass]
public partial class FloorBreakStep : FurnishingStep
{
	[Export] public FloorMaterial Material { get; set; }
	/// <summary>Fewest and most tiles one break covers, its corner included; furniture may leave room for fewer.</summary>
	private const int FewestTiles = 2, MostTiles = 4;

	public override string[] Validate()
	{
		var errors = new List<string>();
		if (string.IsNullOrWhiteSpace(Id)) errors.Add($"{GetType().Name}: assign a stable ID.");
		errors.AddRange(Material == null ? [$"Step {Id}: assign the broken floor's material."] : Material.Validate().Select(error => $"Step {Id}: {error}"));
		return errors.ToArray();
	}

	public override int Furnish(RoomBlueprint room, RandomNumberGenerator rng)
	{
		if (room.Floor.Library?.ResourcePath != Material.Library.ResourcePath) return 0;
		var corners = room.WallRuns.Where(room.StartsAtCorner).Select(run => run.Start)
			.Concat(room.WallRuns.Where(room.EndsAtCorner).Select(run => run.Last)).Distinct().ToList();
		Shuffle(corners, rng);
		int count = 0, limit = Limit(room);
		foreach (var corner in corners)
		{
			if (count >= limit) break;
			if (!IsClear(room, corner)) continue;
			var broken = new List<Vector2I> { corner };
			int size = rng.RandiRange(FewestTiles, MostTiles);
			while (broken.Count < size)
			{
				var next = broken.SelectMany(tile => MapData.CardinalOffsets.Select(offset => tile + offset)).Distinct()
					.Where(tile => !broken.Contains(tile) && IsClear(room, tile) && MapData.CardinalOffsets.Any(offset => !room.Footprint.IsFloor(tile + offset)))
					.ToList();
				if (next.Count == 0) break;
				broken.Add(next[rng.RandiRange(0, next.Count - 1)]);
			}
			foreach (var tile in broken)
			{
				var area = RoomFootprint.TileArea(RoomFootprint.TileCenter(tile));
				room.AddFloorPatch(area, Material);
				room.AddFloorFeature(area.Grow(-.6f), holdsFurniture: false);
			}
			count++;
		}
		return count;
	}

	private static bool IsClear(RoomBlueprint room, Vector2I tile)
	{
		if (!room.IsFloor(tile) || room.Channels.ContainsKey(tile) || room.Doorways.Any(doorway => doorway.Tile == tile)) return false;
		return !room.HasFurniture(RoomFootprint.TileArea(RoomFootprint.TileCenter(tile)).Grow(-.6f));
	}
}