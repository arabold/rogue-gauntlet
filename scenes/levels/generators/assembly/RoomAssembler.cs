using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>A valid room or group exhausted its spatial choices. Only this failure may retry another layout.</summary>
internal sealed class RoomFitException(string message) : InvalidOperationException(message);

/// <summary>Overrides for single-room or cluster assembly; production defaults stay seeded and defer to each <see cref="RoomType"/>.</summary>
public sealed record RoomAssemblyOptions
{
	public const int Seeded = -1;
	public const int Off = -2;
	/// <summary>Index into the type's palette, or <see cref="Seeded"/>.</summary>
	public int Shape { get; init; } = Seeded;
	public int Walls { get; init; } = Seeded;
	public int Floor { get; init; } = Seeded;
	/// <summary>Index into the type's column patterns (always placed), <see cref="Seeded"/> (type's chance) or <see cref="Off"/>.</summary>
	public int Columns { get; init; } = Seeded;
	public bool Furnish { get; init; } = true;
	/// <summary>The look whose wall styles, floor styles and steps apply; null takes them all. Style indices count within it.</summary>
	public WorldTag Look { get; init; }
	/// <summary>In a stairs room at a realm border, the tag of the realm its stairs lead to, whose
	/// <see cref="FurnishingStep.Borders"/> steps apply; null everywhere else.</summary>
	public WorldTag Across { get; init; }
	/// <summary>The staircase a <see cref="StairsStep"/> builds in place of its own content; null keeps the content.</summary>
	public Prop Stairs { get; init; }
	/// <summary>The motifs of the floor the room stands on, which decide its motif styles and steps; null takes them all
	/// (previews). Style indices count among the styles they leave.</summary>
	public IReadOnlySet<WorldTag> Motifs { get; init; }
	/// <summary>When false, suppresses secret doors even on room types with non-zero <see cref="RoomType.SecretDoorChance"/>.</summary>
	public bool? AllowSecretDoors { get; init; }
	public float? DoorChance { get; init; }
	public float? SecretDoorChance { get; init; }
	public SecretDetectionProfile SecretDetection { get; init; }
	public int? MinDoorways { get; init; }
	/// <summary>The most doorways the layout allows: it tightens the room type's own limit and never raises it.</summary>
	public int? MaxDoorways { get; init; }

	/// <summary>
	/// These options for the stairs room of a floor of <paramref name="realm"/>, with <paramref name="across"/> the realm
	/// the stairs lead to when that is another one. The stairs down are the lower realm's, so both ends of a flight match.
	/// </summary>
	public RoomAssemblyOptions WithStairs(Realm realm, Realm across, bool down) =>
		this with { Across = across?.Tag, Stairs = down ? (across ?? realm).StairsDown : realm.StairsUp };
}

/// <summary>
/// Runs a <see cref="RoomType"/>'s axes in a fixed order and returns a finished room with its content:
/// shape → doorways → walls → circulation → columns → furnishing steps → floor → props. Each axis draws from its own
/// stream, so changing one axis (a floor style, columns on/off) never rerolls the others. Required steps that do not
/// fit retry with a new shape; a type that never fits throws instead of delivering a different room.
/// </summary>
public static partial class RoomAssembler
{
	/// <summary>
	/// Body radius every reachability check guarantees: the largest ordinary walking body (skeletons). The player and
	/// smaller monsters fit wherever it does; the room-bound Warden is staged with its own clearance.
	/// </summary>
	public const float ActorRadius = .6f;
	private const float CirculationWidth = 2.4f;
	private const float ApproachDepth = 3f;
	/// <summary>The tile row, counted from the far end, an arena's way out opens on: past the landmark there.</summary>
	private const int ArenaExitRow = 2;
	/// <summary>An arena's doorways come as its way in, then its way out.</summary>
	private const int ArenaWayOut = 1;
	private static readonly Vector2I[] Directions = [Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left];

