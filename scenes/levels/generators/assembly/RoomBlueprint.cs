using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>A straight wall run in tile coordinates, split at doorways and concave corners. Along is +X or +Z.</summary>
public readonly record struct WallRun(Vector2I Start, Vector2I Along, Vector2I Outward, int Length)
{
	public float LengthUnits => Length * Room.TileSize;
	public Vector3 Tangent => new(Along.X, 0, Along.Y);
	public Vector3 Inward => new(-Outward.X, 0, -Outward.Y);
	public Vector2I TileAt(int index) => Start + Along * index;
	/// <summary>Where <paramref name="tile"/> stands along this run, or -1 when the run does not hold it.</summary>
	public int IndexOf(Vector2I tile)
	{
		var offset = tile - Start;
		int index = offset.X * Along.X + offset.Y * Along.Y;
		return index >= 0 && index < Length && TileAt(index) == tile ? index : -1;
	}
	public Vector2I Last => TileAt(Length - 1);
	public float TileCenterAlong(int index) => (index + 0.5f) * Room.TileSize;
	/// <summary>The run's start on the wall line (the tile edge), at its first tile's outer corner.</summary>
	public Vector3 LineStart => RoomFootprint.TileCenter(Start) - Inward * (Room.TileSize / 2f) - Tangent * (Room.TileSize / 2f);
	/// <summary>
	/// Where a piece's root stands, at floor level, when its <paramref name="alongBounds"/> start <paramref name="along"/>
	/// units from the run's start and its <paramref name="backBounds"/> back touches a face <paramref name="face"/> in from
	/// the wall line. Both bounds are already turned to <see cref="Facing"/>.
	/// </summary>
	public Vector3 Place(Aabb alongBounds, Aabb backBounds, float along, float face) =>
		LineStart + Tangent * (along - RoomBlueprint.Project(alongBounds, Tangent).Min)
		+ Inward * (face - RoomBlueprint.Project(backBounds, Inward).Min);
	/// <summary>Extracts ordered contiguous runs from room or corridor wall edges, optionally breaking at sealed perpendicular edges.</summary>
	public static IEnumerable<WallRun> Find(
		IEnumerable<Vector2I> tiles,
		Func<Vector2I, Vector2I, bool> hasWall,
		Func<Vector2I, Vector2I, bool> canStep = null)
	{
		foreach (var outward in new[] { Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left })
		{
			var along = outward.X == 0 ? Vector2I.Right : Vector2I.Down;
			var edges = tiles.Where(tile => hasWall(tile, outward)).ToHashSet();
			foreach (var first in edges.OrderBy(tile => tile.Y).ThenBy(tile => tile.X).ToArray())
			{
				if (!edges.Contains(first)) continue;
				if (edges.Contains(first - along) && (canStep == null || canStep(first - along, along))) continue;
				edges.Remove(first);
				var current = first;
				int length = 1;
				while ((canStep == null || canStep(current, along)) && edges.Remove(current + along))
				{
					current += along;
					length++;
				}
				yield return new(first, along, outward, length);
			}
		}
	}
	/// <summary>Rotation that turns local +Z into the room, so a prop's back (-Z) faces this wall.</summary>
	public Basis Facing => new(Vector3.Up, Mathf.Atan2(Inward.X, Inward.Z));

	/// <summary>Maximum wall depth over only the tiles spanned by [alongStart, alongEnd] along this run.</summary>
	public float SpanDepth(float alongStart, float alongEnd, Func<Vector2I, Vector2I, float> depthAt, float tolerance)
	{
		int first = Mathf.Clamp(Mathf.FloorToInt((alongStart + tolerance) / Room.TileSize), 0, Length - 1);
		int last = Mathf.Clamp(Mathf.FloorToInt((alongEnd - tolerance) / Room.TileSize), first, Length - 1);
		float max = 0f;
		for (int index = first; index <= last; index++)
		{
			float depth = depthAt(TileAt(index), Outward);
			if (depth > max) max = depth;
		}
		return max > 0f ? max : .5f;
	}

	/// <summary>
	/// Stretches along tiles <paramref name="first"/> to <paramref name="last"/> of this run, from its start, where wall
	/// decor may hang: each edge's spans from <paramref name="mountsAt"/>, joined where they meet from one edge to the next.
	/// </summary>
	public MountSpan[] MountSpans(Func<Vector2I, Vector2I, MountSpan[]> mountsAt, int first, int last)
	{
		var spans = new List<MountSpan>();
		for (int index = first; index <= last; index++)
			foreach (var span in mountsAt(TileAt(index), Outward))
				spans.Add(new(span.From + index * Room.TileSize, span.To + index * Room.TileSize));
		return MountSpan.Join(spans);
	}

	/// <summary>
	/// The run of tiles a box hangs in front of, facing <paramref name="inward"/>: the row its center stands in, from the
	/// tile under its one end to the tile under the other. Tile centers sit on multiples of the tile size, as on every
	/// room and floor grid.
	/// </summary>
	public static WallRun Behind(Aabb box, Vector3 inward)
	{
		var outward = Mathf.Abs(inward.X) > Mathf.Abs(inward.Z) ? new Vector2I(-Mathf.Sign(inward.X), 0) : new Vector2I(0, -Mathf.Sign(inward.Z));
		var along = outward.X == 0 ? Vector2I.Right : Vector2I.Down;
		static int TileOf(float coordinate) => Mathf.FloorToInt(coordinate / Room.TileSize + .5f);
		var center = box.GetCenter();
		var start = new Vector2I(TileOf(along.X != 0 ? box.Position.X : center.X), TileOf(along.Y != 0 ? box.Position.Z : center.Z));
		var end = new Vector2I(TileOf(along.X != 0 ? box.End.X : center.X), TileOf(along.Y != 0 ? box.End.Z : center.Z));
		return new(start, along, outward, (end - start).X + (end - start).Y + 1);
	}

	/// <summary>Where decor centers on tile <paramref name="index"/>'s edge, from the run's start: the middle of each of
	/// its spans, so the whole module of a plain wall and each bay of a wall with posts.</summary>
	public IEnumerable<float> MountCenters(int index, Func<Vector2I, Vector2I, MountSpan[]> mountsAt)
	{
		float start = index * Room.TileSize;
		return mountsAt(TileAt(index), Outward).Select(span => start + span.Center);
	}
}

