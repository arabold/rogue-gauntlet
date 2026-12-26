using System;
using System.Collections.Generic;
using Godot;

/// <summary>
/// How much room there is around every point of a floor, on a sub-tile grid in world XZ. Clearance (the distance to
/// the nearest solid outline, capped at <see cref="MaxClearance"/>) is measured on a quarter-cell lattice: nine samples
/// per cell (its center, edge midpoints and corners, shared with its neighbors), and a cell's clearance is its roomiest
/// sample. A body fits in a cell when that clearance covers its radius and moves to a neighbor only through a shared
/// sample that does, so it is only ever routed through gaps it physically fits, to quarter-cell precision and wherever
/// the grid falls. Doors are gates, not solids: their cells close while the door is shut.
/// One grid serves every body size for monster navigation (built once per floor from the same collision outlines as
/// floor reachability, then frozen); capped at a single radius it is generation's <see cref="WalkabilityGrid"/>.
/// Plain C#: queries never throw for points off the grid; they report no room.
/// </summary>
public sealed class ClearanceGrid
{
	/// <summary>Eight cells per logical tile, matching exploration samples.</summary>
	public const float DefaultCellSize = Room.TileSize / 8f;
	/// <summary>Roomier than any body radius plus its preferred margin: past this a cell counts as open space.</summary>
	public const float DefaultMaxClearance = 3f;
	/// <summary>Solid geometry only blocks a body inside this height band: rugs and wall mounts do not.</summary>
	public const float MinimumBlockingHeight = .15f;
	public const float MaximumBlockingHeight = 1.8f;
	/// <summary>Flyers pass over solids no taller than this: their bodies hover above it (<see cref="NavigationLayer.Air"/>).</summary>
	public const float AirClearanceHeight = 1.2f;
	/// <summary>Floor slab area, in square meters, that makes a pit tile's dry part floor.</summary>
	private const float MinimumSlabArea = .01f;
	/// <summary>The eight neighbor offsets, orthogonal first.</summary>
	public static readonly Vector2I[] Steps = [new(1, 0), new(-1, 0), new(0, 1), new(0, -1), new(1, 1), new(1, -1), new(-1, 1), new(-1, -1)];
	private const float Epsilon = .001f;
	// A straight line may pass this much closer to a solid than the body radius: interpolating between lattice samples
	// slightly underestimates clearance, and a body slides along a wall it grazes.
	private const float LineTolerance = .05f;

	private readonly Vector2 _origin;
	private readonly bool[] _floor;
	private readonly int[] _gate;
	// Quarter-cell lattice, (2 * Size + 1) per axis; cell (x, z) owns samples 2x..2x+2, 2z..2z+2.
	private readonly Vector2I _samples;
	private readonly float[] _sample;
	// Per cell: its roomiest sample's clearance and which of its nine samples that is.
	private readonly float[] _best;
	private readonly byte[] _bestSample;
	// The cells whose roomiest sample may have changed since the last refresh, inclusive; empty while min > max.
	private Vector2I _staleMin = new(int.MaxValue, int.MaxValue), _staleMax = new(-1, -1);

	public ClearanceGrid(Rect2 bounds, float maxClearance = DefaultMaxClearance)
	{
		if (maxClearance <= 0) throw new ArgumentOutOfRangeException(nameof(maxClearance));
		MaxClearance = maxClearance;
		_origin = bounds.Position;
		Size = new(Mathf.Max(1, Mathf.CeilToInt(bounds.Size.X / CellSize)), Mathf.Max(1, Mathf.CeilToInt(bounds.Size.Y / CellSize)));
		_floor = new bool[Size.X * Size.Y];
		_gate = new int[Size.X * Size.Y];
		_best = new float[Size.X * Size.Y];
		_bestSample = new byte[Size.X * Size.Y];
		_samples = new(Size.X * 2 + 1, Size.Y * 2 + 1);
		_sample = new float[_samples.X * _samples.Y];
		Array.Fill(_sample, maxClearance);
		Array.Fill(_gate, -1);
		Array.Fill(_bestSample, (byte)4);
	}