	public static Room Assemble(RoomType type, ulong seed, WorldTag look = null) => Build(type, seed, new RoomAssemblyOptions { Look = look }).Room;

	/// <summary>Assembles a room and returns its blueprint (the room plus its walkability, for previews and tests).</summary>
	public static RoomBlueprint Build(RoomType type, ulong seed, RoomAssemblyOptions options = null)
	{
		options ??= new RoomAssemblyOptions();
		var errors = type.Validate();
		if (errors.Length > 0) throw new InvalidOperationException(string.Join("\n", errors));
		string failure = "";
		for (int attempt = 0; attempt < type.Attempts; attempt++)
		{
			var blueprint = TryBuild(type, seed, attempt, options, out failure);
			if (blueprint != null) return blueprint;
		}
		throw new RoomFitException($"Room type {type.Id} seed {seed}: no layout fits after {type.Attempts} attempts; last: {failure}.");
	}

	private static RoomBlueprint TryBuild(RoomType type, ulong seed, int attempt, RoomAssemblyOptions options, out string failure)
	{
		using var shapeRng = GenerationRandom.Create(seed, GenerationRandom.Layout, $"{type.Id}:shape:{attempt}");
		var shape = options.Shape >= 0 ? type.Shapes[options.Shape] : Weighted.Pick(type.Shapes, entry => entry.Weight, shapeRng);
		var footprint = shape.Build(shapeRng);
		int effectiveMaxDoorways = Math.Min(options.MaxDoorways ?? type.MaxDoorways, type.MaxDoorways);
		int effectiveMinDoorways = options.MinDoorways ?? Math.Min(type.MinDoorways, effectiveMaxDoorways);
		effectiveMaxDoorways = Math.Max(effectiveMinDoorways, effectiveMaxDoorways);
		var doorways = ChooseDoorways(type, footprint, effectiveMinDoorways, effectiveMaxDoorways, shapeRng);
		if (doorways.Count < effectiveMinDoorways || doorways.Count > effectiveMaxDoorways)
		{
			failure = "the shape cannot fit the required doorways";
			return null;
		}
		// Accents can leave too few mounting points for required fixtures. Keep the original
		// first draw, then give each new footprint its own deterministic wall roll.
		string wallKey = attempt == 0 ? $"{type.Id}:walls" : $"{type.Id}:walls:{attempt}";
		using var wallRng = GenerationRandom.Create(seed, GenerationRandom.Decoration, wallKey);
		using var floorRng = GenerationRandom.Create(seed, GenerationRandom.Decoration, $"{type.Id}:floor");
		using var doorRng = GenerationRandom.Create(seed, GenerationRandom.Layout, $"{type.Id}:doors");
		using var secretRng = GenerationRandom.Create(seed, GenerationRandom.Layout, $"{type.Id}:secret-doors");
		using var columnRng = GenerationRandom.Create(seed, GenerationRandom.Layout, $"{type.Id}:columns");
		var wallStyles = type.WallsIn(options.Look, options.Motifs);
		var floorStyles = type.FloorsIn(options.Look, options.Motifs);
		var walls = options.Walls >= 0 ? wallStyles[options.Walls] : Weighted.Pick(wallStyles, entry => entry.Weight, wallRng);
		var floor = options.Floor >= 0 ? floorStyles[options.Floor] : Weighted.Pick(floorStyles, entry => entry.Weight, floorRng);
		var room = CreateRoom(type, floor.Library, walls.Library);
		room.Walls = walls;
		try
		{
			var blueprint = new RoomBlueprint(room, type, footprint, doorways, seed, ActorRadius) { Shape = shape, Walls = walls, Floor = floor, Stairs = options.Stairs };
			var doors = AddDoorways(blueprint, options, doorRng, secretRng);
			if (!walls.Build(blueprint, wallRng))
			{
				failure = $"wall style {walls.Id} cannot fit this shape";
				room.Free();
				return null;
			}
			failure = WallFootprints.FindOverlap(room.WallGridMap);
			if (failure != "")
			{
				room.Free();
				return null;
			}
			blueprint.FinishStructure();
			ReserveCirculation(blueprint);
			PlaceColumns(blueprint, options, columnRng);
			if (options.Furnish)
			{
				var steps = type.StepsIn(options.Look);
				for (int index = 0; index < steps.Length; index++)
				{
					var step = steps[index];
					if (step.WallStyles.Length > 0 && !step.WallStyles.Contains(walls.Id)) continue;
					if (!WorldTag.Suits(step.Motifs, options.Motifs)) continue;
					if (step.Borders.Length > 0 && !step.Borders.Contains(options.Across)) continue;
					if (Mathf.Min(blueprint.Interior.Size.X, blueprint.Interior.Size.Y) < step.MinimumWidth) continue;
					using var chanceRng = blueprint.Random($"step:{index}:{step.Id}:chance");
					if (chanceRng.Randf() >= step.Chance) continue;
					using var stepRng = blueprint.Random($"step:{index}:{step.Id}");
					int placed = step.Furnish(blueprint, stepRng);
					if (placed >= step.MinimumCount) continue;
					failure = placed < 0 ? $"step {step.Id} could not fit" : $"step {step.Id} placed fewer than {step.MinimumCount}";
					if (blueprint.LastRejection != "") failure += $" (last rejection: {blueprint.LastRejection})";
					room.Free();
					return null;
				}
			}
			floor.Paint(blueprint, floorRng);
			// After the floor, so grates, drains and rugs count and stay uncovered; its own stream shifts nothing else.
			if (options.Furnish && type.Interior != null)
			{
				using var interiorRng = blueprint.Random("interior");
				InteriorFill.Run(blueprint, type.Interior, interiorRng);
			}
			blueprint.EmitProps();
			room.SetLayout(footprint, blueprint.Pits, blueprint.Doorways.Zip(doors).ToArray(), blueprint.WaterTiles,
				type.DoorwayPlacement == DoorwayPlacement.Arena ? doorways[ArenaWayOut].Tile : null);
			failure = "";
			return blueprint;
		}
		catch
		{
			room.Free();
			throw;
		}
	}