/// <summary>
/// The wall on one tile edge, as rooms and corridors stand and hang props against it: how far its face and its upper
/// mounting band reach in from the wall line, and the stretches along it where wall decor may hang (from the edge's
/// start; none where the wall's style takes no decor).
/// </summary>
public readonly record struct WallFace(float Depth, float MountDepth, MountSpan[] DecorMounts);

/// <summary>A prop accepted into the room, in room-local space; a trap hazard carries its <see cref="Beat"/>.</summary>
public readonly record struct PlacedPiece(Prop Prop, int Variant, Transform3D Transform, Aabb Envelope, HazardBeat? Beat = null)
{
	/// <summary>The prop's measured envelope in the frame of the <paramref name="node"/> built from this piece, which keeps it
	/// tight around a turned prop where <see cref="Envelope"/> is the wider box along the room's axes.</summary>
	public Aabb EnvelopeIn(Node3D node) => node.Transform.AffineInverse() * Transform * Prop.Geometry(Variant).Envelope;
}

/// <summary>A cosmetic floor-material override in room-local space, recorded after its defining structure fits.</summary>
public readonly record struct FloorPatch(Rect2 Area, FloorMaterial Material);

/// <summary>
/// Something set into or laid on the floor that gives the room interest without blocking it: a grate, drain or gutter,
/// which nothing stands on, or a rug, which furniture may stand on. Recorded as the floor is painted.
/// </summary>
public readonly record struct FloorFeature(Rect2 Area, bool HoldsFurniture);

/// <summary>
/// One room-assembly attempt: footprint, doorways, pits, walls, walkability and accepted props. Every placement goes
/// through <see cref="TryPlace"/>, which checks floor support, walls, other props and circulation, and keeps all
/// doorways mutually reachable. Pockets of free space are allowed; the floor's reachability keeps spawns out.
/// Owns the candidate <see cref="Room"/> until it is emitted.
/// </summary>
public sealed class RoomBlueprint
{
	private const float Tolerance = .02f;
	private readonly Dictionary<(Vector2I Tile, Vector2I Outward), WallFace> _walls = [];
	private readonly HashSet<(Vector2I Tile, Vector2I Outward)> _doorwayEdges;
	private readonly List<Aabb> _wallBoxes = [];
	private readonly List<PlacedPiece> _pieces = [];
	private readonly List<FloorPatch> _floorPatches = [];
	private readonly List<FloorFeature> _floorFeatures = [];
	private readonly Dictionary<Vector2I, HashSet<Vector2I>> _channels = [];
	private readonly List<Rect2> _reserved = [];
	private readonly List<Vector2I> _pits = [];
	private readonly List<(Shape3D Shape, Vector3 Position)> _walkingBarriers = [];
	private readonly List<Rect2> _landings = [];
	// What each obstacle of the placement in progress changed on the grid, oldest first: a rejected placement undoes only
	// those regions instead of copying the whole grid per try.
	private readonly List<ClearanceGrid.RegionSnapshot> _gridChanges = [];
	private readonly Dictionary<object, int> _uses = [];
	private readonly Dictionary<object, object> _memo = [];
	private WallRun[] _wallRuns;

	public RoomBlueprint(Room room, RoomType type, RoomFootprint footprint, IReadOnlyList<RoomDoorway> doorways, ulong seed, float actorRadius)
	{
		Room = room;
		Type = type;
		Footprint = footprint;
		Doorways = doorways;
		Seed = seed;
		_doorwayEdges = doorways.Select(doorway => (doorway.Tile, doorway.Direction)).ToHashSet();
		float half = Room.TileSize / 2f;
		Interior = new Rect2(-half, -half, footprint.Width * Room.TileSize, footprint.Length * Room.TileSize);
		// One spare tile around the room keeps doorway thresholds and outer walls inside the grid.
		Grid = new WalkabilityGrid(Interior.Grow(Room.TileSize), actorRadius);
	}

	public Room Room { get; }
	public RoomType Type { get; }
	/// <summary>The axis choices this attempt made, for previews and diagnostics.</summary>
	public RoomShape Shape { get; init; }
	public WallStyle Walls { get; init; }
	public FloorStyle Floor { get; init; }
	/// <summary>The staircase the floor's realm builds here (<see cref="RoomAssemblyOptions.Stairs"/>); null keeps the stairs step's own.</summary>
	public Prop Stairs { get; init; }
	public ColumnPattern Columns { get; internal set; }
	public RoomFootprint Footprint { get; }
	public IReadOnlyList<RoomDoorway> Doorways { get; }
	public ulong Seed { get; }
	public WalkabilityGrid Grid { get; }
	/// <summary>The footprint's bounding rectangle in local XZ, on the tile edges (wall lines).</summary>
	public Rect2 Interior { get; }
	public IReadOnlyList<PlacedPiece> Pieces => _pieces;
	public IReadOnlyList<FloorPatch> FloorPatches => _floorPatches;
	/// <summary>Grates, drains, gutters and rugs recorded by the floor style; see <see cref="FloorFeature"/>.</summary>
	public IReadOnlyList<FloorFeature> FloorFeatures => _floorFeatures;
	/// <summary>The footprints of the placed wall pieces, in local space.</summary>
	public IReadOnlyList<Aabb> WallBoxes => _wallBoxes;
	public IReadOnlyList<Rect2> Reserved => _reserved;
	/// <summary>Stair landings: kept free of floor props and reachable from every doorway.</summary>
	public IReadOnlyList<Rect2> Landings => _landings;
	/// <summary>Footprint tiles cut out of the floor (stairwells, pools): the room maps them as chasms.</summary>
	public IReadOnlyList<Vector2I> Pits => _pits;
	/// <summary>Pits that hold water (pools), where water monsters lurk; stairwells are pits but not water.</summary>
	public IReadOnlyCollection<Vector2I> WaterTiles => _water;
	private readonly HashSet<Vector2I> _water = [];