	private ClearanceGrid(ClearanceGrid source)
	{
		MaxClearance = source.MaxClearance;
		_origin = source._origin;
		Size = source.Size;
		_samples = source._samples;
		_floor = (bool[])source._floor.Clone();
		_gate = (int[])source._gate.Clone();
		_sample = (float[])source._sample.Clone();
		_best = (float[])source._best.Clone();
		_bestSample = (byte[])source._bestSample.Clone();
		_staleMin = source._staleMin;
		_staleMax = source._staleMax;
		GateCount = source.GateCount;
	}

	/// <summary>A live copy to build on separately: grids that share most of their solids add those only once.</summary>
	public ClearanceGrid Copy()
	{
		RequireLive();
		return new ClearanceGrid(this);
	}

	/// <summary>
	/// Builds frozen ground, air and phasing grids for any tile <paramref name="map"/> (generated floors and staged room harnesses
	/// alike). Walkable tiles and pit tiles with walkable floor slabs on them (a shore's dry bank) become floor carved by
	/// <paramref name="walkingBarriers"/>; open chasms become flyer-only floor and ground obstacles;
	/// void tiles bordering open space become obstacles; and <paramref name="gates"/> mark toggleable doors.
	/// </summary>
	public static (ClearanceGrid Ground, ClearanceGrid Air, ClearanceGrid Phasing) BuildFromMap(
		MapData map,
		Rect2 bounds,
		Func<int, int, Vector3> tileToWorld,
		IEnumerable<SolidOutline> solids,
		IEnumerable<SolidOutline> walkingBarriers,
		IEnumerable<Vector2[]> gates = null)
	{
		var shared = new ClearanceGrid(bounds);
		var blocking = new List<SolidOutline>();
		// Tiles a walkable floor slab covers in part, such as a shore's dry bank; slabs that only touch a border do not count.
		var slabbed = new bool[map.Width, map.Height];
		var origin = tileToWorld(0, 0);
		foreach (var solid in solids)
		{
			if (solid.Top > MinimumBlockingHeight) blocking.Add(solid);
			else if (solid.Bottom < 0f && solid.Top > 0f)
			{
				var slab = CollisionOutlines.Bounds(solid.Polygon);
				int x1 = Mathf.Min(map.Width - 1, TileIndex(slab.End.X, origin.X)), z1 = Mathf.Min(map.Height - 1, TileIndex(slab.End.Y, origin.Z));
				for (int x = Mathf.Max(0, TileIndex(slab.Position.X, origin.X)); x <= x1; x++)
				for (int z = Mathf.Max(0, TileIndex(slab.Position.Y, origin.Z)); z <= z1; z++)
					slabbed[x, z] |= RoomFootprint.TileArea(tileToWorld(x, z)).Intersection(slab).Area > MinimumSlabArea;
			}
		}
		var pits = new List<Rect2>();
		var walkersOnly = new List<Rect2>();
		for (int x = 0; x < map.Width; x++)
		for (int z = 0; z < map.Height; z++)
		{
			var world = tileToWorld(x, z);
			var area = RoomFootprint.TileArea(world);
			if (map.IsWalkable(x, z)) shared.AddFloor(area);
			else if (map.IsPit(x, z))
			{
				if (slabbed[x, z]) shared.AddFloor(area);
				else
				{
					pits.Add(area);
					if (map.BordersOpen(x, z, flying: false)) walkersOnly.Add(area);
				}
			}
			// Void beside a pit alone lies a whole tile from any walkable cell, beyond the clearance walkers measure.
			else if (map.BordersOpen(x, z, flying: true)) shared.AddObstacle(area);
		}
		if (gates != null)
		{
			foreach (var gate in gates) shared.AddGate(gate);
		}
		return BuildLayers(shared, blocking, pits, walkersOnly, walkingBarriers, HasFloorAroundWall);

		// A wall spanning the border of two floor tiles may be crossed. Keep walls that border a pit or the void so a
		// ghost cannot enter a wall that has no exit onto floor. Bounds touching another tile only at an edge are fine.
		bool HasFloorAroundWall(Rect2 wall)
		{
			int left = TileIndex(wall.Position.X + Epsilon, origin.X), right = TileIndex(wall.End.X - Epsilon, origin.X);
			int top = TileIndex(wall.Position.Y + Epsilon, origin.Z), bottom = TileIndex(wall.End.Y - Epsilon, origin.Z);
			for (int x = left; x <= right; x++)
			for (int z = top; z <= bottom; z++)
				if (!map.IsWithinBounds(x, z) || !map.IsWalkable(x, z)) return false;
			return true;
		}

		static int TileIndex(float world, float origin) => Mathf.FloorToInt((world - origin) / Room.TileSize + .5f);
	}