	private static Room CreateRoom(RoomType type, MeshLibrary floorLibrary, MeshLibrary wallLibrary)
	{
		var room = new Room { Name = type.Id.Split('.').Last().ToPascalCase(), Type = type };
		room.FloorGridMap = AddGridMap(room, "FloorGridMap", floorLibrary);
		room.WallGridMap = AddGridMap(room, "WallGridMap", wallLibrary);
		// Rugs lie in the decoration map; FloorRug assigns its library.
		room.DecorationGridMap = AddGridMap(room, "DecorationGridMap", null);
		return room;
	}

	private static GridMap AddGridMap(Room room, string name, MeshLibrary library)
	{
		var grid = new GridMap { Name = name, MeshLibrary = library, CellSize = Vector3.One, CellCenterX = false, CellCenterY = false, CellCenterZ = false };
		room.AddChild(grid);
		return grid;
	}

	/// <summary>Entrances only on the bounding rectangle's outer edges, where corridors can reach them.</summary>
	private static List<RoomDoorway> ChooseDoorways(RoomType type, RoomFootprint footprint, int minDoorways, int maxDoorways, RandomNumberGenerator rng)
	{
		var candidates = new List<RoomDoorway>();
		foreach (var tile in footprint.Tiles)
		foreach (var direction in Directions)
		{
			var outside = tile + direction;
			if (outside.X < 0 || outside.Y < 0 || outside.X >= footprint.Width || outside.Y >= footprint.Length) candidates.Add(new(tile, direction));
		}
		int count = rng.RandiRange(minDoorways, maxDoorways);
		var chosen = new List<RoomDoorway>();
		var placement = type.DoorwayPlacement;
		if (maxDoorways == 1 && placement == DoorwayPlacement.LongAxisEnds)
		{
			placement = DoorwayPlacement.SingleEnd;
		}
		switch (placement)
		{
			case DoorwayPlacement.LongAxisEnds:
			case DoorwayPlacement.SingleEnd:
				// A single end leaves the far wall for a focal point (an altar, a desk).
				var ends = placement == DoorwayPlacement.SingleEnd ? new[] { rng.Randf() < .5f ? Vector2I.Up : Vector2I.Down } : new[] { Vector2I.Up, Vector2I.Down };
				foreach (var direction in ends)
				{
					var end = candidates.Where(candidate => candidate.Direction == direction && IsApart(candidate, chosen))
						.OrderBy(candidate => Mathf.Abs(candidate.Tile.X - (footprint.Width - 1) / 2f)).ThenBy(candidate => candidate.Tile.X)
						.FirstOrDefault();
					if (end == default) return [];
					chosen.Add(end);
				}
				Spread(candidates.Where(candidate => candidate.Direction.X != 0).ToList(), chosen, Mathf.Max(0, count - chosen.Count), footprint, rng);
				break;
			case DoorwayPlacement.Arena:
				var entrance = candidates.Where(candidate => candidate.Direction == Vector2I.Down)
					.MinBy(candidate => Mathf.Abs(candidate.Tile.X - (footprint.Width - 1) / 2f));
				var side = rng.Randf() < .5f ? Vector2I.Left : Vector2I.Right;
				var exit = candidates.FirstOrDefault(candidate => candidate.Direction == side && candidate.Tile.Y == ArenaExitRow);
				if (entrance == default || exit == default) return [];
				chosen.AddRange([entrance, exit]);
				break;
			case DoorwayPlacement.LongSides:
				Spread(candidates.Where(candidate => candidate.Direction.X != 0).ToList(), chosen, count, footprint, rng);
				break;
			default:
				Spread(candidates, chosen, count, footprint, rng);
				break;
		}
		return chosen;
	}