	/// <summary>Marks pits as water. Pool steps mark the pits their pieces cut once their water is final.</summary>
	public void MarkWater(IEnumerable<Vector2I> pits) => _water.UnionWith(pits);
	/// <summary>Why the most recent placement was refused, for failure messages and authoring diagnostics.</summary>
	public string LastRejection { get; private set; } = "";

	public bool IsDoorway(Vector2I tile, Vector2I outward) => _doorwayEdges.Contains((tile, outward));

	/// <summary>A footprint tile that still has floor: not cut into a pit such as a stairwell.</summary>
	public bool IsFloor(Vector2I tile) => Footprint.IsFloor(tile) && !_pits.Contains(tile);

	/// <summary>Marks an accepted structure's floor area for the later cosmetic pass. Later patches win on overlap;
	/// materials must use this room's floor library. Does not consume placement RNG or change walkability.</summary>
	public void AddFloorPatch(Rect2 area, FloorMaterial material)
	{
		var library = Room.FloorGridMap.MeshLibrary;
		if (material?.Library == null || material.Library != library
			&& (string.IsNullOrEmpty(library.ResourcePath) || material.Library.ResourcePath != library.ResourcePath))
			throw new InvalidOperationException($"Room {Type.Id}: floor patch {material?.Id} must use the room's floor library.");
		_floorPatches.Add(new(area, material));
	}

	/// <summary>Records a floor feature; floor props placed later keep off one that does not hold furniture.</summary>
	public void AddFloorFeature(Rect2 area, bool holdsFurniture) => _floorFeatures.Add(new(area, holdsFurniture));

	/// <summary>Tiles a <see cref="Channel"/> runs through, each with the sides it is open to.</summary>
	public IReadOnlyDictionary<Vector2I, HashSet<Vector2I>> Channels => _channels;
	/// <summary>The channel let into this room's floor, if any; one kind per room.</summary>
	public FloorChannel Channel { get; private set; }

	/// <summary>Opens a tile's channel toward one of its sides and keeps later furniture off that strip.</summary>
	public void OpenChannel(FloorChannel channel, Vector2I tile, Vector2I side)
	{
		Channel = channel;
		if (!_channels.TryGetValue(tile, out var sides)) _channels[tile] = sides = [];
		if (sides.Add(side)) AddFloorFeature(ChannelStrip(tile, side), holdsFurniture: false);
	}

	/// <summary>The strip of floor a tile's channel takes with its kerbs, from past the tile's middle to <paramref name="side"/>.</summary>
	private static Rect2 ChannelStrip(Vector2I tile, Vector2I side)
	{
		var center = XZ(RoomFootprint.TileCenter(tile));
		return new Rect2(center, Vector2.Zero).Expand(center + (Vector2)side * (Room.TileSize / 2f - FloorChannel.HalfWidth)).Grow(FloorChannel.HalfWidth);
	}

	/// <summary>Whether a path kept clear of furniture leads over a tile's channel, which then lies under a grate.</summary>
	public bool IsChannelCrossed(Vector2I tile) => _reserved.Any(area => area.Grow(-.05f).HasPoint(XZ(RoomFootprint.TileCenter(tile))));

	/// <summary>Records the wall on an edge.</summary>
	public void SetWall(Vector2I tile, Vector2I outward, WallFace wall) => _walls[(tile, outward)] = wall;

	public float WallDepth(Vector2I tile, Vector2I outward) => _walls.TryGetValue((tile, outward), out var wall) ? wall.Depth : .5f;
	public float WallMountDepth(Vector2I tile, Vector2I outward) => _walls.TryGetValue((tile, outward), out var wall) ? wall.MountDepth : .5f;
	public MountSpan[] DecorMounts(Vector2I tile, Vector2I outward) => _walls.TryGetValue((tile, outward), out var wall) ? wall.DecorMounts : [];
	public float RunDepth(WallRun run) => Enumerable.Range(0, run.Length).Max(index => WallDepth(run.TileAt(index), run.Outward));

	/// <summary>Maximum wall depth over only the tiles spanned by [alongStart, alongEnd] along <paramref name="run"/>.</summary>
	public float SpanDepth(WallRun run, float alongStart, float alongEnd, bool wallMount = false) =>
		run.SpanDepth(alongStart, alongEnd, wallMount ? WallMountDepth : WallDepth, Tolerance);
	/// <summary>How far the perpendicular wall at the run's start (or end) corner reaches into the room.</summary>
	public float EndDepth(WallRun run, bool atStart) => atStart ? WallDepth(run.Start, -run.Along) : WallDepth(run.Last, run.Along);

	/// <summary>Registers floor, void and the placed wall geometry with the walkability grid. Call once, after walls.</summary>
	public void FinishStructure()
	{
		for (int x = -1; x <= Footprint.Width; x++)
		for (int z = -1; z <= Footprint.Length; z++)
		{
			var area = RoomFootprint.TileArea(RoomFootprint.TileCenter(new(x, z)));
			if (Footprint.IsFloor(x, z)) Grid.AddFloor(area);
			else Grid.AddObstacle(area);
		}
		foreach (var outline in CollisionOutlines.FromGridMap(Room.WallGridMap, Transform3D.Identity)) Grid.AddObstacle(outline);
		// Furniture may stand in a corner: a corner piece blocks only its two arms, not its L's whole bounding box, and
		// its convex collision hull only fills space no actor reaches anyway.
		_wallBoxes.AddRange(WallFootprints.Collect(Room.WallGridMap));
	}

