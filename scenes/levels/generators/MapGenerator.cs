using System;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using Godot;

[Tool]
public partial class MapGenerator : Node3D
{
	// Every partial opens its own export group, so the Inspector groups stay right whatever order the partials compile in.
	[ExportGroup("Generation")]
	[Export(PropertyHint.Range, "1,100,1,or_greater")] public uint DungeonDepth { get; set => SetWithinBounds<uint>(ref field, value, 1, uint.MaxValue); } = 1;
	[Export] public uint MapWidth { get; set => SetWithinBounds<uint>(ref field, value, 20, 100); } = 20;
	[Export] public uint MapDepth { get; set => SetWithinBounds<uint>(ref field, value, 20, 100); } = 20;
	[Export] public uint MaxRooms { get; set => SetWithinBounds<uint>(ref field, value, 1, 100); } = 10;
	[Export] public ulong Seed { get; set; } = 42;
	/// <summary>Editor: rebuilds the floor preview on demand instead of after every property change.</summary>
	[ExportToolButton("Regenerate preview")] public Callable RegeneratePreviewButton => Callable.From(GenerateEditorPreview);

	/// <summary>
	/// Pins every floor to one plan (tests, the map harness, previews). Leave it empty in the game: each realm picks its
	/// floors' plans (<see cref="Realm.FloorPlans"/>, <see cref="Realm.BossProfile"/>, <see cref="WorldAtlas.UniqueFloorPlans"/>).
	/// </summary>
	[Export] public FloorProfile Profile { get; set; }
	[Export] public MobFactory MobFactory { get; set; }

	/// <summary>The shared room catalog: entrances and exits by theme, and the rooms of realms that schedule none.</summary>
	[Export] public RoomPool Rooms { get; set; }
	/// <summary>
	/// The world: the realms in descent order, whose realm covering <see cref="DungeonDepth"/> schedules the floor's rooms
	/// and headline (<see cref="RealmFloor"/>) and supplies its corridor tiles, and the run's one-off floors, gauntlets
	/// and fountains.
	/// </summary>
	[Export] public WorldAtlas Atlas { get; set; }

	/// <summary>Where the current floor lies in the world, resolved once before its first layout attempt.</summary>
	public FloorPlace CurrentPlace { get; private set; }
	/// <summary>The run's hero's starting equipment (<see cref="RunState.StartingGear"/>), which the floor's loot skips; the level sets it.</summary>
	public IReadOnlySet<string> StartingGear { get; set; }
	/// <summary>The realm the current floor builds from.</summary>
	public Realm CurrentRealm => CurrentPlace?.Realm;
	/// <summary>The current floor's view of its realm's schedule: its number, headline and rooms on offer.</summary>
	public RealmFloor CurrentRealmFloor { get; private set; }
	/// <summary>The floor recipe every layout attempt of the current floor builds with.</summary>
	public FloorProfile CurrentProfile { get; private set; }
	/// <summary>The floor's air: its basin's own, else its realm's.</summary>
	public AtmosphereProfile CurrentAtmosphere => CurrentProfile?.Basin?.Atmosphere ?? CurrentRealm?.Atmosphere;
	/// <summary>The current floor's map size in tiles: its profile's <see cref="FloorProfile.MapSize"/>, or the generator's,
	/// width and depth swapped when its layout turned the map (<see cref="RoomLayoutStrategy.TurnsMap"/>).</summary>
	public Vector2I FloorSize { get; private set; }
	/// <summary>The current attempt's room budget: its profile's <see cref="FloorProfile.RoomCount"/>, or <see cref="MaxRooms"/>.</summary>
	private uint RoomBudget => CurrentProfile?.RoomCount > 0 ? (uint)CurrentProfile.RoomCount : MaxRooms;
	private RoomPool _realmRooms;
	private EncounterPlan _encounter;
	private DungeonTileFactory Corridors => CurrentRealm?.Corridors;
	/// <summary>The current floor's corridor wall family, which its motifs choose (<see cref="DungeonTileFactory.WallsFor"/>).</summary>
	private WallStyle CorridorWalls => Corridors?.WallsFor(CurrentPlace?.Motifs);
	/// <summary>The full wall tile rooms build partitions from; an arcade's piers are half tiles that carry arches.</summary>
	private const string PartitionItem = "wall";
	private readonly HashSet<Vector3I> _dividerCells = [];
	/// <summary>Floor library items the rooms laid as inlays (drains, gutters): no trap lies on a tile holding one.</summary>
	private readonly HashSet<int> _inlayItems = [];
	/// <summary>World boxes of the decor hanging on room walls once the floor's walls are final: later wall mounts keep clear of them.</summary>
	private readonly List<Aabb> _wallDecor = [];
	private readonly HashSet<(Vector3I Center, bool Horizontal)> _framedEdges = [];

	public MapData Map;
	/// <summary>The current attempt's floor: generation queries it while it fills, gameplay once it is frozen.</summary>
	public GeneratedFloor Floor { get; private set; }
	[Export] public GridMap FloorGridMap { get; set; }
	[Export] public GridMap WallGridMap { get; set; }
	[Export] public GridMap DecorationGridMap { get; set; }
	[Export] public GridMap OcclusionGridMap { get; set; }
	/// <summary>Draws the black roof over the void, opened where a wall is cut away.</summary>
	[Export] public Shader VoidCapShader { get; set; }
	/// <summary>Parent of everything generation places on the floor: rooms, doors, props, traps and loose loot.</summary>
	[Export] public Node3D FloorContent { get; set; }
	/// <summary>Applies the floor's authored surface finishes to runtime mesh-library props under <see cref="FloorContent"/>.</summary>
	[Export] public DungeonSurfaceFinish SurfaceFinish { get; set; }

	// Shared unlit black cap mesh for permanent void coverage.
	private PlaneMesh _occlusionCapMesh;

	/// <summary>
	/// Y level the flat void occluder caps sit at (slightly above wall-top
	/// height at 4.0f to prevent z-fighting with the wall copings underneath).
	/// A horizontal cap has no tall front face, so it hides the void
	/// without clipping rooms behind it in the isometric view. Tune visually.
	/// </summary>
	public const float OcclusionCapHeight = 4.02f;

	private const int OcclusionItemId = 0;

	/// <summary>
	/// Extra rows/columns of occluder caps placed beyond the map bounds so the
	/// outer walls of edge rooms are hidden against the void.
	/// </summary>
	private const int OcclusionMargin = 2;

	public Godot.Collections.Array<SpawnPoint> EnemySpawnPoints;

	/// <summary>The level this generator builds, if any: its gatekeeper marker and threat profile.</summary>
	private Level _level;

	public override void _EnterTree() => _level = this.GetAncestorOrNull<Level>();

	public override void _Ready()
	{
		GD.Print("Initializing map generator...");
		if (FloorGridMap == null || WallGridMap == null || DecorationGridMap == null || OcclusionGridMap == null || FloorContent == null || VoidCapShader == null)
		{
			GD.PushError($"{Name}: assign the floor, wall, decoration and occlusion GridMaps, the floor content node and the void cap shader.");
			return;
		}
		OcclusionGridMap.MeshLibrary = BuildOcclusionMeshLibrary();

		if (Engine.IsEditorHint())
		{
			GenerateEditorPreview();
		}
	}

	/// <summary>Builds the editor preview, logging a failure instead of breaking the scene's editor instantiation.</summary>
	private void GenerateEditorPreview()
	{
		try
		{
			GenerateMap(false);
		}
		catch (Exception e)
		{
			GD.PushError($"{Name}: preview generation failed: {e.Message}");
		}
	}

	/// <summary>Ignores out-of-range Inspector values instead of storing them.</summary>
	private static void SetWithinBounds<T>(ref T field, T value, T min, T max) where T : IComparable<T>
	{
		if (Comparer<T>.Default.Compare(value, min) < 0 || Comparer<T>.Default.Compare(value, max) > 0) return;
		field = value;
	}

	/// <summary>
	/// Copies the room's floor, wall and decoration cells into the floor's GridMaps, shifted by <paramref name="offset"/>,
	/// and frees the room's own maps. The room is not in the tree yet, so they never reach the servers.
	/// </summary>
	private void MergeRoomGridMaps(Room room, Vector3I offset)
	{
		foreach (var cell in room.DividerCells) _dividerCells.Add(cell + offset);
		_inlayItems.UnionWith(room.InlayItems);
		foreach (var material in room.FootstepMaterials) Floor.RegisterFootstepMaterial(material);
		foreach (var (center, horizontal) in room.FramedEdges) _framedEdges.Add((center + offset, horizontal));
		foreach (var (source, target) in new[] { (room.FloorGridMap, FloorGridMap), (room.WallGridMap, WallGridMap), (room.DecorationGridMap, DecorationGridMap) })
		{
			foreach (Vector3I cell in source.GetUsedCells())
				target.SetCellItem(cell + offset, source.GetCellItem(cell), source.GetCellItemOrientation(cell));
			room.RemoveChild(source);
			source.Free();
		}
		room.FloorGridMap = room.WallGridMap = room.DecorationGridMap = null;
	}