	/// <summary>Spreads doorways over different walls first, preferring wall middles, never on neighbouring tiles.</summary>
	private static void Spread(List<RoomDoorway> candidates, List<RoomDoorway> chosen, int count, RoomFootprint footprint, RandomNumberGenerator rng)
	{
		int target = chosen.Count + count;
		var byDirection = candidates.GroupBy(candidate => candidate.Direction).Select(group => group.OrderBy(candidate => group.Key.X != 0
			? Mathf.Abs(candidate.Tile.Y - (footprint.Length - 1) / 2f) : Mathf.Abs(candidate.Tile.X - (footprint.Width - 1) / 2f)).ToList()).ToList();
		for (int index = byDirection.Count - 1; index > 0; index--)
		{
			int other = rng.RandiRange(0, index);
			(byDirection[index], byDirection[other]) = (byDirection[other], byDirection[index]);
		}
		foreach (var wall in byDirection)
		{
			if (chosen.Count >= target) return;
			var pick = wall.FirstOrDefault(candidate => IsApart(candidate, chosen));
			if (pick != default) chosen.Add(pick);
		}
		var rest = candidates.Where(candidate => !chosen.Contains(candidate)).ToList();
		while (chosen.Count < target && rest.Count > 0)
		{
			int index = rng.RandiRange(0, rest.Count - 1);
			var candidate = rest[index];
			rest.RemoveAt(index);
			if (IsApart(candidate, chosen)) chosen.Add(candidate);
		}
	}

	private static bool IsApart(RoomDoorway candidate, List<RoomDoorway> chosen) =>
		chosen.All(other => Mathf.Abs(other.Tile.X - candidate.Tile.X) + Mathf.Abs(other.Tile.Y - candidate.Tile.Y) > 1);