	/// <summary><paramref name="prop"/> as the room's walls build it (<see cref="WallStyle.InStone"/>).</summary>
	public Prop InStone(Prop prop) => Walls.InStone(prop);

	/// <summary>Whether any floor prop, apart from those <paramref name="except"/> names, reaches into <paramref name="area"/>.</summary>
	public bool HasFurniture(Rect2 area, Func<Prop, bool> except = null) => _pieces.Exists(piece =>
		piece.Prop.Mount == PropMount.Floor && XZ(piece.Envelope).Intersects(area) && except?.Invoke(piece.Prop) != true);

	/// <summary>Straight wall runs, split at doorways and wherever the room continues past the wall line.</summary>
	public IReadOnlyList<WallRun> WallRuns => _wallRuns ??= WallRun.Find(Footprint.Tiles,
		(tile, outward) => !Footprint.IsFloor(tile + outward) && !IsDoorway(tile, outward)).ToArray();

	/// <summary>True when the run's start (or end) meets a perpendicular wall rather than a doorway or open floor.</summary>
	public bool StartsAtCorner(WallRun run) => !Footprint.IsFloor(run.Start - run.Along) && !IsDoorway(run.Start, -run.Along);
	public bool EndsAtCorner(WallRun run) => !Footprint.IsFloor(run.Last + run.Along) && !IsDoorway(run.Last, run.Along);

	public RandomNumberGenerator Random(string key) => GenerationRandom.Create(Seed, GenerationRandom.Arrangements, $"{Type.Id}:{key}");

	/// <summary>
	/// Weighted choice balanced over the room: each option scores (uses + a random fraction) / weight and the lowest wins.
	/// Over many picks the counts follow the weights (a weight-0.3 option comes about once per three of a weight-1
	/// option), while early picks stay random and equal options alternate instead of repeating. Draws once per option.
	/// </summary>
	public T Pick<T>(IReadOnlyList<T> options, RandomNumberGenerator rng) where T : Placeable =>
		Weighted.PickBalanced(options, opt => _uses.GetValueOrDefault(opt), rng);

	/// <summary>Prefers variants not yet placed in this room; ties break by the seeded draw.</summary>
	public int PickVariant(Prop prop, RandomNumberGenerator rng) =>
		Weighted.PickVariant(prop, v => _uses.GetValueOrDefault((prop, v)), rng);

	public void RecordUse(Placeable placeable) => _uses[placeable] = _uses.GetValueOrDefault(placeable) + 1;

	/// <summary>
	/// Gives the placed piece at <paramref name="piece"/> (an index into <see cref="Pieces"/>) a hazard beat. The room emits
	/// all its hazards under one <see cref="TrapGauntlet"/>, so they share its clock.
	/// </summary>
	public void AssignBeat(int piece, HazardBeat beat) => _pieces[piece] = _pieces[piece] with { Beat = beat };

	/// <summary>A value computed once per room for <paramref name="key"/>, such as a step's single content choice.</summary>
	public T Remember<T>(object key, System.Func<T> create)
	{
		if (_memo.TryGetValue(key, out var value)) return (T)value;
		var created = create();
		_memo[key] = created;
		return created;
	}

	/// <summary>Every doorway can reach every other one.</summary>
	public bool IsConnected => Grid.AreConnected(Doorways.Select(doorway => XZ(doorway.Approach)).ToArray());

	/// <summary>
	/// Doorways stay connected, stair landings stay reachable from them, and inaccessible pockets stay within the room
	/// type's <see cref="RoomType.MaxPocketShare"/>.
	/// </summary>
	public bool IsAcceptable
	{
		get
		{
			var approaches = Doorways.Select(doorway => XZ(doorway.Approach)).ToArray();
			var reached = Grid.Reachable(approaches.Take(1));
			foreach (var approach in approaches)
			{
				var cell = Grid.CellAt(approach);
				if (!Grid.Contains(cell) || !reached[Grid.IndexOf(cell)]) return false;
			}
			foreach (var landing in _landings)
			{
				var cell = Grid.CellAt(landing.GetCenter());
				if (!Grid.Contains(cell) || !reached[Grid.IndexOf(cell)]) return false;
			}
			return Type.MaxPocketShare >= 1 || Grid.PocketShare(reached) <= Type.MaxPocketShare;
		}
	}

	/// <summary>The cells actors entering through the doorways reach, indexed like <see cref="WalkabilityGrid.IndexOf"/>.</summary>
	public bool[] ReachableFromDoorways() => Grid.Reachable(Doorways.Select(doorway => XZ(doorway.Approach)));

	/// <summary>Whether actors entering through the doorways reach <paramref name="point"/>.</summary>
	public bool IsReachable(Vector2 point)
	{
		var cell = Grid.CellAt(point);
		return Grid.Contains(cell) && ReachableFromDoorways()[Grid.IndexOf(cell)];
	}

	/// <summary>Keeps floor props out of an area (doorway approaches, circulation, interaction space); actors may use it.</summary>
	public void Reserve(Rect2 area) => _reserved.Add(area);

	/// <summary>Stops walking bodies across accepted water, without obstructing projectiles or exploration sight.
	/// Called only after a water placement commits; the pit already owns assembly walkability and navigation.</summary>
	public void AddWalkingBarrier(Rect2 area) =>
		_walkingBarriers.Add((new BoxShape3D { Size = new Vector3(area.Size.X, Room.TileSize, area.Size.Y) },
			new Vector3(area.GetCenter().X, Room.TileSize / 2f, area.GetCenter().Y)));

	/// <summary>Stops walking bodies across a chamfered or polygonal water footprint (e.g. diagonal natural lake corners).</summary>
	public void AddWalkingBarrier(Vector2[] polygon)
	{
		if (CollisionOutlines.CreatePrism(polygon, Room.TileSize) is { } prism)
			_walkingBarriers.Add((prism, Vector3.Zero));
	}