	/// <summary>
	/// Finishes the three grids from shared floor, void and gates. Flyers cross pits and low solids. Phasing walkers
	/// cross walls surrounded by walkable floor. Each grid is frozen and most obstacles are measured once.
	/// </summary>
	public static (ClearanceGrid Ground, ClearanceGrid Air, ClearanceGrid Phasing) BuildLayers(ClearanceGrid shared,
		IEnumerable<SolidOutline> solids, IEnumerable<Rect2> flyersOnlyFloor, IEnumerable<Rect2> walkersOnlyAreas,
		IEnumerable<SolidOutline> walkersOnlySolids, Func<Rect2, bool> hasFloorAroundWall)
	{
		var low = new List<SolidOutline>();
		var phaseableWalls = new List<SolidOutline>();
		foreach (var solid in solids)
		{
			if (!BlocksNavigation(solid)) continue;
			if (solid.IsWall && hasFloorAroundWall(CollisionOutlines.Bounds(solid.Polygon))) phaseableWalls.Add(solid);
			else if (solid.Top > AirClearanceHeight) shared.AddObstacle(solid);
			else low.Add(solid);
		}
		var air = shared.Copy();
		foreach (var wall in phaseableWalls)
			if (wall.Top > AirClearanceHeight) air.AddObstacle(wall);
		foreach (var area in flyersOnlyFloor) air.AddFloor(area);
		air.Freeze();
		foreach (var area in walkersOnlyAreas) shared.AddObstacle(area);
		foreach (var solid in low) shared.AddObstacle(solid);
		foreach (var solid in walkersOnlySolids) shared.AddObstacle(solid);
		var phasing = shared;
		if (phaseableWalls.Count > 0)
		{
			// Both grids can reuse the samples computed before the ground grid adds its walls.
			shared.RefreshBest();
			phasing = shared.Copy();
			phasing.Freeze();
			foreach (var wall in phaseableWalls) shared.AddObstacle(wall);
		}
		shared.Freeze();
		return (shared, air, phasing);
	}

	public float CellSize => DefaultCellSize;
	public float MaxClearance { get; }
	public Vector2I Size { get; }
	public int GateCount { get; private set; }
	public bool IsFrozen { get; private set; }

	public Vector2I CellAt(Vector2 point) => new(Mathf.FloorToInt((point.X - _origin.X) / CellSize), Mathf.FloorToInt((point.Y - _origin.Y) / CellSize));
	public Vector2I CellAt(Vector3 point) => CellAt(new Vector2(point.X, point.Z));
	public Vector2 CellCenter(Vector2I cell) => _origin + new Vector2((cell.X + .5f) * CellSize, (cell.Y + .5f) * CellSize);
	public bool Contains(Vector2I cell) => cell.X >= 0 && cell.Y >= 0 && cell.X < Size.X && cell.Y < Size.Y;
	public int IndexOf(Vector2I cell) => cell.Y * Size.X + cell.X;
	public Vector2I CellOf(int index) => new(index % Size.X, index / Size.X);