	private LevelGenerationContext _random;
	public int GenerationAttempt { get; private set; }

	/// <summary>Recreates a reward stream without advancing generation or gameplay RNGs.</summary>
	public RandomNumberGenerator CreateSourceLootRng(string sourceId)
	{
		return GenerationRandom.Create(Seed, GenerationRandom.Loot, sourceId);
	}

	private FloorPlan GenerateRooms()
	{
		GD.Print("Generating rooms...");

		// The shop's room or the headline first, then the rare room the run may have put here.
		var special = new List<SpecialRoom>();
		if (CurrentRealmFloor?.Headline is { } headline) special.Add(new(headline));
		else if (ShopRoom() is { } shop) special.Add(new(shop, nearArrival: true));
		if (CurrentRealmFloor?.RunRoom is { } room) special.Add(new(room));
		var goal = AttemptGoal();
		var context = new FloorBuildContext(_realmRooms, CurrentProfile, Floor.Encounter, RoomBudget, _random.Layout, [.. special], goal);
		// Until a plan is returned, the layout owns unparented rooms, including any it
		// has already placed. Free is idempotent for clusters the layout rejected itself.
		var created = new List<RoomCluster>();
		_realmRooms.ClusterCreated += created.Add;
		FloorPlan plan;
		try
		{
			plan = CurrentProfile.Layout.GenerateLayout(Map, context);
		}
		catch
		{
			foreach (var cluster in created) cluster.Free();
			throw;
		}
		finally { _realmRooms.ClusterCreated -= created.Add; }
		foreach (var owed in special.Select(room => room.Definition))
			if (!plan.Placements.Any(placed => placed.Cluster.Source == owed))
				GD.Print($"No room for the special room {owed.Id} on this layout attempt.");
		if (CurrentGauntlet != null && goal == null) GD.Print($"No room for the gauntlet {CurrentGauntlet.Id}; this attempt goes without it.");
		PlaceClusters(plan.Placements);
		return plan;
	}

	private void PlaceClusters(List<(RoomCluster Cluster, Vector2I Position)> placements)
	{
		GD.Print("Placing rooms...");
		int index = 0;
		int roomIndex = 0;
		try
		{
			for (; index < placements.Count; index++)
			{
				var (cluster, clusterPosition) = placements[index];
				foreach (var member in cluster.Members)
				{
					var room = member.Room;
					var tilePosition = clusterPosition + member.Offset;
					var offset = Map.TileToWorld(tilePosition) - room.Origin;
					MergeRoomGridMaps(room, offset);
					var nodes = room.FindChildren("*", "", true, false).ToList();
					string PlaceId(Node node) => $"depth:{DungeonDepth}:room:{roomIndex}:{room.GetPathTo(node)}";
					// Loot props (the treasury chest) roll their rewards from a stream keyed to their place on the floor, and the
					// stairs' player spawners take an ID from it too.
					foreach (var loot in nodes.OfType<LootTableComponent>())
						loot.SourceId = PlaceId(loot);
					foreach (var nest in nodes.OfType<MonsterNest>())
						nest.SourceId = PlaceId(nest);
					foreach (var spawn in nodes.OfType<SpawnPoint>().Where(spawn => string.IsNullOrEmpty(spawn.PersistentId)))
						spawn.PersistentId = PlaceId(spawn);

					// Moved into place before it enters the tree: Godot defers transform notifications, so a room moved after
					// AddChild would keep its colliders at the origin for the rest of the frame, under every placement query.
					// Rooms join the floor content, whose solids the reachability and navigation grids read.
					room.Translate(offset);
					FloorContent.AddChild(room);
					RegisterRoomRegion(room, tilePosition, member, index, nodes.OfType<Door>());
					roomIndex++;
				}
				cluster.DetachRooms();
			}
		}
		finally
		{
			for (; index < placements.Count; index++) placements[index].Cluster.Free();
		}
	}

	/// <summary>
	/// Records which master tiles belong to a placed room so the room can later be
	/// looked up by tile and revealed by its exact (possibly non-rectangular) shape.
	/// </summary>
	private void RegisterRoomRegion(Room room, Vector2I position, ClusterMember member, int clusterId, IEnumerable<Door> doors)
	{
		var region = new RoomRegion(Floor.Rooms.Count)
		{
			TypeId = room.Type?.Id ?? "",
			Tags = room.Type?.Tags ?? [],
			SlotId = member.SlotId,
			MustTraverse = member.MustTraverse,
			ReserveAccess = member.ReserveAccess,
			ClusterId = clusterId,
		};
		room.RegionId = region.Id;
		Floor.AddRoom(region, room, position);
		RegisterInteriorDoors(region, doors);
	}

	/// <summary>Gives interior doors (cell gates) their room-scoped connection IDs.</summary>
	private static void RegisterInteriorDoors(RoomRegion region, IEnumerable<Door> doors)
	{
		var interiorIds = new HashSet<string>();
		foreach (var door in doors.Where(door => door.Interior != null))
		{
			if (string.IsNullOrWhiteSpace(door.Interior.Id) || !interiorIds.Add(door.Interior.Id)
				|| door.Lock?.Definition != null || door.Secret?.IsSecret == true)
				throw new InvalidOperationException("Interior doors require unique local IDs and unlocked, non-secret access.");
			door.ConnectionId = $"room:{region.Id}:interior:{door.Interior.Id}";
		}
	}

	/// <summary>
	/// A connector is connected when a corridor was routed out of one of its open
	/// sides (rooms never sit adjacent, so a real link always has a corridor tile).
	/// </summary>
	private bool IsConnectorConnected(Vector2I connector)
	{
		foreach (var direction in Map.GetConnectorDirections(connector.X, connector.Y))
		{
			var outside = connector + direction;
			if (Map.IsWithinBounds(outside.X, outside.Y) && Map.IsPassage(outside.X, outside.Y))
			{
				return true;
			}
		}

		return false;
	}

	private bool ConnectRooms(FloorPlan plan)
	{
		GD.Print("Connecting rooms...");

		using var connectorRng = GenerationRandom.Create(Seed, GenerationRandom.Layout, $"corridors:{GenerationAttempt}");
		CurrentProfile.Connector.ConnectRooms(Map, plan, Floor.Rooms, connectorRng);

		// Doorways are structural commitments, including both ends of a hall's aisle, and their doors and frames are
		// already set. Never turn an unrouteable doorway into a wall and deliver a different room.
		foreach (var room in Floor.Rooms)
		foreach (var tile in room.ConnectorTiles)
			if (!IsConnectorConnected(tile))
			{
				GD.Print($"Required doorway at {tile} could not be connected; retrying layout.");
				return false;
			}

		if (!AreAllWalkableTilesConnected())
		{
			GD.Print("Floor layout has disconnected regions; retrying layout.");
			return false;
		}

		if (!ValidateMustTraverseCutVertices())
		{
			GD.Print("MustTraverse room could be bypassed; retrying layout.");
			return false;
		}

		PlaceBasin();
		PlaceCorridors();
		if (!PlaceWalls()) return false;
		return RemoveWallPropsOffMounts();
	}

	/// <summary>
	/// Rooms hang their decor before the floor walls its corridors. Where a corridor wall then meets a room's wall, a
	/// junction takes over half of the room's edge and may stand a post behind a prop; those props come down. The rest
	/// are the floor's <see cref="_wallDecor"/>. Trap hazards never come down, which would open a free lane through their
	/// gauntlet: the wall pass keeps their edges whole (<see cref="HazardWallEdges"/>), and a hazard left off its wall all
	/// the same fails the attempt.
	/// </summary>
	private bool RemoveWallPropsOffMounts()
	{
		var itemCache = new System.Collections.Generic.Dictionary<int, (Aabb Bounds, Aabb UpperBounds, string Name)>();
		MountSpan[] MountsAt(Vector2I tile, Vector2I outward) =>
			WallFootprints.MeasureEdge(WallGridMap, WallStyle.EdgeCell(tile, outward), -outward, Room.TileSize, itemCache).Mounts;
		_wallDecor.Clear();
		foreach (var room in FloorContent.GetChildren().OfType<Room>())
		{
			foreach (var (node, envelope, inward) in room.WallProps)
			{
				var (box, run) = WallPropInGrid(node, envelope, inward);
				if (RoomBlueprint.HasWallSupport(box, run, MountsAt)) _wallDecor.Add(node.GlobalTransform * envelope);
				else if (node is TrapHazard)
				{
					GD.Print($"Trap hazard {node.Name} in {room.Name} lost its wall; retrying layout.");
					return false;
				}
				else node.Free();
			}
			room.WallProps.Clear();
		}
		return true;
	}