	/// <summary>
	/// Places a plan at <paramref name="at"/>. Required pieces go in together or not at all and must keep the room
	/// <see cref="IsAcceptable"/>; optional pieces are then tried one by one. Leaves the blueprint unchanged on false.
	/// Required <see cref="Prop.Sunken"/> pieces sink into a pit cut from the floor tiles whose centers they cover, in
	/// piece order. They may extend under perimeter walls; circulation and prop overlap checks still apply. The required
	/// pieces may also claim a <paramref name="landing"/>: an area in front of stairs that no floor prop may ever cover and that every doorway
	/// must keep reaching, for the rest of the assembly.
	/// <paramref name="allowPitOverhang"/> lets rail corners span existing pits; only overlaps inside those pits are exempt.
	/// </summary>
	public bool TryPlace(PlacementPlan plan, Transform3D at, Rect2? landing = null, bool allowPitOverhang = false)
	{
		// Placements never nest, so nothing older can be undone.
		_gridChanges.Clear();
		int first = _pieces.Count;
		if (!TryPlaceOne(plan, at, landing, allowPitOverhang)) return false;
		RecordPlacedUses(first);
		return true;
	}

	/// <summary>
	/// Places every plan at its transform, or none of them: mirrored furniture stands complete or not at all. Each plan
	/// goes through the checks of <see cref="TryPlace"/>, then <paramref name="accept"/> may still turn the whole set down
	/// (with every piece in place, so it can measure the result). Leaves the blueprint unchanged on false.
	/// </summary>
	public bool TryPlaceTogether(IReadOnlyList<(PlacementPlan Plan, Transform3D At)> placements, Func<bool> accept = null)
	{
		_gridChanges.Clear();
		var start = Save();
		foreach (var (plan, at) in placements)
		{
			if (TryPlaceOne(plan, at, null, false)) continue;
			Restore(start);
			return false;
		}
		if (accept?.Invoke() == false)
		{
			LastRejection = $"{placements[0].Plan.Pieces[0].Prop.Id}: would cut large bodies off";
			Restore(start);
			return false;
		}
		RecordPlacedUses(start.Pieces);
		return true;
	}

	private void RecordPlacedUses(int first)
	{
		for (int index = first; index < _pieces.Count; index++)
		{
			var placed = _pieces[index];
			_uses[placed.Prop] = _uses.GetValueOrDefault(placed.Prop) + 1;
			_uses[(placed.Prop, placed.Variant)] = _uses.GetValueOrDefault((placed.Prop, placed.Variant)) + 1;
		}
	}

	private bool TryPlaceOne(PlacementPlan plan, Transform3D at, Rect2? landing, bool allowPitOverhang)
	{
		if (plan.IsEmpty) return false;
		var start = Save();
		foreach (var piece in plan.Pieces.Where(piece => !piece.Optional))
		{
			if (TryAdd(piece, at * piece.Local, checkConnectivity: false, allowPitOverhang)) continue;
			Restore(start);
			return false;
		}
		foreach (var sunken in _pieces.Skip(start.Pieces).Where(piece => piece.Prop.Sunken).ToList())
		foreach (var tile in Footprint.Tiles.Where(tile => XZ(sunken.Envelope).HasPoint(RoomFootprint.TileCenter(tile).Xz())))
		{
			_pits.Add(tile);
			Block(RoomFootprint.TileArea(RoomFootprint.TileCenter(tile)));
		}
		if (!IsAcceptable)
		{
			LastRejection = $"{plan.Pieces[0].Prop.Id}: would cut off a doorway or exceed the pocket budget";
			Restore(start);
			return false;
		}
		if (landing is { } area)
		{
			string blocker = _pieces.FirstOrDefault(piece => piece.Prop.Mount == PropMount.Floor && XZ(piece.Envelope).Intersects(area)).Prop?.Id;
			if (blocker != null || !HasFloorSupport(area.Grow(-.05f)) || !IsReachable(area.GetCenter()))
			{
				LastRejection = $"{plan.Pieces[0].Prop.Id}: its landing is {(blocker != null ? $"covered by {blocker}" : "off the floor or cut off from the doorways")}";
				Restore(start);
				return false;
			}
			_landings.Add(area);
		}
		foreach (var piece in plan.Pieces.Where(piece => piece.Optional))
		{
			var before = Save();
			if (!TryAdd(piece, at * piece.Local, checkConnectivity: true, allowPitOverhang: allowPitOverhang)) Restore(before);
		}
		return true;
	}

	/// <summary>
	/// Transform that stands a plan against a wall run, starting <paramref name="along"/> units from the run's start.
	/// Floor plans put their required pieces' back on the wall face; wall-mounted plans hang on the mounting surface at
	/// the anchor's height.
	/// </summary>
	public Transform3D AgainstWall(PlacementPlan plan, WallRun run, float along)
	{
		var anchor = plan.Pieces[0].Prop;
		var facing = new Transform3D(run.Facing, Vector3.Zero);
		var all = facing * plan.Bounds();
		var required = facing * plan.Bounds(includeOptional: false);
		var (alongMin, alongMax) = Project(all, run.Tangent);
		bool wallMount = anchor.Mount == PropMount.Wall;
		float face = SpanDepth(run, along, along + (alongMax - alongMin), wallMount) - (wallMount ? anchor.WallInset : 0);
		var origin = run.Place(all, required, along, face);
		if (wallMount) origin.Y = anchor.MountHeight;
		return new Transform3D(run.Facing, origin);
	}

	/// <summary>
	/// Frame on a run's wall face: origin at the run's middle, +Z into the room, X along the wall. Local X spans
	/// -LengthUnits/2..+LengthUnits/2, so layouts built in this frame work on every wall regardless of direction.
	/// </summary>
	public Transform3D RunFrame(WallRun run) =>
		new(run.Facing, run.LineStart + run.Tangent * (run.LengthUnits / 2) + run.Inward * RunDepth(run));