	/// <summary>Cells whose centers lie strictly inside <paramref name="area"/> become floor.</summary>
	public void AddFloor(Rect2 area)
	{
		RequireLive();
		var (min, max) = CellsWithCenterIn(area);
		for (int z = min.Y; z <= max.Y; z++)
		for (int x = min.X; x <= max.X; x++)
			_floor[z * Size.X + x] = true;
		MarkStale(min, max);
	}

	/// <summary>
	/// A solid area, such as a tile no body can stand on. Measured directly rather than as its four-corner outline: the
	/// same distances, without walking the outline's edges for every sample, which dominated room assembly.
	/// </summary>
	public void AddObstacle(Rect2 area)
	{
		RequireLive();
		if (!NearbySamples(area, out int left, out int right, out int top, out int bottom)) return;
		for (int z = top; z <= bottom; z++)
		{
			float pz = SamplePoint(0, z).Y;
			float dz = Mathf.Max(0, Mathf.Max(area.Position.Y - pz, pz - area.End.Y));
			for (int x = left; x <= right; x++)
			{
				int index = z * _samples.X + x;
				if (_sample[index] <= 0) continue;
				float px = SamplePoint(x, z).X;
				float dx = Mathf.Max(0, Mathf.Max(area.Position.X - px, px - area.End.X));
				float distance = Mathf.Sqrt(dx * dx + dz * dz);
				if (distance < _sample[index]) _sample[index] = distance;
			}
		}
		MarkSamplesStale(left, right, top, bottom);
	}

	/// <summary>Solid geometry counts only inside the blocking height band.</summary>
	public void AddObstacle(SolidOutline solid)
	{
		if (BlocksNavigation(solid)) AddObstacle(solid.Polygon);
	}

	private static bool BlocksNavigation(SolidOutline solid) =>
		solid.Bottom < MaximumBlockingHeight && solid.Top > MinimumBlockingHeight;

	/// <summary>Lowers the clearance of every sample near a convex outline to its distance from that outline.</summary>
	public void AddObstacle(Vector2[] polygon)
	{
		RequireLive();
		if (polygon.Length == 0) return;
		var bounds = CollisionOutlines.Bounds(polygon);
		if (!NearbySamples(bounds, out int left, out int right, out int top, out int bottom)) return;
		for (int z = top; z <= bottom; z++)
		{
			float pz = SamplePoint(0, z).Y;
			float dz = Math.Max(0, Math.Max(bounds.Position.Y - pz, pz - bounds.End.Y));
			for (int x = left; x <= right; x++)
			{
				int index = z * _samples.X + x;
				float current = _sample[index];
				if (current <= 0) continue;
				// The outline is never nearer than its bounds, and most samples already lie closer to another solid.
				var point = SamplePoint(x, z);
				float dx = Math.Max(0, Math.Max(bounds.Position.X - point.X, point.X - bounds.End.X));
				float reach = current + Epsilon;
				if (dx * dx + dz * dz >= reach * reach) continue;
				float distance = CollisionOutlines.DistanceTo(polygon, point);
				if (distance < current) _sample[index] = distance;
			}
		}
		MarkSamplesStale(left, right, top, bottom);
	}

	/// <summary>The lattice samples within <see cref="MaxClearance"/> of <paramref name="bounds"/>: those an obstacle there can lower.</summary>
	private bool NearbySamples(Rect2 bounds, out int left, out int right, out int top, out int bottom)
	{
		bounds = bounds.Grow(MaxClearance);
		float spacing = CellSize / 2;
		left = Mathf.Max(0, Mathf.CeilToInt((bounds.Position.X - _origin.X) / spacing));
		right = Mathf.Min(_samples.X - 1, Mathf.FloorToInt((bounds.End.X - _origin.X) / spacing));
		top = Mathf.Max(0, Mathf.CeilToInt((bounds.Position.Y - _origin.Y) / spacing));
		bottom = Mathf.Min(_samples.Y - 1, Mathf.FloorToInt((bounds.End.Y - _origin.Y) / spacing));
		return left <= right && top <= bottom;
	}

