using System.Linq;
using Godot;

/// <summary>A centerpiece in the middle of the room, aligned with its axis, with nearby fallbacks when blocked.</summary>
[Tool, GlobalClass]
public partial class CenterStep : FurnishingStep
{
	/// <summary>Also tries the centerpiece turned across the room.</summary>
	[Export] public bool AllowCrosswise { get; set; } = true;

	public CenterStep() => MaximumCount = 1;

	public override int Furnish(RoomBlueprint room, RandomNumberGenerator rng)
	{
		var middle = Middle(room);
		int count = 0, limit = Limit(room);
		var plan = Next(room, rng, out var choice);
		Vector2[] offsets = [Vector2.Zero, new(0, -2), new(0, 2), new(-2, 0), new(2, 0), new(0, -4), new(0, 4)];
		foreach (var offset in offsets)
		{
			if (count >= limit || plan.IsEmpty) break;
			for (int turn = 0; turn < (AllowCrosswise ? 2 : 1); turn++)
			{
				var basis = new Basis(Vector3.Up, turn * Mathf.Pi / 2);
				var center = (new Transform3D(basis, Vector3.Zero) * plan.Bounds()).GetCenter();
				var at = new Transform3D(basis, new Vector3(middle.X + offset.X - center.X, 0, middle.Y + offset.Y - center.Z));
				if (!TryPlace(room, choice, plan, at)) continue;
				count++;
				plan = Next(room, rng, out choice);
				break;
			}
		}
		return count;
	}

	/// <summary>The middle of the room's bounds, or the floor tile nearest it when an L's cut or a U's recess leaves it open.</summary>
	private static Vector2 Middle(RoomBlueprint room)
	{
		var center = room.Interior.GetCenter();
		var tile = new Vector2I(Mathf.RoundToInt(center.X / Room.TileSize), Mathf.RoundToInt(center.Y / Room.TileSize));
		return room.Footprint.IsFloor(tile)
			? center
			: room.Footprint.Tiles.Select(floor => RoomBlueprint.XZ(RoomFootprint.TileCenter(floor))).MinBy(point => point.DistanceSquaredTo(center));
	}
}
