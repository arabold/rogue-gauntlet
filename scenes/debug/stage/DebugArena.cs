using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The root of a harness arena: a flat floor outside any generated level that the debug tools act in. Monster navigation
/// is a clearance grid over <see cref="Bounds"/> built from the arena's static collision, rebuilt when an optional
/// <see cref="Stage"/> changes its arrangement or a harness changes its <see cref="Structure"/>. It looks
/// like a floor at <see cref="Depth"/>: the game's <see cref="WorldLighting"/>, surfaces and air, tuned by that floor's
/// realm (<see cref="Dress"/>).
/// </summary>
public partial class DebugArena : Node3D, IDebugWorld
{
	/// <summary>How far a free standing spot is searched for around a requested position.</summary>
	private const float FreeSearchRadius = 6f;
	/// <summary>Room a standing spot needs: the player's capsule radius.</summary>
	private const float StandingRadius = .5f;

	/// <summary>Tuning for monster navigation. Unassigned, spawned monsters cannot navigate and hold still.</summary>
	[Export] public NavigationProfile NavigationProfile { get; set; }

	/// <summary>The walkable floor in world XZ: navigation covers it, solid collision inside it blocks.</summary>
	[Export] public Rect2 Bounds { get; set; } = new(-20, -20, 40, 40);

	/// <summary>Optional stage whose arrangements toggle walls and water; navigation follows each change.</summary>
	[Export] public DebugStage Stage { get; set; }

	/// <summary>
	/// Optional node holding staged structure, such as the room harness's room, whose collision blocks navigation. A
	/// harness that changes it calls <see cref="RebuildNavigation"/>.
	/// </summary>
	[Export] public Node3D Structure { get; set; }

	/// <summary>
	/// Optional tile map and origin for staged room harnesses: when set, <see cref="RebuildNavigation"/> uses the same
	/// <see cref="ClearanceGrid.BuildFromMap"/> pipeline as generated dungeon floors (chasms, shore headlands, flyers,
	/// void borders and door gates). Null keeps the open flat <see cref="Bounds"/> floor used by the combat arena.
	/// </summary>
	public (MapData Map, Vector3 Origin)? MapLayout { get; set; }

	/// <summary>The rooms staged on <see cref="MapLayout"/>, so the realm's room-bound marks find theirs. Null on the open floor.</summary>
	public GeneratedFloor StagedFloor { get; set; }

	/// <summary>The staged rooms, or the <see cref="Stage"/>'s floor while its arrangement has a pool.</summary>
	public GeneratedFloor Floor => StagedFloor ?? Stage?.PoolFloor;

	/// <summary>The arena's illumination, the game's own, so the arena looks and darkens like a dungeon floor.</summary>
	[Export] public WorldLighting Lighting { get; set; }

	/// <summary>Draws the arena's stone, wood and metal with the game's surfaces, as damp as the realm.</summary>
	[Export] public DungeonSurfaceFinish SurfaceFinish { get; set; }

	/// <summary>The realm's haze, dust and drips over the arena's floor.</summary>
	[Export] public DungeonAtmosphere Atmosphere { get; set; }

	/// <summary>The floor of <see cref="Atlas"/> the arena stands for: spawned equipment rolls at it and
	/// <see cref="Dress"/> takes its realm's look.</summary>
	[Export] public uint Depth { get; set; } = 1;

	/// <summary>The world spawned equipment rolls in; without one, the debug spawner leaves equipment unrolled.</summary>
	[Export] public WorldAtlas Atlas { get; set; }

	/// <summary>The floor at <see cref="Depth"/> in this arena's run.</summary>
	public FloorPlace Place => Atlas?.Place(Depth, RunSeed);

	/// <summary>Seeds spawned monsters' combat streams; a harness sets it from its own seed so runs replay.</summary>
	[Export] public ulong RunSeed { get; set; } = RunState.DefaultSeed;

	/// <summary>Raised after <see cref="RebuildNavigation"/> replaces the navigation grids.</summary>
	public event System.Action NavigationRebuilt;

	private readonly Dictionary<NavigationLayer, FloorNavigation> _navigation = [];

	public FloorNavigation NavigationFor(NavigationLayer layer) => _navigation.GetValueOrDefault(layer);

	private FloorNavigation Ground => NavigationFor(NavigationLayer.Ground);

	public override void _Ready()
	{
		if (NavigationProfile == null)
		{
			GD.PushError($"{Name}: assign a NavigationProfile; spawned monsters cannot navigate.");
		}
		if (Stage != null)
		{
			Stage.ArrangementChanged += RebuildNavigation;
		}
		RebuildNavigation();
		// A harness that stages its own map dresses the arena with it.
		if (MapLayout == null) Dress();
	}