	/// <summary>Marks the cells sharing the samples in range stale: sample s is shared by cells (s - 1) / 2 through s / 2.</summary>
	private void MarkSamplesStale(int left, int right, int top, int bottom) =>
		MarkStale(new((left - 1) / 2, (top - 1) / 2), new(Mathf.Min(Size.X - 1, right / 2), Mathf.Min(Size.Y - 1, bottom / 2)));

	/// <summary>
	/// Records a door's closed footprint and returns its gate index: the cells within half a cell of the footprint are
	/// traversable only while that gate is open. Gate indices count up from 0 in call order.
	/// </summary>
	public int AddGate(Vector2[] footprint)
	{
		RequireLive();
		int gate = GateCount++;
		if (footprint.Length == 0) return gate;
		var (min, max) = CellsWithCenterIn(CollisionOutlines.Bounds(footprint).Grow(CellSize));
		for (int z = min.Y; z <= max.Y; z++)
		for (int x = min.X; x <= max.X; x++)
			if (CollisionOutlines.DistanceTo(footprint, CellCenter(new Vector2I(x, z))) < CellSize / 2) _gate[z * Size.X + x] = gate;
		return gate;
	}

	public void Freeze()
	{
		RefreshBest();
		IsFrozen = true;
	}

	/// <summary>Bounded sample snapshot for localized transactional probes without cloning the whole grid.</summary>
	public readonly record struct RegionSnapshot(int Left, int Top, int Width, int Height, float[] Values);

	/// <summary>Sample snapshot for transactional edits; floor and gates are not part of it.</summary>
	public float[] Save()
	{
		RequireLive();
		return (float[])_sample.Clone();
	}

	public void Restore(float[] state)
	{
		RequireLive();
		Array.Copy(state, _sample, _sample.Length);
		MarkStale(Vector2I.Zero, Size - Vector2I.One);
	}

	/// <summary>Captures only the lattice samples an obstacle in <paramref name="worldArea"/> can affect.</summary>
	public RegionSnapshot SaveRegion(Rect2 worldArea)
	{
		RequireLive();
		var grown = worldArea.Grow(MaxClearance);
		float spacing = CellSize / 2;
		int left = Math.Max(0, Mathf.FloorToInt((grown.Position.X - _origin.X) / spacing));
		int right = Math.Min(_samples.X - 1, Mathf.CeilToInt((grown.End.X - _origin.X) / spacing));
		int top = Math.Max(0, Mathf.FloorToInt((grown.Position.Y - _origin.Y) / spacing));
		int bottom = Math.Min(_samples.Y - 1, Mathf.CeilToInt((grown.End.Y - _origin.Y) / spacing));
		if (left > right || top > bottom) return new RegionSnapshot(0, 0, 0, 0, []);

		int width = right - left + 1;
		int height = bottom - top + 1;
		var values = new float[width * height];
		for (int row = 0; row < height; row++)
		{
			Array.Copy(_sample, (top + row) * _samples.X + left, values, row * width, width);
		}
		return new RegionSnapshot(left, top, width, height, values);
	}

	/// <summary>Restores a snapshot previously taken by <see cref="SaveRegion"/>.</summary>
	public void RestoreRegion(RegionSnapshot snapshot)
	{
		RequireLive();
		if (snapshot.Width <= 0 || snapshot.Height <= 0) return;
		for (int row = 0; row < snapshot.Height; row++)
		{
			Array.Copy(snapshot.Values, row * snapshot.Width, _sample, (snapshot.Top + row) * _samples.X + snapshot.Left, snapshot.Width);
		}
		int right = snapshot.Left + snapshot.Width - 1;
		int bottom = snapshot.Top + snapshot.Height - 1;
		MarkStale(
			new(Math.Max(0, (snapshot.Left - 1) / 2), Math.Max(0, (snapshot.Top - 1) / 2)),
			new(Math.Min(Size.X - 1, right / 2), Math.Min(Size.Y - 1, bottom / 2)));
	}

