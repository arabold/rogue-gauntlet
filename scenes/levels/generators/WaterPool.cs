using System.Collections.Generic;
using Godot;

/// <summary>
/// The joined water tiles a water monster can swim in, kept a margin off their banks: where it gets closest to a point on
/// land, and the way there around banks and islands.
/// </summary>
public sealed class WaterPool
{
	private const float Half = Room.TileSize / 2f;
	private readonly Dictionary<Vector2I, Rect2> _water = [];
	private readonly MapData _map;
	private Vector2I _here, _there, _next;

	/// <summary>
	/// Fills out from the tile at <paramref name="home"/> over every joined water tile of <paramref name="floor"/>, no
	/// farther than <paramref name="range"/> from it, so one monster does not hold a whole lake.
	/// </summary>
	public WaterPool(GeneratedFloor floor, Vector3 home, float range, float bankMargin)
	{
		var map = _map = floor.Map;
		var start = map.WorldToTile(home);
		var tiles = new HashSet<Vector2I> { start };
		var open = new Queue<Vector2I>(tiles);
		while (open.TryDequeue(out var tile))
			foreach (var offset in MapData.CardinalOffsets)
			{
				var next = tile + offset;
				if (floor.IsWater(next) && ((Vector3)map.TileToWorld(next)).HorizontalDistanceTo(home) <= range && tiles.Add(next)) open.Enqueue(next);
			}
		foreach (var tile in tiles)
		{
			Vector2 low = ((Vector3)map.TileToWorld(tile)).Xz() - Vector2.One * Half, high = low + Vector2.One * Room.TileSize;
			if (!tiles.Contains(tile + Vector2I.Left)) low.X += bankMargin;
			if (!tiles.Contains(tile + Vector2I.Right)) high.X -= bankMargin;
			if (!tiles.Contains(tile + Vector2I.Up)) low.Y += bankMargin;
			if (!tiles.Contains(tile + Vector2I.Down)) high.Y -= bankMargin;
			_water[tile] = new Rect2(low, high - low);
		}
	}

	/// <summary>Whether <paramref name="point"/> lies over this water, a bank's margin included.</summary>
	public bool Contains(Vector3 point) => _water.ContainsKey(_map.WorldToTile(point));

	/// <summary>
	/// Moves from <paramref name="from"/>, in the water, toward the spot in it nearest to <paramref name="point"/>, by at
	/// most <paramref name="distance"/>.
	/// </summary>
	public Vector3 Swim(Vector3 from, Vector3 point, float distance)
	{
		Vector2I here = NearestTile(from), there = NearestTile(point);
		// Called every tick while the tiles rarely change, so the way is searched only when they do.
		if (here != there && (here, there) != (_here, _there)) (_here, _there, _next) = (here, there, NextTile(here, there));
		Vector3 goal = Clamp(there, point);
		return from.MoveToward((here == there ? goal : Clamp(_next, goal)) with { Y = from.Y }, distance);
	}

	private Vector2I NearestTile(Vector3 point)
	{
		Vector2I nearest = default;
		float best = float.PositiveInfinity;
		foreach (Vector2I tile in _water.Keys)
		{
			float distance = Clamp(tile, point).HorizontalDistanceTo(point);
			if (distance < best) (best, nearest) = (distance, tile);
		}
		return nearest;
	}

	private Vector3 Clamp(Vector2I tile, Vector3 point)
	{
		var spot = point.Xz().Clamp(_water[tile].Position, _water[tile].End);
		return new Vector3(spot.X, point.Y, spot.Y);
	}

	/// <summary>The first tile on the shortest way from <paramref name="here"/> to <paramref name="there"/>, searched back from the goal.</summary>
	private Vector2I NextTile(Vector2I here, Vector2I there)
	{
		var seen = new HashSet<Vector2I> { there };
		var open = new Queue<Vector2I>(seen);
		while (open.TryDequeue(out var tile))
			foreach (var offset in MapData.CardinalOffsets)
			{
				var next = tile + offset;
				if (next == here) return tile;
				if (_water.ContainsKey(next) && seen.Add(next)) open.Enqueue(next);
			}
		return here;
	}
}