	/// <summary>
	/// Fills every doorway's wall gap for good: a secret door at <see cref="RoomType.SecretDoorChance"/>, otherwise
	/// the wall style's door at <see cref="RoomType.DoorChance"/>, otherwise its opening frame at <see cref="RoomType.FrameChance"/>,
	/// otherwise nothing, an open walkway. Every other edge of the room is walled. Returns each doorway's door, null for
	/// a frame or walkway.
	/// </summary>
	private static Door[] AddDoorways(RoomBlueprint blueprint, RoomAssemblyOptions options, RandomNumberGenerator rng, RandomNumberGenerator secretRng)
	{
		var doors = new Door[blueprint.Doorways.Count];
		float secretChance = options.SecretDoorChance ?? blueprint.Type.SecretDoorChance;
		float doorChance = options.DoorChance ?? blueprint.Type.DoorChance;
		float frameChance = blueprint.Type.FrameChance;
		bool allowSecrets = options.AllowSecretDoors ?? true;
		var detection = options.SecretDetection ?? blueprint.Type.SecretDetection;
		for (int index = 0; index < doors.Length; index++)
		{
			var doorway = blueprint.Doorways[index];
			float yaw = MapData.FacingYaw(doorway.Direction);
			bool secret = secretRng.Randf() < secretChance && allowSecrets;
			bool door = rng.Randf() < doorChance || secret;
			bool frame = rng.Randf() < frameChance;
			if (!door)
			{
				if (frame) AddOpening(blueprint, doorway, yaw, index);
				continue;
			}
			ReserveFrame(blueprint.Room, doorway);
			var node = doors[index] = (index == ArenaWayOut && blueprint.Type.WayOutDoor is { } wayOut ? wayOut : blueprint.Walls.DoorScene).Instantiate<Door>();
			node.Name = $"Door{index + 1}";
			node.Position = doorway.Edge;
			node.RotationDegrees = new Vector3(0, yaw, 0);
			blueprint.Room.AddChild(node);
			if (secret)
			{
				if (node.Secret == null) throw new InvalidOperationException($"Room type {blueprint.Type.Id}: secret door scene needs a SecretDoorComponent.");
				int item = blueprint.Walls.Library.FindItemByName(blueprint.Walls.FallbackStraight);
				node.Secret.InitializeRoomDoor(blueprint.Walls.Library, item, detection,
					GenerationRandom.DeriveSeed(blueprint.Seed, "secret-discovery", $"{blueprint.Type.Id}:{index}"));
			}
		}
		return doors;
	}