	/// <summary>
	/// The wall edges, as wall-grid cells, that the rooms' trap hazards hang on. The floor's wall pass keeps them whole, so
	/// a corridor junction never takes half of one and stands its seam behind a gauntlet's spout.
	/// </summary>
	private HashSet<(Vector3I Center, bool Horizontal)> HazardWallEdges()
	{
		var edges = new HashSet<(Vector3I Center, bool Horizontal)>();
		foreach (var room in FloorContent.GetChildren().OfType<Room>())
		foreach (var (node, envelope, inward) in room.WallProps)
		{
			if (node is not TrapHazard) continue;
			var (_, run) = WallPropInGrid(node, envelope, inward);
			for (int index = 0; index < run.Length; index++)
				edges.Add((WallStyle.EdgeCell(run.TileAt(index), run.Outward), run.Outward.X == 0));
		}
		return edges;
	}

	/// <summary>A room's wall prop in the floor's wall grid: its envelope and the run of tile edges it hangs in front of.</summary>
	private (Aabb Box, WallRun Run) WallPropInGrid(Node3D node, Aabb envelope, Vector3 inward)
	{
		var transform = WallGridMap.GlobalTransform.AffineInverse() * node.GlobalTransform;
		var box = transform * envelope;
		return (box, WallRun.Behind(box, transform.Basis * inward));
	}

	private bool AreAllWalkableTilesConnected()
	{
		int walkableCount = 0;
		Vector2I start = default;
		for (int x = 0; x < Map.Width; x++)
		{
			for (int z = 0; z < Map.Height; z++)
			{
				if (!Map.IsWalkable(x, z)) continue;
				if (walkableCount == 0) start = new Vector2I(x, z);
				walkableCount++;
			}
		}
		return walkableCount == 0 || AccessSolutionValidator.Reachable(Map, start, new HashSet<Vector2I>()).Count == walkableCount;
	}

	private bool ValidateMustTraverseCutVertices()
	{
		if (Floor.Rooms.Count < 2 || !Floor.Rooms.Any(r => r.MustTraverse)) return true;

		int arrivalRoomId = RoomRegionFor(Floor.Arrival);
		int exitRoomId = RoomRegionFor(Floor.Goal);
		if (arrivalRoomId < 0 || exitRoomId < 0 || arrivalRoomId == exitRoomId) return true;

		var arrivalTile = Floor.Rooms[arrivalRoomId].Tiles.FirstOrDefault(t => Map.IsWalkable(t.X, t.Y));
		if (!Map.IsWalkable(arrivalTile.X, arrivalTile.Y)) return true;

		foreach (var region in Floor.Rooms)
		{
			if (!region.MustTraverse
				|| region.Id == arrivalRoomId
				|| region.Id == exitRoomId)
			{
				continue;
			}

			var blocked = new HashSet<Vector2I>(region.Tiles);
			var reached = AccessSolutionValidator.Reachable(Map, arrivalTile, blocked);
			if (Floor.Rooms[exitRoomId].Tiles.Any(t => Map.IsWalkable(t.X, t.Y) && reached.Contains(t)))
			{
				return false;
			}
		}

		return true;
	}

	private void PlaceCorridors()
	{
		GD.Print("Placing corridors...");
		var islandFloor = CurrentProfile?.Basin?.IslandFloor;
		Floor.RegisterFootstepMaterial(Corridors.Floor);
		Floor.RegisterFootstepMaterial(islandFloor);
		var floorLibrary = FloorGridMap.MeshLibrary;
		var islandItemIds = islandFloor is { Large.Count: > 0 } ? new Dictionary<string, int>() : null;
		var shore = islandItemIds != null ? BasinTiling.ShoreCorridors(Map) : null;
		for (int x = 0; x < Map.Width; x++)
		{
			for (int z = 0; z < Map.Height; z++)
			{
				var position = Map.TileToWorld(x, z);
				if ((Map.IsCorridor(x, z) || Map.IsConnector(x, z)) && FloorGridMap.GetCellItem(position) < 0)
				{
					int tileIndex;
					if (shore?.Contains(new Vector2I(x, z)) == true)
					{
						string itemName = Weighted.Pick(islandFloor.Large, _random.Decoration);
						if (!islandItemIds.TryGetValue(itemName, out tileIndex))
						{
							tileIndex = floorLibrary.FindItemByName(itemName);
							islandItemIds[itemName] = tileIndex;
						}
					}
					else
					{
						tileIndex = Corridors.GetCorridorTileIndex(_random.Decoration);
					}
					FloorGridMap.SetCellItem(position, tileIndex, 0);
				}
			}
		}
	}

	private bool PlaceWalls()
	{
		var tiles = new List<(Vector2I Tile, Vector3I Center)>();
		for (int x = 0; x < Map.Width; x++)
		for (int z = 0; z < Map.Height; z++)
			if (Map.IsExplorable(x, z)) tiles.Add((new Vector2I(x, z), Map.TileToWorld(x, z)));

		using var rng = GenerationRandom.Create(Seed, GenerationRandom.Decoration, $"corridor-walls:{GenerationAttempt}");
		var library = WallGridMap.MeshLibrary;
		var itemIds = new System.Collections.Generic.Dictionary<string, int>();
		var walls = CorridorWalls;
		int ItemOf(string name)
		{
			if (!itemIds.TryGetValue(name, out int id)) itemIds[name] = id = library.FindItemByName(name);
			return id;
		}
		// Its own stream, so dressing the halves leaves the whole pieces as drawn. Only between corridors: a room chose
		// where its decor hangs by its own plain halves.
		using var halfRng = GenerationRandom.Create(Seed, GenerationRandom.Decoration, $"corridor-halves:{GenerationAttempt}");
		int PickHalf(Vector3I center, bool horizontal)
		{
			var side = horizontal ? Vector3I.Back : Vector3I.Right;
			bool room = false;
			foreach (var at in new[] { center + side * (Room.TileSize / 2), center - side * (Room.TileSize / 2) })
			{
				var tile = Map.WorldToTile(at);
				room |= Map.IsWithinBounds(tile.X, tile.Y) && Map.IsRoom(tile.X, tile.Y);
			}
			return room ? -1 : ItemOf(Weighted.Pick(walls.CorridorHalves, halfRng));
		}
		return BoundaryWallBuilder.Build(WallGridMap, tiles, (tile, dx, dz) => Map.HasWallToward(tile.X, tile.Y, new Vector2I(dx, dz)),
			(_, isPartition) => ItemOf(walls.DrawEdge(rng, isPartition)),
			dividerCells: _dividerCells, framedEdges: _framedEdges, structural: walls.Pieces,
			heldEdges: HazardWallEdges(), pickHalf: walls.CorridorHalves.Count > 0 ? PickHalf : null);
	}

	/// <summary>
	/// Builds the single-item mesh library used by the occlusion grid: an unlit
	/// black horizontal cap that covers one logical tile footprint at wall-top
	/// height. Contiguous void tiles tile into a continuous flat black roof.
	/// </summary>
	private MeshLibrary BuildOcclusionMeshLibrary()
	{
		var library = new MeshLibrary();
		library.CreateItem(OcclusionItemId);
		library.SetItemName(OcclusionItemId, "void_occluder");
		library.SetItemMesh(OcclusionItemId, OcclusionCapMesh);
		// Floor tiles are centered on their cell, so the cap centers in X/Z; lift it
		// to wall-top height so it forms a flat roof over the void.
		library.SetItemMeshTransform(
			OcclusionItemId,
			new Transform3D(Basis.Identity, new Vector3(0, OcclusionCapHeight, 0)));

		return library;
	}

	/// <summary>
	/// The shared unlit black cap covering one void tile footprint.
	/// Visible from both sides so the cap reads as black at any camera yaw.
	/// </summary>
	private PlaneMesh OcclusionCapMesh => _occlusionCapMesh ??= new PlaneMesh
	{
		Size = new Vector2(Room.TileSize, Room.TileSize),
		Material = new ShaderMaterial { Shader = VoidCapShader },
	};

	/// <summary>Decorates corridor walls, corners, thresholds, and straight spans using the realm's corridor steps that suit the floor's motifs.</summary>
	private void DecorateCorridors()
	{
		var dungeonTiles = Corridors;
		if (dungeonTiles == null || dungeonTiles.Steps.Length == 0) return;
		ulong corridorSeed = GenerationRandom.DeriveSeed(Seed, GenerationRandom.Decoration, $"corridors:{GenerationAttempt}");
		var blueprint = new CorridorBlueprint(this, CorridorWalls, corridorSeed);
		for (int index = 0; index < dungeonTiles.Steps.Length; index++)
		{
			var step = dungeonTiles.Steps[index];
			if (step == null || !WorldTag.Suits(step.Motifs, CurrentPlace?.Motifs)) continue;
			using var rng = blueprint.Random($"{index}:{step.Id}");
			if (rng.Randf() <= step.Chance)
			{
				step.Decorate(blueprint, rng);
			}
		}

		blueprint.EmitProps(this, dungeonTiles.FixtureLitChance);
		foreach (var outline in blueprint.Furnishings) AddStanding(outline);
		Floor.DoorFrames = Outlines(blueprint.PassagewayFrames);
	}

