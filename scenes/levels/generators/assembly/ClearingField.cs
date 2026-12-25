using System;
using System.Collections.Generic;
using Godot;

/// <summary>
/// How far each point of a room's floor lies from anything: walls, floor props, columns, pits and water, and floor
/// features such as grates and rugs. A large value marks an empty clearing; the interior pass fills the widest one and
/// tests hold rooms to a largest clearing. Measured on a half-metre grid over the room's bounds; plain C#.
/// </summary>
public sealed class ClearingField
{
	/// <summary>Grid spacing in metres.</summary>
	public const float Cell = .5f;
	private const float Diagonal = 1.41421356f;

	private readonly Rect2 _bounds;
	private readonly int _width, _height;
	private readonly bool[,] _floor;
	private readonly float[,] _distance;

	private ClearingField(Rect2 bounds, bool[,] floor, bool[,] occupied)
	{
		_bounds = bounds;
		_width = floor.GetLength(0);
		_height = floor.GetLength(1);
		_floor = floor;
		_distance = Distances(floor, occupied);
	}

	/// <summary>
	/// Measures the room as it stands: everything placed so far counts, and so does every floor feature. With
	/// <paramref name="walkways"/>, reserved circulation (door-to-door spines, doorway approaches, the space in front of a
	/// chest or desk) counts too: it is floor in use, not an empty clearing. Without, the field measures room to walk.
	/// </summary>
	public static ClearingField Measure(RoomBlueprint room, bool walkways = true)
	{
		var bounds = room.Interior;
		int width = Mathf.CeilToInt(bounds.Size.X / Cell), height = Mathf.CeilToInt(bounds.Size.Y / Cell);
		var floor = new bool[width, height];
		var occupied = new bool[width, height];
		for (int x = 0; x < width; x++)
		for (int z = 0; z < height; z++)
		{
			var tile = TileAt(CellCenter(bounds, x, z));
			floor[x, z] = room.Footprint.IsFloor(tile);
			occupied[x, z] = floor[x, z] && !room.IsFloor(tile);
		}
		foreach (var wall in room.WallBoxes) Mark(bounds, occupied, RoomBlueprint.XZ(wall));
		foreach (var piece in room.Pieces)
			if (piece.Prop.Mount == PropMount.Floor) Mark(bounds, occupied, RoomBlueprint.XZ(piece.Envelope));
		foreach (var feature in room.FloorFeatures) Mark(bounds, occupied, feature.Area);
		if (walkways)
			foreach (var area in room.Reserved) Mark(bounds, occupied, area);
		return new ClearingField(bounds, floor, occupied);
	}

	/// <summary>Marks every cell whose center lies in <paramref name="area"/>.</summary>
	private static void Mark(Rect2 bounds, bool[,] occupied, Rect2 area)
	{
		int x0 = Mathf.Max(0, Mathf.CeilToInt((area.Position.X - bounds.Position.X) / Cell - .5f));
		int x1 = Mathf.Min(occupied.GetLength(0) - 1, Mathf.FloorToInt((area.End.X - bounds.Position.X) / Cell - .5f));
		int z0 = Mathf.Max(0, Mathf.CeilToInt((area.Position.Y - bounds.Position.Y) / Cell - .5f));
		int z1 = Mathf.Min(occupied.GetLength(1) - 1, Mathf.FloorToInt((area.End.Y - bounds.Position.Y) / Cell - .5f));
		for (int x = x0; x <= x1; x++)
		for (int z = z0; z <= z1; z++)
			occupied[x, z] = true;
	}

	/// <summary>Metres from <paramref name="point"/> to the nearest occupied point; 0 when occupied or off the floor.</summary>
	public float At(Vector2 point)
	{
		int x = Mathf.FloorToInt((point.X - _bounds.Position.X) / Cell), z = Mathf.FloorToInt((point.Y - _bounds.Position.Y) / Cell);
		return x < 0 || z < 0 || x >= _width || z >= _height ? 0 : _distance[x, z];
	}

	/// <summary>
	/// The free floor point farthest from anything, with its distance; the first in scan order on ties, so results are
	/// stable. <paramref name="skip"/> leaves out points the caller has given up on. Clearance 0 when nothing is free.
	/// </summary>
	public (Vector2 Point, float Clearance) Widest(Func<Vector2, bool> skip = null)
	{
		(Vector2 Point, float Clearance) best = (_bounds.GetCenter(), 0);
		for (int x = 0; x < _width; x++)
		for (int z = 0; z < _height; z++)
		{
			if (!_floor[x, z] || _distance[x, z] <= best.Clearance) continue;
			var point = CellCenter(_bounds, x, z);
			if (skip?.Invoke(point) == true) continue;
			best = (point, _distance[x, z]);
		}
		return best;
	}

	private static Vector2 CellCenter(Rect2 bounds, int x, int z) => bounds.Position + new Vector2((x + .5f) * Cell, (z + .5f) * Cell);

	private static Vector2I TileAt(Vector2 point) => new(
		Mathf.FloorToInt((point.X + Room.TileSize / 2f) / Room.TileSize),
		Mathf.FloorToInt((point.Y + Room.TileSize / 2f) / Room.TileSize));

	/// <summary>Chamfer distance in metres from every free floor cell to the nearest occupied, off-floor or outside cell.</summary>
	private static float[,] Distances(bool[,] floor, bool[,] occupied)
	{
		int width = floor.GetLength(0), height = floor.GetLength(1);
		var distance = new float[width, height];
		var queue = new Queue<Vector2I>();
		for (int x = 0; x < width; x++)
		for (int z = 0; z < height; z++)
		{
			bool rim = x == 0 || z == 0 || x == width - 1 || z == height - 1;
			if (Taken(x, z))
			{
				// Only taken cells beside a free one shorten anything.
				if (!Enclosed(x, z)) queue.Enqueue(new(x, z));
			}
			// A free cell on the grid's rim borders the outside, half a cell beyond.
			else if (rim) { distance[x, z] = .5f; queue.Enqueue(new(x, z)); }
			else distance[x, z] = float.MaxValue;
		}
		// Relax until stable: cells re-enter the queue whenever a shorter way reaches them.
		while (queue.TryDequeue(out var cell))
		{
			float here = distance[cell.X, cell.Y];
			for (int dx = -1; dx <= 1; dx++)
			for (int dz = -1; dz <= 1; dz++)
			{
				int nx = cell.X + dx, nz = cell.Y + dz;
				if ((dx == 0 && dz == 0) || nx < 0 || nz < 0 || nx >= width || nz >= height) continue;
				float next = here + (dx != 0 && dz != 0 ? Diagonal : 1);
				if (distance[nx, nz] <= next) continue;
				distance[nx, nz] = next;
				queue.Enqueue(new(nx, nz));
			}
		}
		for (int x = 0; x < width; x++)
		for (int z = 0; z < height; z++)
			distance[x, z] *= Cell;
		return distance;

		bool Taken(int x, int z) => !floor[x, z] || occupied[x, z];

		bool Enclosed(int x, int z)
		{
			for (int nx = Math.Max(0, x - 1); nx <= Math.Min(width - 1, x + 1); nx++)
			for (int nz = Math.Max(0, z - 1); nz <= Math.Min(height - 1, z + 1); nz++)
				if (!Taken(nx, nz)) return false;
			return true;
		}
	}
}