	/// <summary>Clearance at the cell's roomiest sample, capped at <see cref="MaxClearance"/>; 0 off the floor.</summary>
	public float ClearanceAt(Vector2I cell)
	{
		if (!Contains(cell)) return 0;
		RefreshBest();
		return _best[IndexOf(cell)];
	}

	/// <summary>The cell's roomiest sample point: where a body standing in the cell should stand.</summary>
	public Vector2 BestPoint(Vector2I cell)
	{
		if (!Contains(cell)) return CellCenter(cell);
		RefreshBest();
		int sample = _bestSample[IndexOf(cell)];
		return SamplePoint(cell.X * 2 + sample % 3, cell.Y * 2 + sample / 3);
	}

	/// <summary>Clearance at an arbitrary point, interpolated between lattice samples; 0 off the floor.</summary>
	public float ClearanceAt(Vector2 point)
	{
		var cell = CellAt(point);
		return Contains(cell) && _floor[IndexOf(cell)] ? Interpolate(point) : 0;
	}

	/// <summary>
	/// Whether a body of <paramref name="radius"/> can stand somewhere in the cell: floor, a sample with room for the
	/// whole body, and its gate (if any) open. A null <paramref name="openGates"/> treats every gate as open.
	/// </summary>
	public bool IsTraversable(Vector2I cell, float radius, bool[] openGates)
	{
		if (!Contains(cell)) return false;
		RefreshBest();
		int index = IndexOf(cell);
		return _best[index] >= radius - Epsilon && IsGateOpen(index, openGates);
	}

	/// <summary>
	/// The cells a body of <paramref name="radius"/> reaches from <paramref name="starts"/> by orthogonal moves
	/// (<see cref="CanMove"/>), with every gate open, indexed like <see cref="IndexOf"/>. Starts it cannot stand on are
	/// ignored. Reads the arrays directly: assembly floods the grid after nearly every placement.
	/// </summary>
	public bool[] Reachable(IEnumerable<Vector2I> starts, float radius)
	{
		RefreshBest();
		float needed = radius - Epsilon;
		var reached = new bool[Size.X * Size.Y];
		var queue = new Queue<int>();
		foreach (var start in starts)
		{
			if (!Contains(start)) continue;
			int index = IndexOf(start);
			if (reached[index] || _best[index] < needed) continue;
			reached[index] = true;
			queue.Enqueue(index);
		}
		while (queue.TryDequeue(out int index))
		{
			int x = index % Size.X, z = index / Size.X;
			// The three samples on the shared edge, as CanStep reads them.
			if (x + 1 < Size.X) Visit(index + 1, x * 2 + 2, z * 2 + 1, alongX: false);
			if (x > 0) Visit(index - 1, x * 2, z * 2 + 1, alongX: false);
			if (z + 1 < Size.Y) Visit(index + Size.X, x * 2 + 1, z * 2 + 2, alongX: true);
			if (z > 0) Visit(index - Size.X, x * 2 + 1, z * 2, alongX: true);
		}
		return reached;

		void Visit(int next, int sampleX, int sampleZ, bool alongX)
		{
			if (reached[next] || _best[next] < needed) return;
			bool open = alongX
				? SampleAt(sampleX - 1, sampleZ) >= needed || SampleAt(sampleX, sampleZ) >= needed || SampleAt(sampleX + 1, sampleZ) >= needed
				: SampleAt(sampleX, sampleZ - 1) >= needed || SampleAt(sampleX, sampleZ) >= needed || SampleAt(sampleX, sampleZ + 1) >= needed;
			if (!open) return;
			reached[next] = true;
			queue.Enqueue(next);
		}
	}

