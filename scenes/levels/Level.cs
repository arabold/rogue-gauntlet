using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

[Tool]
public partial class Level : Node, IDebugWorld
{
	/// <summary>
	/// Generates a floor in <c>_Ready</c>. Off by default: the game, harnesses and tests configure the run and depth first
	/// and call <see cref="Generate"/> themselves, so an automatic floor would only be thrown away.
	/// </summary>
	[Export] public bool AutoGenerateOnReady { get; set; }

	[Export] public MapGenerator MapGenerator { get; set; }
	/// <summary>The floor's illumination and darkness; unassigned, the floor's lights stay as authored.</summary>
	[Export] public WorldLighting Lighting { get; set; }
	/// <summary>Optional realm air, rebuilt after discovery is ready and cleared before regeneration.</summary>
	[Export] public DungeonAtmosphere Atmosphere { get; set; }
	/// <summary>Optional shared draft for opted-in props; bound after generated visuals reach their final transforms.</summary>
	[Export] public Airflow Airflow { get; set; }
	/// <summary>The floor could not be generated or its saved deltas could not be restored; the session decides what follows.</summary>
	[Signal] public delegate void GenerationFailedEventHandler(string reason);

	/// <summary>Required to generate a playable floor: it records and replays this floor's item deltas.</summary>
	[Export] public LevelItemPersistence ItemPersistence { get; set; }
	/// <summary>The floor's exploration and fog. Unassigned, fog is disabled and everything shows.</summary>
	[Export] public FloorDiscovery Discovery { get; set; }
	/// <summary>Tuning for monster navigation. Unassigned, monsters cannot navigate and hold still.</summary>
	[Export] public NavigationProfile NavigationProfile { get; set; }
	/// <summary>
	/// How monsters' threat levels become the experience they pay and what they cost the floor's encounter budget; the
	/// level is its only owner. Unassigned, monsters pay no experience and a realm floor cannot be generated.
	/// </summary>
	[Export] public ThreatProfile ThreatProfile { get; set; }
	/// <summary>How many more living monsters the threat profile lets a nest add to this floor.</summary>
	public int FreeMonsterPlaces => ThreatProfile == null ? int.MaxValue : Mathf.Max(0, ThreatProfile.MaximumAliveMonsters
		- GetTree().GetNodesInGroup(CombatAllegiance.EnemyGroup).OfType<EnemyBase>()
			.Count(enemy => EnemyBase.IsAlive(enemy) && IsAncestorOf(enemy)));
	/// <summary>How a gatekeeper enters once its room is sealed.</summary>
	[Export] public PackedScene GatekeeperEntranceScene { get; set; }
	/// <summary>How a dead gatekeeper's way out opens.</summary>
	[Export] public PackedScene WayOutOpeningScene { get; set; }
	// Monster navigation on the generated floor per layer; empty until generation succeeds or without a profile.
	private readonly Dictionary<NavigationLayer, FloorNavigation> _navigation = [];
	private Node _runtimeWorldRoot;
	public RealmEncounterController Encounters { get; private set; }

	public event System.Action NavigationRebuilt;

	public FloorNavigation NavigationFor(NavigationLayer layer) => _navigation.GetValueOrDefault(layer);

	public void AddWorldNode(Node node)
	{
		// Runtime spawns live under one root so regeneration can clear them without
		// touching authored children such as MapGenerator, cameras, or UI hooks.
		_runtimeWorldRoot ??= GetOrCreateRuntimeWorldRoot();
		_runtimeWorldRoot.AddChild(node);
	}

	/// <summary>Adds an actor already at <paramref name="globalPosition"/>: the runtime root is a plain node, so its children's positions are global.</summary>
	public void AddWorldNode(Node3D node, Vector3 globalPosition)
	{
		node.Position = globalPosition;
		AddWorldNode(node);
		node.ResetPhysicsInterpolation();
	}

	public override void _Ready()
	{
		if (MapGenerator == null)
		{
			GD.PushError($"{Name}: assign the level's MapGenerator.");
			return;
		}
		if (Engine.IsEditorHint())
		{
			return;
		}

		if (Discovery == null)
		{
			GD.PushError($"{Name}: assign the level's FloorDiscovery; fog is disabled.");
		}
		if (NavigationProfile == null)
		{
			GD.PushError($"{Name}: assign the level's NavigationProfile; monsters cannot navigate.");
		}
		Run ??= new RunState(RunState.DefaultSeed);

		_runtimeWorldRoot = GetOrCreateRuntimeWorldRoot();
		if (AutoGenerateOnReady)
		{
			Generate();
		}
	}