	/// <summary>
	/// Sets the wall style's opening frame into a doorless doorway's wall gap, turned like a door would be. Its posts
	/// cover the wall ends on both sides. An arched opening's jambs are solid; a scaffold frame leaves the whole gap passable.
	/// </summary>
	private static void AddOpening(RoomBlueprint blueprint, RoomDoorway doorway, float yaw, int index)
	{
		var library = blueprint.Walls.Library;
		int item = library.FindItemByName(blueprint.Walls.Opening);
		if (item < 0) return;
		ReserveFrame(blueprint.Room, doorway);
		var frame = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yaw)), doorway.Edge);
		var opening = new MeshInstance3D
		{
			Name = $"Opening{index + 1}",
			Mesh = library.GetItemMesh(item),
			Transform = frame * library.GetItemMeshTransform(item),
		};
		blueprint.Room.AddChild(opening);
		// Solid like a door's frame and on the same layer. A shape over the middle is a scaffold's whole hull, whose thin
		// posts stand at the wall ends: it would shut the walkway.
		var body = new StaticBody3D { Name = "Frame", CollisionLayer = CollisionOutlines.PropsLayer, CollisionMask = 0 };
		var shapes = library.GetItemShapes(item);
		for (int shape = 0; shape + 1 < shapes.Count; shape += 2)
		{
			var solid = shapes[shape].As<Shape3D>();
			var at = shapes[shape + 1].AsTransform3D();
			if ((at * solid.GetDebugMesh().GetAabb()).HasPoint(Vector3.Up)) continue;
			body.AddChild(new CollisionShape3D { Shape = solid, Transform = library.GetItemMeshTransform(item).AffineInverse() * at });
		}
		if (body.GetChildCount() > 0) opening.AddChild(body);
		else body.Free();
	}

	/// <summary>Reserves the frame's full visual footprint for wall fitting without narrowing actor clearance.</summary>
	private static void ReserveFrame(Room room, RoomDoorway doorway) =>
		room.FramedEdges.Add(((Vector3I)doorway.Edge, doorway.Direction.Y != 0));

	/// <summary>Keeps doorway approaches (and optionally door-to-door paths) free of furniture.</summary>
	private static void ReserveCirculation(RoomBlueprint blueprint)
	{
		if (blueprint.Type.Circulation == CirculationMode.None) return;
		foreach (var doorway in blueprint.Doorways)
		{
			blueprint.Reserve(Strip(doorway.Edge, doorway.Edge - doorway.Outward * ApproachDepth, growEnds: false));
		}
		if (blueprint.Type.Circulation != CirculationMode.DoorToDoorSpine) return;
		for (int index = 1; index < blueprint.Doorways.Count; index++)
		{
			var path = TilePath(blueprint.Footprint, blueprint.Doorways[index - 1].Tile, blueprint.Doorways[index].Tile);
			for (int step = 1; step < path.Count; step++)
				blueprint.Reserve(Strip(RoomFootprint.TileCenter(path[step - 1]), RoomFootprint.TileCenter(path[step])));
		}
	}

	/// <summary>An axis-aligned strip of circulation width between two points on a shared row or column. Spine segments
	/// also extend past their ends so turns stay covered; doorway approaches stop at their depth.</summary>
	private static Rect2 Strip(Vector3 from, Vector3 to, bool growEnds = true)
	{
		var a = RoomBlueprint.XZ(from);
		var b = RoomBlueprint.XZ(to);
		var strip = new Rect2(a, Vector2.Zero).Expand(b);
		if (growEnds) return strip.Grow(CirculationWidth / 2);
		bool alongX = Mathf.Abs(b.X - a.X) > Mathf.Abs(b.Y - a.Y);
		return alongX ? strip.GrowIndividual(0, CirculationWidth / 2, 0, CirculationWidth / 2) : strip.GrowIndividual(CirculationWidth / 2, 0, CirculationWidth / 2, 0);
	}

	private static List<Vector2I> TilePath(RoomFootprint footprint, Vector2I from, Vector2I to)
	{
		var previous = new Dictionary<Vector2I, Vector2I> { [from] = from };
		var queue = new Queue<Vector2I>([from]);
		while (queue.TryDequeue(out var tile) && tile != to)
			foreach (var direction in Directions)
			{
				var next = tile + direction;
				if (!footprint.IsFloor(next) || !previous.TryAdd(next, tile)) continue;
				queue.Enqueue(next);
			}
		var path = new List<Vector2I>();
		if (!previous.ContainsKey(to)) return path;
		for (var tile = to; tile != from; tile = previous[tile]) path.Add(tile);
		path.Add(from);
		path.Reverse();
		return path;
	}

	private static void PlaceColumns(RoomBlueprint blueprint, RoomAssemblyOptions options, RandomNumberGenerator rng)
	{
		var type = blueprint.Type;
		bool enabled = rng.Randf() < type.ColumnChance;
		var pattern = Weighted.Pick(type.Columns, entry => entry.Weight, rng);
		if (options.Columns == RoomAssemblyOptions.Off) return;
		if (options.Columns >= 0)
		{
			pattern = type.Columns[options.Columns];
			enabled = true;
		}
		if (!enabled || pattern == null) return;
		if (pattern.Place(blueprint, rng) > 0) blueprint.Columns = pattern;
	}
}