	/// <summary>How many cells a body of <paramref name="radius"/> can stand in with every gate open.</summary>
	public int CountTraversable(float radius)
	{
		RefreshBest();
		float needed = radius - Epsilon;
		int count = 0;
		foreach (float best in _best) if (best >= needed) count++;
		return count;
	}

	/// <summary>
	/// Whether a body can move from <paramref name="from"/> into the neighboring cell <paramref name="to"/>: the target
	/// is traversable, a diagonal does not cut a corner (both cells beside it are traversable), and the cells share a
	/// sample with room for the body (<see cref="CanStep"/>).
	/// </summary>
	public bool CanMove(Vector2I from, Vector2I to, float radius, bool[] openGates) =>
		IsTraversable(to, radius, openGates)
		&& (from.X == to.X || from.Y == to.Y
			|| (IsTraversable(new Vector2I(to.X, from.Y), radius, openGates) && IsTraversable(new Vector2I(from.X, to.Y), radius, openGates)))
		&& CanStep(from, to, radius);

	/// <summary>
	/// Whether a body of <paramref name="radius"/> can pass between two neighboring cells: a sample they share (one of
	/// the three on a common edge, or the common corner of diagonal neighbors) has room for it. Two cells can each hold
	/// the body while a thin wall between them does not let it pass. Cell traversability is checked separately.
	/// </summary>
	public bool CanStep(Vector2I from, Vector2I to, float radius)
	{
		var offset = to - from;
		if (Math.Abs(offset.X) > 1 || Math.Abs(offset.Y) > 1 || offset == Vector2I.Zero) return false;
		// Lattice coordinates of the shared samples: the edge or corner on the side of from facing to.
		int x = from.X * 2 + 1 + offset.X, z = from.Y * 2 + 1 + offset.Y;
		if (offset.X != 0 && offset.Y != 0) return SampleAt(x, z) >= radius - Epsilon;
		for (int along = -1; along <= 1; along++)
			if (SampleAt(offset.X != 0 ? x : x + along, offset.X != 0 ? z + along : z) >= radius - Epsilon) return true;
		return false;
	}

	/// <summary>The traversable cell nearest <paramref name="point"/> within <paramref name="searchRadius"/>.</summary>
	public bool TryFindTraversable(Vector2 point, float radius, float searchRadius, bool[] openGates, out Vector2I cell)
	{
		cell = CellAt(point);
		if (IsTraversable(cell, radius, openGates)) return true;
		int reach = Mathf.CeilToInt(searchRadius / CellSize);
		float best = float.MaxValue;
		var origin = cell;
		bool found = false;
		for (int x = origin.X - reach; x <= origin.X + reach; x++)
		for (int z = origin.Y - reach; z <= origin.Y + reach; z++)
		{
			var candidate = new Vector2I(x, z);
			float distance = CellCenter(candidate).DistanceSquaredTo(point);
			if (distance > searchRadius * searchRadius || distance >= best || !IsTraversable(candidate, radius, openGates)) continue;
			best = distance;
			cell = candidate;
			found = true;
		}
		return found;
	}

	/// <summary>Whether a body can walk the straight segment: every point along it, at quarter-cell steps, has room for it.</summary>
	public bool HasClearLine(Vector2 from, Vector2 to, float radius, bool[] openGates)
	{
		float length = from.DistanceTo(to);
		int steps = Mathf.Max(1, Mathf.CeilToInt(length / (CellSize / 4)));
		for (int step = 0; step <= steps; step++)
		{
			var point = from.Lerp(to, step / (float)steps);
			var cell = CellAt(point);
			if (!Contains(cell)) return false;
			int index = IndexOf(cell);
			if (!_floor[index] || !IsGateOpen(index, openGates) || Interpolate(point) < radius - LineTolerance) return false;
		}
		return true;
	}