	/// <summary>Caps permanent void and the outer margin. Gameplay exploration is rendered separately.</summary>
	private void PlaceOcclusion()
	{
		GD.Print("Placing occlusion...");
		if (OcclusionGridMap == null)
		{
			return;
		}

		for (int x = -OcclusionMargin; x < Map.Width + OcclusionMargin; x++)
		{
			for (int z = -OcclusionMargin; z < Map.Height + OcclusionMargin; z++)
			{
				if (!Map.IsExplorable(x, z))
				{
					OcclusionGridMap.SetCellItem(Map.TileToWorld(x, z), OcclusionItemId, 0);
				}
			}
		}
	}

	/// <summary>
	/// The region of the room holding <paramref name="node"/>, even when a staircase trigger extends beyond its floor
	/// tiles; -1 outside every room.
	/// </summary>
	internal int RoomRegionFor(Node node) => node?.GetAncestorOrNull<Room>()?.RegionId ?? -1;

	private void FindProgressionAnchors()
	{
		// Rooms are generated content, so this is a typed query over them rather than an authored reference. The exit
		// room carries a spawn point too, for arriving from below; the descent arrival is the one the floor is built around.
		var nodes = LiveNodes<Node3D>().ToList();
		Floor.Arrival = nodes.OfType<PlayerSpawnPoint>()
			.FirstOrDefault(point => point.SpawnAfterTravelDirection == GameSession.LevelTravelDirection.Down);
		Floor.ArrivalFromBelow = nodes.OfType<PlayerSpawnPoint>()
			.FirstOrDefault(point => point.SpawnAfterTravelDirection == GameSession.LevelTravelDirection.Up);
		Floor.Descent = nodes.OfType<LevelTransitionTrigger>()
			.FirstOrDefault(trigger => trigger.Direction == GameSession.LevelTravelDirection.Down);
		Floor.WorldAnchor = nodes.OfType<WorldAnchor>().FirstOrDefault();
		Floor.StairLandings = nodes.OfType<PlayerSpawnPoint>().Select(point => point.LandingPosition).ToList();
		Floor.SpawnAnchors = nodes.Where(node => node is IProgressionAnchor || node.IsInGroup("stairs"))
			.Select(node => node.GlobalPosition).Concat(Floor.StairLandings).ToList();
		if (Floor.Arrival == null)
		{
			GD.PrintErr("PlayerSpawnPoint not found in the scene.");
		}
	}

	/// <summary>
	/// Decides the floor's special encounters once, before access and loot placement, so locks protect the gatekeeper's
	/// room and loot keeps clear of it. An authored marker anchored anywhere in the level wins; otherwise the roomiest
	/// fit nearest the descent. False when no room fits, so the attempt is retried.
	/// </summary>
	private bool ResolveEncounters()
	{
		var plan = Floor.Encounter;
		if (plan?.Gatekeeper == null) return true;
		var marker = GatekeeperSpawnMarker.Find(_level);
		if (marker != null)
		{
			// The marker's own facing is the boss's.
			Floor.GatekeeperSite = new Transform3D(marker.GlobalBasis, marker.GlobalPosition);
			return true;
		}
		if (!Floor.TryFindLargeEncounterPosition(Floor.Goal?.GlobalPosition ?? Vector3.Zero,
			plan.GatekeeperFit.MinimumClearance, plan.GatekeeperFit.PreferredClearance, out var position)) return false;
		Floor.GatekeeperSite = new Transform3D(Basis.Identity, position);
		return true;
	}

	/// <summary>Pack members stand within this distance of their pack's first member.</summary>
	internal const float PackRadius = 3.5f;
	/// <summary>Distance between members of one pack.</summary>
	private const float PackSpacing = 1.3f;

	/// <summary>
	/// Places the floor's packs and applies its plan. Each pack's first member takes a spawn point spaced from every
	/// other pack; the rest stand around it in the same room. The gatekeeper comes first, at its resolved site and beside
	/// the floor's packs, not in place of one: no pack stands in its room, and its escort surrounds it once the packs
	/// stand (<see cref="PlaceGatekeeperEscort"/>). Then residents move in, each into the lair the factory gave it
	/// (<see cref="Lairs"/>), and their rooms take no other pack or pool lurker. Packs in
	/// a nest need the most room, so they come before the rest. Water packs lurk in the rooms' pools instead (<see cref="PlaceWaterPacks"/>).
	/// </summary>
	private void GenerateEnemySpawnPoints()
	{
		// Secret rooms hold no monsters.
		var hidden = TilesBehindSecrets();
		var pools = WaterSites(hidden);
		var plan = Floor.Encounter;
		// Chest mimics and the reserved gatekeeper site keep packs at a distance like any other pack.
		var spawnPoints = EnemySpawnPoints.Select(spawn => spawn.GlobalPosition).ToList();
		if (Floor.GatekeeperSite is Transform3D reserved) spawnPoints.Add(reserved.Origin);

		// A nest room belongs to its brood, on top of the floor's packs.
		var nests = LiveNodes<BroodNest>().ToList();
		foreach (var nest in nests) Floor.AddLair(RoomRegionFor(nest), nest.SourceId);
		pools.RemoveAll(pool => Floor.Lairs.ContainsKey(Floor.RoomIdAt(pool[0].Origin)));

		// The gatekeeper's room is its own: only its escort, and a chest that turns out to be a mimic, shares it.
		var home = Floor.GatekeeperRoom;
		var gatekeeperPool = pools.Find(pool => home?.Tiles.Contains(Map.WorldToTile(pool[0].Origin)) == true) ?? [];
		pools.Remove(gatekeeperPool);

		var candidates = Floor.OpenTileCandidates()
			.Where(point => !hidden.Contains(Map.WorldToTile(point)) && (home == null || Floor.RoomIdAt(point) != home.Id)
				&& !Floor.Lairs.ContainsKey(Floor.RoomIdAt(point))).ToList();
		var (roomAnchors, roomSites) = LandRoomSites(candidates, spawnPoints);
		Floor.Sites = new FloorSites(pools.Count, roomSites.Keys.ToHashSet(), Lairs(roomAnchors));
		var drawn = MobFactory.CreatePacks(CurrentPlace, _level?.ThreatProfile, _random.Encounters, Floor.Sites);
		GD.Print($"Generating {drawn.Count} packs of {drawn.Sum(pack => pack.Members.Length)} monsters...");
		// Pack IDs keep each pack's place in the draw, whichever habitat places it.
		var byHabitat = drawn.Select((pack, index) => (Pack: pack, Index: index)).ToLookup(entry => entry.Pack.InWater);
		var packs = byHabitat[false].Where(entry => entry.Pack.LairRoomId < 0).ToList();

		if (Floor.GatekeeperSite is Transform3D site)
			Floor.GatekeeperSpawn = AddEnemySpawnPoint(plan.Gatekeeper, plan.GatekeeperId, site);
		foreach (var nest in nests) PlaceBrood(nest, spawnPoints);

		if (candidates.Count == 0)
		{
			GD.PrintErr("Cannot generate enemy spawn points: no valid map tiles found.");
			return;
		}

		var claimed = new HashSet<int>();
		foreach (var (pack, p) in byHabitat[false].Where(entry => entry.Pack.LairRoomId >= 0))
		{
			string id = $"depth:{DungeonDepth}:pack:{p}";
			if (!roomAnchors.TryGetValue(pack.LairRoomId, out var lair) || !TryPickSpawn(lair, point => point, spawnPoints, out var anchor))
			{
				GD.PushWarning($"{id}: no free anchor in its lair, room {pack.LairRoomId}; the pack does not spawn.");
				continue;
			}
			claimed.Add(pack.LairRoomId);
			Floor.AddLair(pack.LairRoomId, id);
			spawnPoints.Add(anchor);
			PlacePackMembers(pack, id, new Transform3D(RandomHeading(), anchor), spawnPoints, GraveSites(pack, spawnPoints));
		}
		if (claimed.Count > 0)
		{
			bool Open(Vector3 point) => !claimed.Contains(Floor.RoomIdAt(point));
			candidates = candidates.Where(Open).ToList();
			foreach (var tagged in roomSites.Values) tagged.RemoveAll(point => !Open(point));
			pools = pools.Where(pool => pool.All(site => Open(site.Origin))).ToList();
		}

		foreach (var (pack, p) in packs.OrderBy(entry => entry.Pack.NestScene == null))
		{
			string id = $"depth:{DungeonDepth}:pack:{p}";
			if (pack.AmbushScene != null && TryPlaceGuards(pack, id, candidates, spawnPoints)) continue;
			if (pack.NestScene != null && TryPlaceNest(pack, id, candidates, roomSites, spawnPoints)) continue;
			if (!TryPickPreferredSpawn(pack.SpawnProfiles, roomSites, spawnPoints, out var anchor)
				&& !TryPickSpawn(candidates, point => point, spawnPoints, out anchor))
			{
				GD.PrintErr("Could not find a valid enemy spawn point.");
				continue;
			}
			spawnPoints.Add(anchor);
			PlacePackMembers(pack, id, new Transform3D(RandomHeading(), anchor), spawnPoints);
		}
		PlaceGatekeeperEscort(plan, gatekeeperPool, spawnPoints);
		PlaceWaterPacks(byHabitat[true], pools, spawnPoints);
	}