	/// <summary>
	/// Sets up the next generation: the run this floor belongs to, its depth, and the saved deltas to replay onto it.
	/// The level seed derives from the run seed and depth. Nothing under <see cref="Generate"/> reads the session.
	/// </summary>
	public void ConfigureGeneration(RunState run, uint depth, LevelItemDeltaSaveData savedItems, RevealedLevelSaveData savedExploration, FloorProfile profileOverride = null)
	{
		Run = run;
		MapGenerator.RunSeed = run.RunSeed;
		MapGenerator.StartingGear = run.StartingGear;
		MapGenerator.Seed = RunState.GetLevelSeed(run.RunSeed, depth);
		MapGenerator.DungeonDepth = depth;
		MapGenerator.Profile = profileOverride;
		_savedItems = savedItems;
		_savedExploration = savedExploration;
	}

	/// <summary>The run this floor belongs to. A level never configured (previews, harnesses, tests) plays the default run.</summary>
	public RunState Run { get; private set; }
	private LevelItemDeltaSaveData _savedItems;
	private RevealedLevelSaveData _savedExploration;

	/// <summary>This floor's level seed. The generator export is its single store: configured here, or authored for previews and tests.</summary>
	public ulong Seed => MapGenerator.Seed;
	public uint Depth => MapGenerator.DungeonDepth;
	/// <summary>Where this floor lies in the world, which decides what its loot may hold; null before generation prepares it.</summary>
	public FloorPlace Place => MapGenerator.CurrentPlace;
	/// <summary>The generated floor gameplay queries; null until generation succeeds.</summary>
	public GeneratedFloor Floor { get; private set; }

	ulong IDebugWorld.RunSeed => Run?.RunSeed ?? RunState.DefaultSeed;

	bool IDebugWorld.TryFindFreePositionNear(Vector3 origin, System.Func<Vector3, bool> accept, out Vector3 spot)
	{
		if (Floor != null) return Floor.TryFindFreePositionNear(origin, accept, out spot);
		spot = origin;
		return accept?.Invoke(origin) != false;
	}

	Vector3 IDebugWorld.FindDropLanding(Vector3 source, Vector3 direction, float distance) =>
		Floor?.FindDropLanding(source, direction, distance) ?? source;

	/// <summary>Recreates a reward stream without advancing generation or gameplay RNGs.</summary>
	public RandomNumberGenerator CreateSourceLootRng(string sourceId) => MapGenerator.CreateSourceLootRng(sourceId);

	/// <summary>True while an item operation is mid-commit; capturing then would record a half-applied floor.</summary>
	public bool IsCommittingFloorChanges => ItemPersistence?.IsCommitting == true;

	/// <summary>This floor's deviations from its seeded baseline; the inverse of <see cref="RestoreFloorDeltas"/>.</summary>
	public (LevelItemDeltaSaveData Items, RevealedLevelSaveData Exploration) CaptureFloorDeltas() =>
		(ItemPersistence.Capture(), CaptureExploration());

	/// <summary>This floor's door, plate and exploration deviations from its seeded baseline; the inverse of <see cref="RestoreExploration"/>.</summary>
	public RevealedLevelSaveData CaptureExploration()
	{
		if (Floor == null) throw new System.InvalidOperationException("No generated floor to capture.");
		return new RevealedLevelSaveData
		{
			DungeonDepth = Depth,
			Doors = Floor.DoorBaselines.Values.Where(pair => IsInstanceValid(pair.Door))
				.Select(pair => (Current: pair.Door.CaptureAccess(), pair.Baseline))
				.Where(pair => pair.Current.IsDiscovered != pair.Baseline.IsDiscovered || pair.Current.IsLocked != pair.Baseline.IsLocked
					|| pair.Current.IsOpen != pair.Baseline.IsOpen)
				.Select(pair => pair.Current).ToList(),
			ExploredSamples = Discovery?.CaptureSamples() ?? [],
			Mapped = Discovery?.IsMapped == true,
			DiscoveredPlateIds = Floor.Plates.Where(plate => IsInstanceValid(plate) && plate.IsDiscovered).Select(plate => plate.PersistentId)
				.OrderBy(id => id, System.StringComparer.Ordinal).ToList(),
		};
	}

	/// <summary>Replays saved exploration onto the freshly generated floor. Validates everything before changing anything;
	/// door seals follow the restored doors on their own.</summary>
	public void RestoreExploration(RevealedLevelSaveData saved)
	{
		if (saved == null) return;
		if (saved.DungeonDepth != Depth) throw new System.InvalidOperationException("Wrong exploration floor.");
		var plates = Floor.Plates.Where(IsInstanceValid).ToDictionary(plate => plate.PersistentId);
		if (saved.DiscoveredPlateIds.Distinct().Count() != saved.DiscoveredPlateIds.Count || saved.DiscoveredPlateIds.Any(id => !plates.ContainsKey(id)))
			throw new System.InvalidOperationException("Unknown or duplicate saved plate discovery.");
		var ids = new HashSet<string>();
		foreach (var state in saved.Doors)
		{
			state.Validate();
			if (!ids.Add(state.ConnectionId) || !Floor.DoorBaselines.TryGetValue(state.ConnectionId, out var pair) || !IsInstanceValid(pair.Door)
				|| state.IsLocked && pair.Door.Lock?.Definition == null || !state.IsDiscovered && pair.Door.Secret?.IsSecret != true)
				throw new System.InvalidOperationException("Unknown, duplicate or incompatible saved door.");
		}
		// Validated against the floor even without a discovery node, so a bad record never survives a save round trip.
		DungeonDiscovery.ValidateSamples(Floor.Map, saved.ExploredSamples);
		foreach (var state in saved.Doors) Floor.DoorBaselines[state.ConnectionId].Door.RestoreAccess(state);
		foreach (var id in saved.DiscoveredPlateIds) plates[id].RestoreDiscovered(true);
		Discovery?.RestoreSamples(saved.ExploredSamples);
		if (saved.Mapped) Discovery?.Map();
	}