	/// <summary>Distance along a run (from its start) of a room-local point.</summary>
	public static float AlongRun(WallRun run, Vector3 point) => (point - run.LineStart).Dot(run.Tangent);

	/// <summary>Extent of the plan along the run, including optional pieces.</summary>
	public float WidthAlong(PlacementPlan plan, WallRun run)
	{
		var (min, max) = Project(new Transform3D(run.Facing, Vector3.Zero) * plan.Bounds(), run.Tangent);
		return max - min;
	}

	/// <summary>
	/// Wall-mounted props only hang within one unbroken stretch of the spans <paramref name="decorMounts"/> gives the
	/// edges behind them: never across a post, a frame or a wall that takes no decor.
	/// </summary>
	public static bool HasWallSupport(Aabb envelope, WallRun run, Func<Vector2I, Vector2I, MountSpan[]> decorMounts)
	{
		var (min, max) = Project(envelope, run.Tangent);
		float start = run.LineStart.Dot(run.Tangent);
		min -= start;
		max -= start;
		int first = Mathf.FloorToInt((min + Tolerance) / Room.TileSize);
		int last = Mathf.FloorToInt((max - Tolerance) / Room.TileSize);
		if (first < 0 || last >= run.Length) return false;
		return run.MountSpans(decorMounts, first, last).Any(span => min >= span.From - Tolerance && max <= span.To + Tolerance);
	}

	/// <summary>Wall-mounted props only hang within one unbroken stretch of the room's <see cref="DecorMounts"/>.</summary>
	public bool HasWallSupport(Aabb envelope, WallRun run) =>
		HasWallSupport(envelope, run, DecorMounts);

	private bool TryAdd(PlannedPiece piece, Transform3D transform, bool checkConnectivity, bool allowPitOverhang = false)
	{
		var geometry = piece.Prop.Geometry(piece.Variant);
		var envelope = transform * geometry.Envelope;
		var area = XZ(envelope);
		if (piece.Prop.MaxPerRoom > 0 && _pieces.Count(other => other.Prop == piece.Prop) >= piece.Prop.MaxPerRoom)
			return Reject(piece, "the room already holds as many as it takes");
		if (piece.Prop.Mount == PropMount.Floor)
		{
			if (!HasTileSupport(area.Grow(-.05f), allowPitOverhang ? Footprint.IsFloor : IsFloor)) return Reject(piece, "extends past the floor");
			if (!piece.Prop.Sunken && _wallBoxes.Any(wall => XZ(wall).Grow(-Tolerance).Intersects(area))) return Reject(piece, "overlaps a wall");
			if (piece.Prop.Blocking && _reserved.Any(reserved => reserved.Intersects(area))) return Reject(piece, "blocks reserved circulation");
			if (_landings.Any(landing => landing.Intersects(area))) return Reject(piece, "covers a stair landing");
			if (!piece.Prop.FeedsChannel && _floorFeatures.Any(feature => !feature.HoldsFurniture && feature.Area.Intersects(area))) return Reject(piece, "stands on a grate or drain");
		}
		else if (piece.Prop.Mount == PropMount.Ceiling)
		{
			// It takes no floor, so walkways, landings and grates below it stay in use.
			if (!HasTileSupport(area, Footprint.IsFloor) || _wallBoxes.Any(wall => XZ(wall).Intersects(area))) return Reject(piece, "hangs into a wall");
		}
		else if (!Interior.Grow(1).Encloses(area))
		{
			return Reject(piece, "hangs outside the room");
		}
		foreach (var other in _pieces)
		{
			if (piece.Prop.Structural && other.Prop.Structural) continue;
			float gap = Mathf.Max(piece.Prop.Gap, other.Prop.Gap);
			bool vertical = envelope.Position.Y < other.Envelope.End.Y - .01f && envelope.End.Y > other.Envelope.Position.Y + .01f;
			var otherArea = XZ(other.Envelope).Grow(gap - Tolerance);
			if (vertical && otherArea.Intersects(area)
				&& !(allowPitOverhang && HasTileSupport(otherArea.Intersection(area).Grow(-Tolerance), _pits.Contains)))
				return Reject(piece, $"overlaps {other.Prop.Id}");
		}
		_pieces.Add(new(piece.Prop, piece.Variant, transform, envelope));
		foreach (var solid in geometry.Solids)
		{
			var box = transform * solid;
			_gridChanges.Add(Grid.SaveRegion(XZ(box)));
			Grid.AddObstacle(box);
		}
		if (checkConnectivity && geometry.Solids.Count > 0 && !IsAcceptable) return Reject(piece, "would cut off a doorway or exceed the pocket budget");
		if (piece.Prop.Interactive)
		{
			// Keep the front clear so the prop stays usable after later placements.
			var front = transform * new Aabb(new Vector3(geometry.Envelope.Position.X, 0, geometry.Envelope.End.Z),
				new Vector3(geometry.Envelope.Size.X, 1, 1.4f));
			Reserve(XZ(front));
		}
		return true;
	}

	private bool Reject(PlannedPiece piece, string reason)
	{
		LastRejection = $"{piece.Prop.Id}: {reason}";
		return false;
	}

	private bool HasFloorSupport(Rect2 area) => HasTileSupport(area, IsFloor);

	private static bool HasTileSupport(Rect2 area, Func<Vector2I, bool> supports)
	{
		float half = Room.TileSize / 2f;
		int left = Mathf.FloorToInt((area.Position.X + half) / Room.TileSize);
		int right = Mathf.FloorToInt((area.End.X + half) / Room.TileSize);
		int top = Mathf.FloorToInt((area.Position.Y + half) / Room.TileSize);
		int bottom = Mathf.FloorToInt((area.End.Y + half) / Room.TileSize);
		for (int x = left; x <= right; x++)
		for (int z = top; z <= bottom; z++)
			if (!supports(new(x, z))) return false;
		return true;
	}