	/// <summary>Stands the nest <paramref name="pack"/> waits in on a clear spot, in a room its monsters prefer if it can; false without one.</summary>
	private bool TryPlaceNest(EncounterPack pack, string id, List<Vector3> candidates, Dictionary<WorldTag, List<Vector3>> roomSites, List<Vector3> spawnPoints)
	{
		var turn = RandomHeading();
		var clear = NestSpots(pack.NestScene, turn, candidates).ToHashSet();
		var clearSites = roomSites.ToDictionary(room => room.Key, room => room.Value.Where(clear.Contains).ToList());
		if (!TryPickPreferredSpawn(pack.SpawnProfiles, clearSites, spawnPoints, out var spot)
			&& !TryPickSpawn([.. candidates.Where(clear.Contains)], point => point, spawnPoints, out spot)) return false;
		spawnPoints.Add(spot);
		var spawn = AddEnemySpawnPoint(pack.NestScene, $"{id}:nest", new Transform3D(turn, spot));
		spawn.IsNest = true;
		spawn.Spawned += node => ((HatchingNest)node).Hold(pack.Members[0], pack.Members.Length);
		return true;
	}

	/// <summary>
	/// Puts the crawlers a nest has already hatched around it in its room. They pay like any monster, unlike those it
	/// breeds once a hero is there; one without space is dropped.
	/// </summary>
	private void PlaceBrood(BroodNest nest, List<Vector3> spawnPoints)
	{
		const float reach = 9f, spacing = 1.6f;
		var brood = new List<Vector3>();
		for (int i = 0; i < nest.InitialBrood; i++)
		{
			if (!Floor.TryPlacePackMember(nest.GlobalPosition, brood, reach, spacing, _random.Encounters, out var point, nest.BodyRadius + 1, shutIn: true)) break;
			brood.Add(point);
			spawnPoints.Add(point);
			AddEnemySpawnPoint(nest.MinionScene, $"{nest.SourceId}:crawler:{i}", new Transform3D(RandomHeading(), point))
				.Spawned += node => nest.Adopt((EnemyBase)node);
		}
		if (brood.Count < nest.InitialBrood) GD.PushWarning($"{nest.SourceId}: only {brood.Count} of {nest.InitialBrood} crawlers fit its room.");
	}

	/// <summary>
	/// Pairs flank an entrance, a lone guard either side of it. Four guards face across two consecutive rows of a clear
	/// aisle. Where no room holds the formation, as on island floors that are mostly open ground, it lines a path between the
	/// rooms instead.
	/// Reserve the whole formation together so its own spacing never cuts a row in half.
	/// </summary>
	private bool TryPlaceGuards(EncounterPack pack, string id, List<Vector3> candidates, List<Vector3> taken)
	{
		var open = candidates.Where(point => !Floor.IsBlockedSpawnPoint(point, taken)).Select(point => Map.WorldToTile(point)).ToHashSet();
		// Side is where the first guard of each row stands.
		var sites = new List<(Vector2I Center, Vector2I Forward, Vector2I Side)>();
		bool gallery = pack.Members.Length == 4, alone = pack.Members.Length == 1;
		void Consider(Vector2I center, Vector2I forward)
		{
			if (!open.Contains(center)) return;
			int room = Floor.RoomIdAt(center);
			var side = new Vector2I(-forward.Y, forward.X);
			// Neighbouring passages can be walled off from each other, so each step must also cross open floor.
			bool Clear(Vector2I from, Vector2I to) => open.Contains(to) && Floor.RoomIdAt(to) == room && Map.CanSeeAcross(from, to);
			bool Row(Vector2I tile) => Clear(tile, tile - side) && Clear(tile, tile + side);
			if (gallery)
			{
				if (Row(center) && Clear(center, center + forward) && Row(center + forward)) sites.Add((center, forward, side));
				return;
			}
			// Each sentry sees the way the hero comes, past any corner beside it.
			bool Watches(Vector2I flank) => Clear(center, center + flank) && Map.HasTileSight(center + flank, center - forward);
			bool left = Watches(side), right = Watches(-side);
			if (alone ? left : left && right) sites.Add((center, forward, side));
			if (alone && right) sites.Add((center, forward, -side));
		}

		void ConsiderAisles(bool inRooms)
		{
			foreach (var point in candidates)
			{
				var tile = Map.WorldToTile(point);
				if ((Floor.RoomIdAt(tile) >= 0) != inRooms) continue;
				Consider(tile, Vector2I.Right);
				Consider(tile, Vector2I.Down);
				if (gallery) continue; // Its two rows face each other, so turning it around changes nothing.
				Consider(tile, Vector2I.Left);
				Consider(tile, Vector2I.Up);
			}
		}

		if (gallery) ConsiderAisles(inRooms: true);
		else
		{
			// Open archways have connector tiles too. Leave space for the frame and any swinging door.
			foreach (var room in Floor.Rooms)
			foreach (var door in room.ConnectorTiles)
			foreach (var outside in Map.GetConnectorDirections(door.X, door.Y))
			{
				var entry = door - outside;
				if (Floor.RoomIdAt(entry) != room.Id) continue;
				Consider(entry, -outside);
				if (open.Contains(entry)) Consider(entry - outside, -outside);
			}
		}
		if (sites.Count == 0) ConsiderAisles(inRooms: false);
		if (sites.Count == 0) return false;

		var (start, axis, flank) = sites[_random.Encounters.RandiRange(0, sites.Count - 1)];
		var guards = new List<AmbushComponent>();
		for (int m = 0; m < pack.Members.Length; m++)
		{
			var center = start + axis * (m / 2);
			var offset = m % 2 == 0 ? flank : -flank;
			Vector3 point = Map.TileToWorld(center + offset);
			Vector3 facing = Map.TileToWorld(gallery ? center : start - axis);
			var site = new Transform3D(Basis.LookingAt(facing - point), point);
			AddAmbushSpawnPoint(pack.AmbushScene, $"{id}:{m}", site, guards);
			taken.Add(point);
		}
		return true;
	}

	/// <summary>A pack faces one way, so it reads as a group.</summary>
	private Basis RandomHeading() => new(Vector3.Up, (float)(_random.Encounters.Randf() * 2 * Math.PI));

	/// <summary>
	/// Where <paramref name="pack"/>'s buried members lie: under open floor beside the graves of their lair, since the graves
	/// themselves are solid, facing away from them. One spot a grave at most, shuffled, reachable, outside the spawn
	/// clearances and apart from every other monster. None for a pack that buries nobody.
	/// </summary>
	private Queue<Transform3D> GraveSites(EncounterPack pack, List<Vector3> spawnPoints)
	{
		if (pack.BuriedScene == null) return new();
		const float gap = .6f; // Half a monster's body and a little air between it and the grave.
		const float spacing = 1.6f;
		var graves = FloorContent.GetChildren().OfType<Room>().Where(room => room.RegionId == pack.LairRoomId)
			.SelectMany(room => room.Graves).Select(grave => (grave.Node, grave.Envelope, Order: _random.Encounters.Randi())).ToArray();
		var sites = new List<Transform3D>();
		foreach (var (grave, envelope, _) in graves.OrderBy(grave => grave.Order))
		{
			var middle = envelope.GetCenter() with { Y = 0 };
			var side = Vector3.Right * (envelope.Size.X * .5f + gap);
			foreach (var beside in new[] { middle with { Z = envelope.End.Z + gap }, middle + side, middle - side })
			{
				var spot = (grave.GlobalTransform * beside) with { Y = 0 };
				if (Floor.RoomIdAt(spot) != pack.LairRoomId || !Floor.IsReachable(spot) || Floor.IsInSpawnClearance(spot)
					|| spawnPoints.Concat(sites.Select(site => site.Origin)).Any(taken => taken.HorizontalDistanceTo(spot) < spacing)) continue;
				sites.Add(new(Basis.LookingAt((spot - grave.GlobalTransform * middle).Horizontal()), spot));
				break;
			}
		}
		// The pack rises together, so it lies around one grave.
		return new(sites.OrderBy(site => site.Origin.HorizontalDistanceTo(sites[0].Origin)));
	}