	/// <summary>Replays the session's saved deltas for this depth onto the freshly generated baseline.</summary>
	private void RestoreFloorDeltas()
	{
		ItemPersistence.RecordInitialBaseline();
		ItemPersistence.Apply(_savedItems);
		RestoreExploration(_savedExploration);
	}

	public void Generate() => GenerateAsync(static () => Task.CompletedTask).GetAwaiter().GetResult();

	/// <summary>Keep floor mutations on the main thread, with optional frame boundaries while covered.</summary>
	internal async Task GenerateAsync(System.Func<Task> renderFrame)
	{
		if (ItemPersistence == null)
		{
			GD.PushError($"{Name}: assign ItemPersistence before generating a playable floor.");
			return;
		}

		GD.Print("Initializing level...");
		// Clear previous runtime spawns before rebuilding the map. This matters if a
		// level is regenerated in place rather than replaced by a full scene reload.
		ClearWorldNodes();
		Floor = null;
		_navigation.Clear();
		Atmosphere?.Clear();
		Discovery?.Clear();
		// The previous floor was just freed, and generation reloads many of its resources by path.
		ResourceCacheGuard.Settle();
		try
		{
			await renderFrame();
			await MapGenerator.GenerateMapAsync(true, renderFrame);
			await renderFrame();
		}
		catch (System.InvalidOperationException error)
		{
			GD.PushError($"Cannot generate playable floor: {error.Message}");
			EmitSignal(SignalName.GenerationFailed, error.Message);
			return;
		}
		Floor = MapGenerator.Floor;
		Airflow?.Bind(MapGenerator);
		if (NavigationProfile != null)
			foreach (var layer in System.Enum.GetValues<NavigationLayer>())
				if (Floor.ClearanceFor(layer) != null) _navigation[layer] = new FloorNavigation(Floor, NavigationProfile, layer);
		NavigationRebuilt?.Invoke();
		Discovery?.Initialize(Floor);
		ItemPersistence.Initialize(this);
		// Shelves are seeded content, like untouched loot; the run's cleared entities say which offers are sold.
		foreach (ShopComponent shop in Floor.Shops) shop.Stock();
		try
		{
			RestoreFloorDeltas();
		}
		catch (System.Exception error)
		{
			GD.PushError($"Cannot restore floor items: {error.Message}");
			EmitSignal(SignalName.GenerationFailed, error.Message);
			return;
		}

		// Lives under RuntimeWorld so it is cleared and rebuilt with each generation.
		// Exploration polls the player independently of room-entry notifications.
		var roomManager = new RoomManager { Name = "RoomManager" };
		AddWorldNode(roomManager);
		roomManager.Initialize(Floor);

		Encounters = null;
		if (Floor.Encounter != null)
		{
			Encounters = new RealmEncounterController { Name = "Encounters" };
			AddWorldNode(Encounters);
			Encounters.Initialize(this, Floor.Encounter);
		}

		Lighting?.ApplyRealm(MapGenerator.CurrentRealm);
		Atmosphere?.Initialize(Floor, MapGenerator.CurrentAtmosphere, Seed);
		GD.Print("Level is ready");
		SignalBus.EmitLevelLoaded(this);
	}

	private Node GetOrCreateRuntimeWorldRoot()
	{
		Node root = GetNodeOrNull("RuntimeWorld");
		if (root != null)
		{
			return root;
		}

		// Create this at runtime only; the Level script is a tool script and should not
		// mutate the authored scene just because it was opened in the editor.
		root = new Node { Name = "RuntimeWorld" };
		AddChild(root);
		return root;
	}

	private void ClearWorldNodes()
	{
		_runtimeWorldRoot ??= GetOrCreateRuntimeWorldRoot();
		foreach (Node node in _runtimeWorldRoot.GetChildren())
		{
			// Detach first so group queries and signal listeners stop seeing stale nodes
			// immediately, even though QueueFree runs at the end of the frame.
			_runtimeWorldRoot.RemoveChild(node);
			node.QueueFree();
		}
	}
}