	private float Interpolate(Vector2 point)
	{
		float spacing = CellSize / 2;
		float fx = (point.X - _origin.X) / spacing, fz = (point.Y - _origin.Y) / spacing;
		int x = Mathf.Clamp(Mathf.FloorToInt(fx), 0, _samples.X - 2), z = Mathf.Clamp(Mathf.FloorToInt(fz), 0, _samples.Y - 2);
		float tx = Mathf.Clamp(fx - x, 0, 1), tz = Mathf.Clamp(fz - z, 0, 1);
		float near = Mathf.Lerp(_sample[z * _samples.X + x], _sample[z * _samples.X + x + 1], tx);
		float far = Mathf.Lerp(_sample[(z + 1) * _samples.X + x], _sample[(z + 1) * _samples.X + x + 1], tx);
		return Mathf.Lerp(near, far, tz);
	}

	private float SampleAt(int x, int z) => x < 0 || z < 0 || x >= _samples.X || z >= _samples.Y ? 0 : _sample[z * _samples.X + x];

	internal bool IsGateOpen(int index, bool[] openGates)
	{
		int gate = _gate[index];
		return gate < 0 || openGates == null || (gate < openGates.Length && openGates[gate]);
	}

	private Vector2 SamplePoint(int x, int z) => _origin + new Vector2(x * CellSize / 2, z * CellSize / 2);

	private void MarkStale(Vector2I min, Vector2I max)
	{
		if (min.X > max.X || min.Y > max.Y) return;
		_staleMin = new(Math.Min(_staleMin.X, Math.Max(0, min.X)), Math.Min(_staleMin.Y, Math.Max(0, min.Y)));
		_staleMax = new(Math.Max(_staleMax.X, max.X), Math.Max(_staleMax.Y, max.Y));
	}

	/// <summary>Recomputes the roomiest sample of every cell changed since the last refresh.</summary>
	private void RefreshBest()
	{
		if (_staleMin.X > _staleMax.X || _staleMin.Y > _staleMax.Y) return;
		for (int z = _staleMin.Y; z <= _staleMax.Y; z++)
		for (int x = _staleMin.X; x <= _staleMax.X; x++)
		{
			int index = z * Size.X + x;
			float best = 0;
			byte bestSample = 4;
			if (_floor[index])
				for (int sample = 0; sample < 9; sample++)
				{
					float clearance = _sample[(z * 2 + sample / 3) * _samples.X + x * 2 + sample % 3];
					// Ties keep the center (sample 4), then the first roomier sample.
					if (clearance > best + Epsilon || (sample == 4 && clearance >= best - Epsilon))
					{
						best = clearance;
						bestSample = (byte)sample;
					}
				}
			_best[index] = best;
			_bestSample[index] = bestSample;
		}
		_staleMin = new(int.MaxValue, int.MaxValue);
		_staleMax = new(-1, -1);
	}

	private void RequireLive()
	{
		if (IsFrozen) throw new InvalidOperationException("A frozen clearance grid cannot change.");
	}

	/// <summary>The inclusive cell range whose centers lie strictly inside <paramref name="area"/>; empty when min exceeds max.</summary>
	private (Vector2I Min, Vector2I Max) CellsWithCenterIn(Rect2 area) => (
		new(Mathf.Max(0, Mathf.CeilToInt((area.Position.X - _origin.X) / CellSize - .5f + Epsilon)),
			Mathf.Max(0, Mathf.CeilToInt((area.Position.Y - _origin.Y) / CellSize - .5f + Epsilon))),
		new(Mathf.Min(Size.X - 1, Mathf.FloorToInt((area.End.X - _origin.X) / CellSize - .5f - Epsilon)),
			Mathf.Min(Size.Y - 1, Mathf.FloorToInt((area.End.Y - _origin.Y) / CellSize - .5f - Epsilon))));
}