	/// <summary>
	/// Stands <paramref name="pack"/>'s first member at <paramref name="site"/>, already taken, and the rest around it in
	/// its room; a member without space is dropped. Members the pack buries lie at <paramref name="graves"/> and rise
	/// together; past the last free grave they are dropped, and in a room without any the whole pack stands. Guards without
	/// space for their formation (<see cref="TryPlaceGuards"/>) wait here in disguise all the same.
	/// </summary>
	private void PlacePackMembers(EncounterPack pack, string id, Transform3D site, List<Vector3> spawnPoints, Queue<Transform3D> graves = null)
	{
		var anchor = site.Origin;
		var members = new List<Vector3> { anchor };
		var formation = new List<AmbushComponent>();
		bool anchorTaken = false, hasGraves = graves is { Count: > 0 };
		for (int m = 0; m < pack.Members.Length; m++)
		{
			if (hasGraves && pack.Buries(pack.Members[m]))
			{
				// One standing among the graves would give the others away.
				if (!graves.TryDequeue(out var grave)) continue;
				spawnPoints.Add(grave.Origin);
				AddAmbushSpawnPoint(pack.BuriedScene, $"{id}:{m}", grave, formation);
				continue;
			}
			var point = anchor;
			if (!anchorTaken) anchorTaken = true;
			else
			{
				if (!Floor.TryPlacePackMember(anchor, members, PackRadius, PackSpacing, _random.Encounters, out point))
				{
					GD.PushWarning($"{id}: no room for member {m}; the pack spawns smaller.");
					continue;
				}
				members.Add(point);
				spawnPoints.Add(point);
			}
			// Enemy scenes are loaded lazily by the factory to keep unused variants out of memory.
			var stand = new Transform3D(site.Basis, point);
			if (pack.AmbushScene != null) AddAmbushSpawnPoint(pack.AmbushScene, $"{id}:{m}", stand, formation);
			else if (pack.Members[m] != null) AddEnemySpawnPoint(pack.Members[m], $"{id}:{m}", stand).OrdinaryEnemy = true;
		}
	}

	/// <summary>
	/// Places the gatekeeper's escort (<see cref="MonsterDefinition.Escort"/>) in its room: on a ring just outside the
	/// clearance its fit keeps for the fight, so they guard the edge of the arena instead of crowding the gatekeeper. Those
	/// that live in water lurk in the room's pools (<paramref name="pool"/>), and disguised ones flank the way to the
	/// gatekeeper (<see cref="FlankingPosts"/>). Like the gatekeeper they are outside the floor's pack budget; one without
	/// space is dropped.
	/// </summary>
	private void PlaceGatekeeperEscort(EncounterPlan plan, List<Transform3D> pool, List<Vector3> spawnPoints)
	{
		if (Floor.GatekeeperSpawn is not { } gatekeeper) return;
		float arena = plan.GatekeeperFit.MinimumClearance;
		var site = gatekeeper.GlobalTransform;
		Queue<Transform3D> posts = null;
		var formation = new List<AmbushComponent>();
		foreach (var (e, scene) in EncounterCatalog.EscortOf(plan.Gatekeeper).Index())
		{
			string id = $"{plan.GatekeeperId}:escort:{e}";
			bool lurks = EncounterCatalog.DefinitionOf(scene).Habitat == MonsterHabitat.Water;
			bool disguised = !lurks && scene.RootProperty(EnemyBase.PropertyName.AmbushComponent).VariantType != Variant.Type.Nil;
			if ((lurks ? InPool() : disguised ? AtPost() ?? OnRing() : OnRing()) is not { } spot)
			{
				GD.PushWarning($"{id}: no space for it in the gatekeeper's room; the gatekeeper stands without it.");
				continue;
			}
			spawnPoints.Add(spot.Origin);
			if (disguised) AddAmbushSpawnPoint(scene, id, spot, formation);
			else
			{
				var spawn = AddEnemySpawnPoint(scene, id, spot);
				if (lurks) GiveLurkSites(spawn, pool);
				else Floor.AddGatekeeperCompany(spawn);
			}
		}

		Transform3D? InPool() => TryPickSpawn(pool, bank => bank.Origin, spawnPoints, out var bank) ? bank : null;
		Transform3D? AtPost() => (posts ??= FlankingPosts(site, arena, spawnPoints)).TryDequeue(out var post) ? post : null;
		Transform3D? OnRing() => Floor.TryPlacePackMember(site.Origin, spawnPoints, arena + PackRadius, PackSpacing,
			_random.Encounters, out var point, arena) ? new Transform3D(site.Basis, point) : null;
	}

	/// <summary>
	/// Two posts either side of the ground the gatekeeper at <paramref name="site"/> faces, beyond its
	/// <paramref name="arena"/>, facing the same way and free of <paramref name="taken"/> points: as close together as the
	/// room allows, so a pit in the middle has one on either side. None where the room has no space for a pair.
	/// </summary>
	private Queue<Transform3D> FlankingPosts(Transform3D site, float arena, List<Vector3> taken)
	{
		const float farthest = 18f;
		Floor.RefreshPropTiles();
		Vector3 ahead = -site.Basis.Z, side = site.Basis.X;
		var pairs = new List<(Vector3 Left, Vector3 Right)>();
		bool IsFree(Vector3 point) => Floor.CanStandInRoomOfNow(site.Origin, point) && taken.All(other => other.HorizontalDistanceTo(point) >= PackSpacing);
		for (float width = 4f; width <= 9f && pairs.Count == 0; width += .5f)
		for (float distance = arena + 1; distance <= farthest; distance += 1)
		{
			var middle = site.Origin + ahead * distance;
			var (left, right) = (middle - side * width, middle + side * width);
			if (IsFree(left) && IsFree(right)) pairs.Add((left, right));
		}
		if (pairs.Count == 0) return new();
		var pair = pairs[_random.Encounters.RandiRange(0, pairs.Count - 1)];
		return new([new(site.Basis, pair.Left), new(site.Basis, pair.Right)]);
	}

	/// <summary>Reachable room anchors with space around them before packs claim the floor, by room and by room tag.</summary>
	private (Dictionary<int, List<Vector3>> ByRoom, Dictionary<WorldTag, List<Vector3>> ByTag) LandRoomSites(
		List<Vector3> candidates, List<Vector3> spawnPoints)
	{
		var byRoom = new Dictionary<int, List<Vector3>>();
		var byTag = new Dictionary<WorldTag, List<Vector3>>();
		foreach (var point in candidates)
		{
			int roomId = Floor.RoomIdAt(point);
			if (roomId < 0 || !Floor.IsReachable(point) || Floor.IsBlockedSpawnPoint(point, spawnPoints)) continue;
			if (!byRoom.TryGetValue(roomId, out var anchors)) byRoom.Add(roomId, anchors = []);
			anchors.Add(point);
			foreach (var tag in Floor.Rooms[roomId].Tags)
			{
				if (!byTag.TryGetValue(tag, out var room)) byTag.Add(tag, room = []);
				room.Add(point);
			}
		}
		return (byRoom, byTag);
	}

	/// <summary>
	/// The rooms that may take a resident pack, in room order: tagged rooms with a free anchor (<paramref name="roomAnchors"/>,
	/// which leave out secret rooms and the gatekeeper's).
	/// </summary>
	private List<Lair> Lairs(IReadOnlyDictionary<int, List<Vector3>> roomAnchors) =>
		[.. roomAnchors.Keys.Where(room => Floor.Rooms[room].Tags.Count > 0).Order().Select(room => new Lair(room, Floor.Rooms[room].Tags))];

	/// <summary>Among open room tags, favor the most members' preferences, using their list order to break ties.</summary>
	private bool TryPickPreferredSpawn(MonsterSpawnProfile[] profiles, IReadOnlyDictionary<WorldTag, List<Vector3>> roomSites,
		List<Vector3> spawnPoints, out Vector3 anchor)
	{
		anchor = default;
		if (profiles.Length == 0) return false;

		var bestSites = new List<Vector3>();
		int bestMatches = 0, bestRank = 0;
		float chance = 0;
		foreach (var (tag, sites) in roomSites)
		{
			int matches = 0, rank = 0;
			float roomChance = 0;
			foreach (var profile in profiles)
			{
				int index = profile.PreferenceRank(tag);
				if (index < 0) continue;
				matches++;
				rank += index;
				roomChance = Math.Max(roomChance, profile.PreferredRoomChance);
			}
			if (matches == 0 || matches < bestMatches || (matches == bestMatches && rank > bestRank)) continue;
			var open = sites.Where(point => !Floor.IsBlockedSpawnPoint(point, spawnPoints)).ToArray();
			if (open.Length == 0) continue;
			if (matches > bestMatches || rank < bestRank)
			{
				bestSites.Clear();
				bestMatches = matches;
				bestRank = rank;
				chance = 0;
			}
			bestSites.AddRange(open);
			chance = Math.Max(chance, roomChance);
		}
		if (chance <= 0 || (chance < 1 && _random.Encounters.Randf() >= chance)) return false;
		anchor = bestSites[_random.Encounters.RandiRange(0, bestSites.Count - 1)];
		return true;
	}