	/// <summary>Blocks <paramref name="area"/> on the grid as part of the placement in progress.</summary>
	private void Block(Rect2 area)
	{
		_gridChanges.Add(Grid.SaveRegion(area));
		Grid.AddObstacle(area);
	}

	private readonly record struct Checkpoint(int GridChanges, int Pieces, int Reserved, int Pits, int Landings);

	private Checkpoint Save() => new(_gridChanges.Count, _pieces.Count, _reserved.Count, _pits.Count, _landings.Count);

	private void Restore(Checkpoint checkpoint)
	{
		// Newest first, so overlapping regions end with the values from before the earliest change.
		for (int index = _gridChanges.Count - 1; index >= checkpoint.GridChanges; index--) Grid.RestoreRegion(_gridChanges[index]);
		_gridChanges.RemoveRange(checkpoint.GridChanges, _gridChanges.Count - checkpoint.GridChanges);
		_pieces.RemoveRange(checkpoint.Pieces, _pieces.Count - checkpoint.Pieces);
		_reserved.RemoveRange(checkpoint.Reserved, _reserved.Count - checkpoint.Reserved);
		_pits.RemoveRange(checkpoint.Pits, _pits.Count - checkpoint.Pits);
		_landings.RemoveRange(checkpoint.Landings, _landings.Count - checkpoint.Landings);
	}

	/// <summary>
	/// Instantiates every accepted prop under a Props node of the room; mesh-library props get static collision.
	/// Interior doors (cell gates) get stable room-local identities from their prop and order. Pieces with a hazard beat
	/// go under one <see cref="TrapGauntlet"/>, tuned before they enter the tree.
	/// </summary>
	public void EmitProps()
	{
		var root = new Node3D { Name = "Props" };
		using var lighting = GenerationRandom.Create(Seed, GenerationRandom.Cosmetic, $"room-lighting:{Type.Id}");
		Room.AddChild(root);
		TrapGauntlet gauntlet = null;
		for (int index = 0; index < _pieces.Count; index++)
		{
			var piece = _pieces[index];
			var node = CreateNode(piece, index);
			ConfigureLighting(node, lighting, Type.FixtureLitChance);
			if (node is Door { Interior: not null } door) door.Interior.Id = $"{piece.Prop.Id}:{index}";
			if (piece.Beat is { } beat)
			{
				if (node is not TrapHazard hazard)
				{
					node.Free();
					throw new InvalidOperationException($"Prop {piece.Prop.Id}: only trap hazard scenes take a hazard beat.");
				}
				hazard.Tune(beat);
				if (gauntlet == null) root.AddChild(gauntlet = new TrapGauntlet { Name = "Gauntlet" });
				gauntlet.AddChild(node);
			}
			else root.AddChild(node);
			Room.Furnishings.Add((node, piece.EnvelopeIn(node)));
			// A wall prop's front faces +Z of its placement, into the room. Only those flat on one wall hang on its mounts;
			// a corner piece turned across two walls keeps the corner it was placed by. Pipes need their wall as much as decor does.
			var inward = piece.Transform.Basis.Z.Normalized();
			if (piece.Prop is { Mount: PropMount.Wall } or { NeedsPlainWall: true } && Mathf.Max(Mathf.Abs(inward.X), Mathf.Abs(inward.Z)) > .99f)
				Room.WallProps.Add((node, node.Transform.AffineInverse() * piece.Envelope, node.Basis.Inverse() * inward));
			if (piece.Prop.Grave) Room.Graves.Add((node, node.Transform.AffineInverse() * piece.Envelope));
			if (piece.Prop.Structural)
			{
				string meshItem = piece.Prop.Scenes.Length == 0 ? piece.Prop.Items[piece.Variant] : null;
				// Pieces run along their turned local X. Scene roots carry the turn, mesh and wrapped pieces turn a child,
				// so express that direction in the node's own frame to survive the room's later rotation.
				Vector3 run = node.Basis.Inverse() * (piece.Transform.Basis * piece.Prop.Turn).X;
				Room.StructuralProps.Add((node, meshItem, run));
				MarkBodies(node, CollisionOutlines.PartitionLayer);
			}
			if (piece.Prop.Railing) MarkBodies(node, CollisionOutlines.RailingLayer);
		}
		// A low curb can be climbed by rounded character colliders. Water needs a full-height actor-only barrier.
		if (_walkingBarriers.Count > 0)
		{
			var barriers = new StaticBody3D { Name = "WalkingBarriers", CollisionLayer = CollisionOutlines.WalkingTerrainLayer, CollisionMask = 0 };
			Room.AddChild(barriers);
			foreach (var (shape, position) in _walkingBarriers)
				barriers.AddChild(new CollisionShape3D { Position = position, Shape = shape });
		}
	}

	/// <summary>Adds <paramref name="layer"/> to every solid body of a placed prop.</summary>
	private static void MarkBodies(Node3D prop, uint layer)
	{
		foreach (var body in prop.FindChildren("*", nameof(StaticBody3D), true, false).Cast<StaticBody3D>())
			if ((body.CollisionLayer & CollisionOutlines.PropsLayer) != 0) body.CollisionLayer |= layer;
	}

	private static readonly StringName PropIdMeta = "prop_id";

	/// <summary>
	/// Marks <paramref name="node"/> as the placed <paramref name="prop"/>: by its id for <see cref="PropsById"/>, and as
	/// hanging on a wall for the wall cutaway. Call it before the node enters the tree, where its meshes are finished.
	/// </summary>
	internal static void Tag(Node3D node, Prop prop)
	{
		node.SetMeta(PropIdMeta, prop.Id);
		if (prop.Mount == PropMount.Wall) node.AddToGroup(DungeonSurfaceFinish.WallMountedGroup);
	}

	/// <summary>Every node under <paramref name="root"/> that stands for the prop <paramref name="id"/>.</summary>
	internal static IEnumerable<Node3D> PropsById(Node root, string id) => root.FindChildren("*", nameof(Node3D), true, false)
		.OfType<Node3D>().Where(node => node.GetMeta(PropIdMeta, "").AsString() == id);