	/// <summary>
	/// Gives the arena its realm's fill light, wetness and air, as a generated floor takes them. A harness that changes
	/// <see cref="Depth"/> or the <see cref="StagedFloor"/> calls it again.
	/// </summary>
	public void Dress()
	{
		Realm realm = Place?.Realm;
		Lighting?.ApplyRealm(realm);
		if (SurfaceFinish != null && realm != null) SurfaceFinish.Wetness = realm.Wetness;
		if (StagedFloor != null) Atmosphere?.Initialize(StagedFloor, realm?.Atmosphere, RunSeed);
		else Atmosphere?.Initialize(Stage?.Floor?.CreateMap(), realm?.Atmosphere, RunSeed);
	}

	/// <summary>Adds <paramref name="node"/> as a direct child, positioned before it enters the tree as spawn points do.</summary>
	public void AddWorldNode(Node3D node, Vector3 globalPosition)
	{
		node.Position = ToLocal(globalPosition);
		AddChild(node);
		node.ResetPhysicsInterpolation();
	}

	/// <summary>The origin when free, else the nearest traversable spot within <see cref="FreeSearchRadius"/>; false when <paramref name="accept"/> refuses it.</summary>
	public bool TryFindFreePositionNear(Vector3 origin, System.Func<Vector3, bool> accept, out Vector3 spot)
	{
		spot = origin;
		if (!IsFree(origin) && !Ground.TryFindTraversable(origin, StandingRadius, FreeSearchRadius, out spot)) return false;
		return accept?.Invoke(spot) != false;
	}

	public Vector3 FindDropLanding(Vector3 source, Vector3 direction, float distance)
	{
		if (!direction.TryNormalizeHorizontal(out Vector3 heading))
		{
			return source;
		}
		Vector3 landing = source + heading * distance;
		return IsFree(landing) ? landing : source;
	}

	/// <summary>
	/// Builds ground, air and phasing navigation from the arena's static bodies, stage walls and structure.
	/// </summary>
	public void RebuildNavigation()
	{
		if (NavigationProfile == null)
		{
			return;
		}

		// Only the floor, the boundaries, the stage and the structure are solid: actors, the HUD and spawns never are.
		var solids = GetChildren().OfType<Node3D>().Where(child => child is StaticBody3D || child == Stage || child == Structure).ToList();
		IEnumerable<SolidOutline> Outlines(uint layers) =>
			solids.SelectMany(solid => CollisionOutlines.FromStaticBodies(solid, solid.GlobalTransform, layers, ignoreSecretDisguises: true));
		const uint walking = CollisionOutlines.WalkingTerrainLayer;
		ClearanceGrid ground, air, phasing;
		var gates = solids.SelectMany(root => root.FindChildren("*", "", true, false).Prepend(root).OfType<Door>())
			.Where(door => !door.IsQueuedForDeletion()).ToArray();
		var gateOutlines = gates.Select(door => door.NavigationFootprint(door.GlobalTransform));
		if (MapLayout is { } layout)
		{
			(ground, air, phasing) = ClearanceGrid.BuildFromMap(
				layout.Map, Bounds,
				(x, z) => layout.Origin + new Vector3(x * Room.TileSize, 0, z * Room.TileSize),
				Outlines(CollisionOutlines.BlockingLayers & ~walking), Outlines(walking), gateOutlines);
		}
		else
		{
			var shared = new ClearanceGrid(Bounds);
			shared.AddFloor(Bounds);
			foreach (var footprint in gateOutlines) shared.AddGate(footprint);
			(ground, air, phasing) = ClearanceGrid.BuildLayers(shared,
				Outlines(CollisionOutlines.BlockingLayers & ~walking), [], [], Outlines(walking), Bounds.Encloses);
		}
		_navigation[NavigationLayer.Ground] = new FloorNavigation(ground, NavigationProfile, gates);
		_navigation[NavigationLayer.Air] = new FloorNavigation(air, NavigationProfile, gates);
		_navigation[NavigationLayer.Phasing] = new FloorNavigation(phasing, NavigationProfile, gates, NavigationLayer.Phasing);
		NavigationRebuilt?.Invoke();
	}

	/// <summary>Whether a body can stand at <paramref name="point"/>; anywhere when the arena has no navigation.</summary>
	private bool IsFree(Vector3 point) => Ground == null || Ground.IsTraversable(point, StandingRadius);
}