	/// <summary>
	/// Where water monsters may lurk, grouped by room: just inside each pool tile beside a bank the arrival reaches,
	/// facing that bank, outside rooms behind secrets and the spawn clearances. A room's water holds at most one lurker.
	/// </summary>
	private List<List<Transform3D>> WaterSites(HashSet<Vector2I> hidden)
	{
		var pools = new List<List<Transform3D>>();
		foreach (var region in Floor.Rooms)
		{
			var sites = Floor.BankSites(region, hidden);
			if (sites.Count > 0) pools.Add(sites);
		}
		pools.AddRange(BasinWaterSites(hidden));
		return pools;
	}

	/// <summary>Lets a lurker that dives come up anywhere along the banks of its own water.</summary>
	private static void GiveLurkSites(SpawnPoint spawn, List<Transform3D> pool)
	{
		Transform3D[] sites = GeneratedFloor.LurkSites(pool);
		spawn.Spawned += node =>
		{
			if (node is EnemyBase { AmbushComponent: { } ambush }) ambush.LurkSites = sites;
		};
	}

	/// <summary>Puts each water pack in a pool of its own, at a bank spot spaced from the packs already placed.</summary>
	private void PlaceWaterPacks(IEnumerable<(EncounterPack Pack, int Index)> packs, List<List<Transform3D>> pools, List<Vector3> spawnPoints)
	{
		var open = pools.ToList();
		foreach (var (pack, p) in packs)
		{
			Transform3D spot = default;
			List<Transform3D> pool = null;
			bool placed = false;
			while (!placed && open.Count > 0)
			{
				pool = open[_random.Encounters.RandiRange(0, open.Count - 1)];
				open.Remove(pool);
				placed = TryPickSpawn(pool, site => site.Origin, spawnPoints, out spot);
			}
			if (!placed)
			{
				GD.PushWarning($"depth:{DungeonDepth}:pack:{p}: no pool left for its water monster.");
				continue;
			}
			spawnPoints.Add(spot.Origin);
			var spawn = AddEnemySpawnPoint(pack.Members[0], $"depth:{DungeonDepth}:pack:{p}:0", spot);
			GiveLurkSites(spawn, pool);
		}
	}

	/// <summary>Spawns a disguised or buried monster that wakes together with the rest of <paramref name="formation"/>.</summary>
	private void AddAmbushSpawnPoint(PackedScene scene, string persistentId, Transform3D transform, List<AmbushComponent> formation) =>
		AddEnemySpawnPoint(scene, persistentId, transform).Spawned += node => ((EnemyBase)node).AmbushComponent.JoinFormation(formation);

	private SpawnPoint AddEnemySpawnPoint(PackedScene scene, string persistentId, Transform3D transform)
	{
		var spawnPoint = new SpawnPoint { SpawnOnStart = true, Scenes = [scene], PersistentId = persistentId };
		AddChild(spawnPoint);
		spawnPoint.GlobalTransform = transform;
		EnemySpawnPoints.Add(spawnPoint);
		return spawnPoint;
	}

	/// <summary>
	/// A random candidate whose <paramref name="position"/> is clear of the spawn clearances and spaced from every spawn
	/// point taken, drawn from the encounter stream until one is; false when none is.
	/// </summary>
	private bool TryPickSpawn<T>(IReadOnlyList<T> candidates, Func<T, Vector3> position, List<Vector3> spawnPoints, out T pick)
	{
		pick = default;
		var remainingCandidates = new List<T>(candidates);
		while (remainingCandidates.Count > 0)
		{
			int index = _random.Encounters.RandiRange(0, remainingCandidates.Count - 1);
			var candidate = remainingCandidates[index];
			remainingCandidates.RemoveAt(index);

			if (Floor.IsBlockedSpawnPoint(position(candidate), spawnPoints))
			{
				continue;
			}

			pick = candidate;
			return true;
		}

		return false;
	}

	public void GenerateMap(bool includeGameplay = true) =>
		GenerateMapAsync(includeGameplay, static () => Task.CompletedTask).GetAwaiter().GetResult();

	/// <summary>Only live travel yields. Editor previews and synchronous callers finish in one pass.</summary>
	internal async Task GenerateMapAsync(bool includeGameplay, Func<Task> renderFrame)
	{
		PrepareFloor();
		for (GenerationAttempt = 0; GenerationAttempt < 8; GenerationAttempt++)
		{
			if (await GenerateMapAttempt(includeGameplay, renderFrame)) return;
			GD.Print($"Required structure, progression, encounter or shop placement does not fit; retrying layout (attempt {GenerationAttempt + 1}/8).");
		}
		throw new InvalidOperationException("No generated layout provides required stairs, structural fit, encounter and shop space after eight attempts.");
	}

	/// <summary>Retries layouts whose required stairs, walls, gatekeeper or keeper placement cannot fit.</summary>
	private async Task<bool> GenerateMapAttempt(bool includeGameplay, Func<Task> renderFrame)
	{
		Reset();

		GD.Print("Generating map...");
		if (CurrentProfile == null || _realmRooms == null || MobFactory == null || Corridors == null
			|| FloorGridMap == null || WallGridMap == null || DecorationGridMap == null)
		{
			// This is especially important to check in the editor
			return true;
		}
		CurrentProfile.ValidateOrThrow();

		// Step 1: Generate random rooms
		FloorPlan plan;
		try { plan = GenerateRooms(); }
		catch (RoomFitException error)
		{
			GD.Print($"Layout attempt {GenerationAttempt + 1}: {error.Message}");
			return false;
		}
		await renderFrame();
		if (plan.Placements.Count == 0) return false;

		// Gameplay needs an arrival and a goal (stairs or World-Anchor). A crowded layout without one must be retried, never delivered as a dead end.
		FindProgressionAnchors();
		if (includeGameplay && (Floor.Arrival == null || Floor.Goal == null)) return false;

		// Step 2: Connect the rooms
		if (!ConnectRooms(plan)) return false;
		DecorateCorridors();
		Floor.FreezeDecorations();
		await renderFrame();

		// Step 2c: Cap permanent void. Exploration is the level's FloorDiscovery, started once the floor is handed off.
		PlaceOcclusion();
		Floor.SolidWalls = Outlines(WallFootprints.Collect(WallGridMap, solidOnly: true));
		// A doorway's frame belongs to its door or stands on its own, so its place is read from the edge it reserves.
		Floor.DoorFrames = [.. Floor.DoorFrames, .. Outlines(_framedEdges.Select(edge =>
		{
			Vector3 size = edge.Horizontal ? new(Room.TileSize, 1, 1) : new(1, 1, Room.TileSize);
			return new Aabb(edge.Center - size / 2, size);
		}))];
		Floor.Partitions = StructuralProps.Where(piece => piece.MeshItem == PartitionItem)
			.SelectMany(piece => CollisionOutlines.FromStaticBodies(piece.Node, piece.Node.GlobalTransform)).Select(solid => solid.Polygon).ToList();
		Floor.InteriorWallSegments = CollectInteriorWallSegments();
		await renderFrame();

		if (!includeGameplay)
		{
			SurfaceFinish?.Apply(FloorContent);
			Floor.Freeze();
			GD.Print("Map preview generated.");
			return true;
		}

		// Step 3.1: Reachability over the finished geometry; everything placed from here on lands on reachable cells.
		BuildWalkability();
		CollectStanding();
		PlaceDocks();
		PlaceIslandProps();
		await renderFrame();

		// Step 3a: Decide special encounters before anything else claims the floor.
		if (!ResolveEncounters()) return false;

		// Step 3b: Place access, the realm's keepers, scheduled fountains, then chests/traps/loose items. Must run before
		// BuildNavigation so keepers, fountains and chests are included as navigation solids, and before
		// GenerateEnemySpawnPoints so enemy-spawn clearance (which already checks the "prop" group) naturally avoids them.
		PlaceAccess();
		var placedPoints = new List<Vector3>(_accessPickupPoints);
		if (!PlaceShops(placedPoints)) return false;
		PlaceLoot(placedPoints);
		await renderFrame();

		// Step 4: The clearance grid monsters navigate on
		BuildNavigation();
		SurfaceFinish?.Apply(FloorContent);
		await renderFrame();

		// Step 5: Create enemy spawn points
		GenerateEnemySpawnPoints();
		Floor.Freeze();

		GD.Print("Map generated.");
		return true;
	}

	private List<Vector2[]> Outlines(IEnumerable<Aabb> boxes) =>
		boxes.Select(box => CollisionOutlines.FromBox(WallGridMap.Transform * box).Polygon).ToList();

	private IEnumerable<(Node3D Node, string MeshItem, Vector3 Run)> StructuralProps =>
		FloorContent.GetChildren().OfType<Room>().SelectMany(room => room.StructuralProps);