	/// <summary>Assigns fixture state before entering the tree, on a cosmetic RNG stream independent of placement.</summary>
	internal static void ConfigureLighting(Node node, RandomNumberGenerator rng, float litChance)
	{
		if (node is LightFixture fixture) fixture.IsLit = litChance >= 1f || (litChance > 0f && rng.Randf() < litChance);
		foreach (Node child in node.GetChildren()) ConfigureLighting(child, rng, litChance);
	}

	/// <summary>
	/// The collider for one of a prop's shapes. A shape hanging inside the actor height band (a wall shelf, a trophy)
	/// reaches down to the floor, as floor reachability and navigation already treat it: an actor walking into it meets
	/// an upright face, never an underside that presses it into the floor and pins it there.
	/// </summary>
	private static CollisionShape3D Collider(Shape3D shape, Transform3D transform, Transform3D placement)
	{
		var points = CollisionOutlines.Points(shape).Select(point => placement * transform * point).ToArray();
		float bottom = points.Min(point => point.Y);
		if (bottom <= ClearanceGrid.MinimumBlockingHeight || bottom >= ClearanceGrid.MaximumBlockingHeight)
			return new CollisionShape3D { Shape = shape, Transform = transform };
		// Room space, floor at 0: the shape's points plus their footprint on the floor.
		var column = points.Concat(points.Select(point => point with { Y = 0 })).ToArray();
		return new CollisionShape3D { Shape = new ConvexPolygonShape3D { Points = column }, Transform = placement.AffineInverse() };
	}

	/// <summary>A placed piece's node, named by its prop and <paramref name="index"/> and marked by <see cref="Tag"/>.</summary>
	internal static Node3D CreateNode(PlacedPiece piece, int index = 0)
	{
		var node = CreateVisual(piece);
		node.Name = $"{piece.Prop.Id.Split('.').Last()}_{index}";
		Tag(node, piece.Prop);
		if (!piece.Prop.CastsShadow)
			foreach (var mesh in node.FindChildren("*", nameof(GeometryInstance3D), true, false).Cast<GeometryInstance3D>()) mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
		if (piece.Prop.Motion == null) return node;
		var effect = piece.Prop.Motion.Instantiate();
		if (effect is not AmbientMotionComponent motion)
		{
			effect.Free(); node.Free();
			throw new InvalidOperationException($"Prop {piece.Prop.Id}: Motion must instantiate an AmbientMotionComponent.");
		}
		motion.Target = node;
		node.AddChild(motion);
		return node;
	}

	private static Node3D CreateVisual(PlacedPiece piece)
	{
		var prop = piece.Prop;
		var turn = new Transform3D(prop.Turn, Vector3.Zero);
		if (prop.Scenes.Length > 0)
		{
			var instance = prop.Scenes[piece.Variant].Instantiate<Node3D>();
			instance.Transform = piece.Transform * turn;
			if (!prop.Blocking || instance.FindChildren("*", nameof(CollisionShape3D), true, false).Count > 0) return instance;
			// A bare model (an imported glTF) blocks with box colliders over its measured solids, like mesh-library props.
			var wrapper = new Node3D { Transform = piece.Transform };
			instance.Transform = turn;
			wrapper.AddChild(instance);
			var sceneBody = new StaticBody3D { Name = "Body", CollisionLayer = 16, CollisionMask = 0 };
			foreach (var solid in prop.Geometry(piece.Variant).Solids)
				sceneBody.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = solid.Size }, Position = solid.GetCenter() });
			wrapper.AddChild(sceneBody);
			return wrapper;
		}
		int item = prop.Library.FindItemByName(prop.Items[piece.Variant]);
		// Structural pieces may be stretched along a run; physics needs unscaled shapes, so the scale moves onto the
		// mesh and into box colliders sized from the measured solids.
		var scale = piece.Transform.Basis.Scale;
		bool scaled = !scale.IsEqualApprox(Vector3.One);
		var stretch = new Transform3D(Basis.FromScale(scale), Vector3.Zero);
		var node = new Node3D { Transform = scaled ? new Transform3D(piece.Transform.Basis.Orthonormalized(), piece.Transform.Origin) : piece.Transform };
		node.AddChild(new MeshInstance3D
		{
			Name = "Mesh", Mesh = prop.Library.GetItemMesh(item),
			Transform = (scaled ? stretch : Transform3D.Identity) * turn * prop.Library.GetItemMeshTransform(item),
		});
		var geometry = prop.Geometry(piece.Variant);
		if (!prop.Blocking && geometry.Shapes.Count == 0) return node;
		// Props share the arrangement collision layer: they block actors and navigation but not exploration sight.
		var body = new StaticBody3D { Name = "Body", CollisionLayer = 16, CollisionMask = 0 };
		node.AddChild(body);
		if (scaled)
		{
			foreach (var solid in geometry.Solids)
			{
				var box = stretch * solid;
				body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = box.Size }, Position = box.GetCenter() });
			}
		}
		else if (geometry.Shapes.Count > 0)
		{
			foreach (var (shape, transform) in geometry.Shapes) body.AddChild(Collider(shape, transform, node.Transform));
		}
		else
		{
			var box = geometry.Envelope;
			body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = box.Size }, Position = box.GetCenter() });
		}
		return node;
	}

	public static Vector2 XZ(Vector3 point) => new(point.X, point.Z);
	public static Rect2 XZ(Aabb box) => new(box.Position.X, box.Position.Z, box.Size.X, box.Size.Z);

	/// <summary>Interval a box covers along an axis-aligned unit direction (which may point down an axis).</summary>
	public static (float Min, float Max) Project(Aabb box, Vector3 axis)
	{
		float a = box.Position.Dot(axis), b = box.End.Dot(axis);
		return (Mathf.Min(a, b), Mathf.Max(a, b));
	}
}