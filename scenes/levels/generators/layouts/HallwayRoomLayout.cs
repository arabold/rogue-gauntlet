using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// A house plan: one hallway runs the length of the floor, in any of the four directions, with the entrance at one end
/// and the goal at the other, side halls branch off it toward the map edge, and rooms line both sides of every hall. With cell-sized
/// <see cref="HallRoomLayout.SideRooms"/> it becomes a prison block.
/// </summary>
[Tool]
[GlobalClass]
public partial class HallwayRoomLayout : HallRoomLayout
{
	public override bool TurnsMap => true;

	protected override List<BranchPoint> LayCore(MapData map, FloorPlan plan, FloorBuildContext context, Dictionary<Vector2I, int> halls)
	{
		var rng = context.Rng;
		bool horizontal = map.Width != map.Height ? map.Width > map.Height : rng.Randf() < .5f;
		int length = horizontal ? map.Width : map.Height;
		int across = horizontal ? map.Height : map.Width;
		int line = across / 2 + rng.RandiRange(-across / 8, across / 8);
		// Walking order counts from the entrance's end, which is either end of the hallway.
		bool reversed = rng.Randf() < .5f;
		Vector2I OnHall(int order, int offset = 0) => At(horizontal, reversed ? length - 1 - order : order, line + offset);
		for (int order = 1; order < length - 1; order++) halls[OnHall(order)] = order;

		var progressionOptions = CreateRoomOptions(context, isProgressionRoom: true);
		var entrance = context.Pool.CreateEntrance(rng, progressionOptions);
		if (!Attach(map, plan, entrance, halls, (order, _) => -order, rng, out int start))
		{
			entrance.Free();
			return null;
		}
		var goal = CreateGoal(context, progressionOptions);
		if (!Attach(map, plan, goal, halls, (order, _) => order, rng, out int end) || end <= start + MinimumHallLength)
		{
			goal.Free();
			return null;
		}

		// The main hallway runs from the entrance's doorway to the goal's, so the walk between them passes every room.
		foreach (var tile in halls.Where(pair => pair.Value < start || pair.Value > end).Select(pair => pair.Key).ToList())
			halls.Remove(tile);

		// Side halls leave from evenly spaced points, alternating sides.
		var points = new List<BranchPoint>();
		int side = rng.Randf() < .5f ? 1 : -1;
		for (int index = 0; index < Branches; index++, side = -side)
		{
			int order = start + (end - start) * (index + 1) / (Branches + 1);
			var from = OnHall(order);
			points.Add(new BranchPoint(from, OnHall(order, side) - from, order));
		}
		return points;
	}

	private static Vector2I At(bool horizontal, int along, int across) => horizontal ? new(along, across) : new(across, along);
}