	/// <summary>Captures the fixed partitions after rooms have reached their final rotation and position.</summary>
	private List<(Vector2 Start, Vector2 End)> CollectInteriorWallSegments()
	{
		var segments = new List<(Vector2 Start, Vector2 End)>();
		foreach (var box in WallFootprints.Collect(WallGridMap, solidOnly: true, cells: _dividerCells))
		{
			Aabb bounds = WallGridMap.GlobalTransform * box;
			AddSegment(bounds, bounds.Size.X >= bounds.Size.Z);
		}

		foreach (var (node, meshItem, run) in StructuralProps)
		foreach (var solid in CollisionOutlines.FromStaticBodies(node, node.GlobalTransform))
		{
			if (solid.Bottom >= ClearanceGrid.MaximumBlockingHeight || solid.Top <= ClearanceGrid.MinimumBlockingHeight) continue;
			Aabb bounds = solid.Bounds;
			if (meshItem != null && (meshItem.StartsWith("wall_corner") || meshItem.StartsWith("wall_Tsplit") || meshItem == "wall_crossing"))
			{
				var arms = WallFootprints.PieceFootprintPair(bounds, node.GlobalPosition, meshItem);
				if (arms.HasSecond)
				{
					AddSegment(arms.First, horizontal: true);
					AddSegment(arms.Second, horizontal: false);
					continue;
				}
			}
			// Follow the piece's run, not its bounds: a wall stretched shorter than its thickness to fit a jamb, or an
			// arch's square jamb, says nothing about direction by its shape.
			Vector3 axis = node.GlobalBasis * run;
			AddSegment(bounds, Mathf.Abs(axis.X) >= Mathf.Abs(axis.Z));
		}
		return segments;

		void AddSegment(Aabb bounds, bool horizontal)
		{
			Vector3 center = bounds.GetCenter();
			segments.Add(horizontal
				? (new Vector2(bounds.Position.X, center.Z), new Vector2(bounds.End.X, center.Z))
				: (new Vector2(center.X, bounds.Position.Z), new Vector2(center.X, bounds.End.Z)));
		}
	}

	/// <summary>
	/// The plan this floor builds from when <see cref="Profile"/> pins none: the realm's boss profile on a gatekeeper floor
	/// (its boss room is sized for the gatekeeper, and the descent lies behind it), a unique plan the run scheduled here,
	/// or one of the realm's floor plans by weight. Every attempt of a floor picks the same plan.
	/// </summary>
	private FloorProfile FloorPlanFor(EncounterPlan encounter)
	{
		if (encounter?.GatekeeperId != null && CurrentRealm?.BossProfile != null) return CurrentRealm.BossProfile;
		if (OneOffFloors().GetValueOrDefault(DungeonDepth) is { } unique) return unique;
		using var rng = GenerationRandom.Create(Seed, GenerationRandom.Layout, "floor-plan");
		return CurrentRealm?.PickFloorPlan(rng, CurrentPlace.Floor, gauntlet: CurrentGauntlet != null);
	}

	/// <summary>A floor of this run with neither a gatekeeper nor a shop (<see cref="WorldAtlas.IsOrdinaryFloor"/>).</summary>
	private bool IsOrdinaryFloor(uint depth) => Atlas?.IsOrdinaryFloor(depth, MobFactory, RunSeed) ?? true;

	/// <summary>The floors the run gives over to one-off plans.</summary>
	private Dictionary<uint, FloorProfile> OneOffFloors() => UniqueFloorPlan.Schedule(Atlas?.UniqueFloorPlans ?? [], RunSeed, IsOrdinaryFloor);

	/// <summary>Tells whether the run's schedules may use a floor: an ordinary one that no one-off plan takes.</summary>
	private Func<uint, bool> OpenFloors()
	{
		var oneOff = OneOffFloors();
		return depth => IsOrdinaryFloor(depth) && !oneOff.ContainsKey(depth);
	}

	/// <summary>
	/// Floor-wide choices every layout attempt shares: the realm, the special encounters (planned before anything else,
	/// since they decide the floor plan, which sizes the map), the floor's share of its realm's schedule, its gauntlet and
	/// the plan.
	/// </summary>
	private void PrepareFloor()
	{
		var errors = Atlas?.ValidateRunContent() ?? [];
		if (errors.Length > 0) throw new InvalidOperationException(string.Join("\n", errors));
		CurrentPlace = Atlas?.Place(DungeonDepth, RunSeed, StartingGear);
		_encounter = MobFactory?.PlanEncounters(CurrentPlace);
		var realm = CurrentRealm;
		var lookRooms = Rooms?.ForRealm(realm);
		var runRoom = CurrentPlace == null ? null : RunRoomSchedule.Draw(Atlas, Rooms?.Rooms ?? [], RunSeed, OpenFloors()).GetValueOrDefault(DungeonDepth);
		// A den puts its own motif on the floor.
		if (runRoom?.FloorMotif is { } motif) CurrentPlace = CurrentPlace.Carrying(motif);
		// Shop and gatekeeper floors are headlined by their shop's room or gatekeeper, so they draw no headline room.
		CurrentRealmFloor = CurrentPlace == null ? null
			: RealmFloor.Create(CurrentPlace, Rooms?.Rooms ?? [], floor => !IsOrdinaryFloor(Atlas.DepthOf(realm, floor)), runRoom);
		CurrentGauntlet = GauntletSchedule().FirstOrDefault(entry => entry.Depth == DungeonDepth).Room;
		_realmRooms = lookRooms?.ForFloor(CurrentRealmFloor, CurrentGauntlet);
		CurrentProfile = Profile ?? FloorPlanFor(_encounter);
		var size = CurrentProfile?.MapSize is { X: > 0, Y: > 0 } own ? own : new((int)MapWidth, (int)MapDepth);
		using var turnRng = GenerationRandom.Create(Seed, GenerationRandom.Layout, "map-turn");
		FloorSize = CurrentProfile?.Layout?.TurnsMap == true && turnRng.Randf() < .5f ? new(size.Y, size.X) : size;
		if (realm != null && SurfaceFinish != null)
			SurfaceFinish.Wetness = CurrentProfile?.Basin?.DriesFloor == true ? 0f : realm.Wetness;
	}

	private void Reset()
	{
		GD.Print("Resetting map generator...");
		_random = new LevelGenerationContext(Seed, GenerationAttempt);

		ResetAccess();
		_cachedStaticOutlines = null;
		_wallDecor.Clear();
		_standing.Clear();
		_inlayItems.Clear();
		_dividerCells.Clear();
		_framedEdges.Clear();

		// Initialize the map with empty tiles and a walled border
		Map = new MapData(FloorSize.X, FloorSize.Y);
		Map.ResetToBorderedEmpty();
		Floor = new GeneratedFloor(Map, this, DecorationGridMap) { Encounter = _encounter, FloorGrid = FloorGridMap };

		FloorGridMap?.Clear();
		WallGridMap?.Clear();
		DecorationGridMap?.Clear();
		OcclusionGridMap?.Clear();

		if (EnemySpawnPoints != null)
		{
			foreach (var spawnPoint in EnemySpawnPoints)
			{
				RemoveChild(spawnPoint);
				spawnPoint.QueueFree();
			}
		}
		EnemySpawnPoints = new Godot.Collections.Array<SpawnPoint>();

		if (FloorContent != null)
		{
			foreach (var node in FloorContent.GetChildren())
			{
				FloorContent.RemoveChild(node);
				node.QueueFree();
			}
		}

		if (GetNodeOrNull<Node3D>("CorridorProps") is { } corridorProps)
		{
			RemoveChild(corridorProps);
			corridorProps.QueueFree();
		}

		Corridors?.ValidateOrThrow();
	}

	/// <summary>
	/// Debug/tooling query: every connector tile's world position and each open direction
	/// annotated with whether it actually leads to an open passage or is sealed by a
	/// generated wall. All-Godot-native return types so this is callable
	/// from a GDScript preview/verification script even though MapData itself (a plain
	/// C# class) can't marshal across that boundary -- see
	/// .agents/skills/godot-mcp/scripts/render_level_topdown.gd, which renders this
	/// over a top-down screenshot so doorway alignment can be checked visually instead
	/// of by reasoning about coordinates.
	/// </summary>
	public Godot.Collections.Array<Godot.Collections.Dictionary> GetConnectorDebugInfo()
	{
		var result = new Godot.Collections.Array<Godot.Collections.Dictionary>();
		for (int x = 0; x < Map.Width; x++)
		{
			for (int z = 0; z < Map.Height; z++)
			{
				if (!Map.IsConnector(x, z))
				{
					continue;
				}

				var directionsInfo = new Godot.Collections.Array<Godot.Collections.Dictionary>();
				foreach (var direction in Map.GetConnectorDirections(x, z))
				{
					var outside = new Vector2I(x + direction.X, z + direction.Y);
					bool open = Map.IsWithinBounds(outside.X, outside.Y) && !Map.IsWallOrEmpty(outside.X, outside.Y);
					directionsInfo.Add(new Godot.Collections.Dictionary
					{
						{ "direction", new Vector3(direction.X, 0, direction.Y) },
						{ "open", open },
					});
				}

				result.Add(new Godot.Collections.Dictionary
				{
					{ "worldPosition", (Vector3)Map.TileToWorld(x, z) },
					{ "directions", directionsInfo },
				});
			}
		}

		return result;
	}
}