using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// A floor's persistent exploration and its fog surface. It polls the player at 10 Hz and reveals the samples the
/// player can see. Sight crosses a doored connector only while every door on it is open, read live from the doors, so
/// door state is never copied here. Exploration reaches shaders as the <c>fog_*</c> global uniforms
/// (<c>fog_of_war.gdshaderinc</c>), so the fog and the silhouettes drawn above it read one source. The fade clock is
/// pushed only while a reveal is fading in. Gameplay reads exploration through <see cref="ExplorationVisibility"/>.
/// On the same sample grid it publishes the floor's <see cref="WallMask"/> as <c>floor_wall_mask</c>
/// (<c>wall_clip.gdshaderinc</c>): solid walls plus closed doors, so wall-clipped actors' visuals stop at walls.
/// </summary>
[Tool, GlobalClass]
public partial class FloorDiscovery : Node3D
{
	/// <summary>Explored ground was hidden again (<see cref="HeroIsForgetful"/>), so what waits for a reveal once must wait anew.</summary>
	[Signal] public delegate void GroundForgottenEventHandler();

	/// <summary>Omnidirectional exploration reach in world units; independent of lighting and camera zoom.</summary>
	[Export(PropertyHint.Range, "4,64,0.5")] public float SightRadius { get; set; } = 24f;
	/// <summary>How long a newly explored sample takes to fade in. Drives the shader and when this node goes idle.</summary>
	[Export(PropertyHint.Range, "0.01,2,0.01")] public float FadeSeconds { get; set; } = 0.35f;
	/// <summary>How far, in world units, the fog feathers inward from explored edges. Presentation only.</summary>
	[Export(PropertyHint.Range, "0,3,0.05")] public float FeatherWidth { get; set; } = 1f;
	/// <summary>Authored fog surface; each floor gets a private runtime copy. Unset disables the fog surface.</summary>
	[Export] public ShaderMaterial DiscoveryMaterial { get; set; }

	/// <summary>Cuts down the walls that hide the hero. Unset leaves every wall standing.</summary>
	[Export] public WallCutaway Cutaway { get; set; }

	/// <summary>Transparent draw order of the fog surface.</summary>
	public const int FogRenderPriority = 120;
	/// <summary>Draw order for x-rays (doors, chests, monsters, loot) and lock markers, which stay readable over fogged
	/// walls. Their own discovery gates keep them off until their tile (or, for doors, an adjacent tile) is explored, so
	/// drawing above fog leaks nothing.</summary>
	public const int AboveFogRenderPriority = FogRenderPriority + 1;

	private const double PollSeconds = 0.1;
	/// <summary>Pace of the fog closing over forgotten ground; each step uploads the exploration texture.</summary>
	private const double ForgetStepSeconds = 0.05;
	private static readonly StringName ExplorationGlobal = "fog_exploration";
	private static readonly StringName MapOriginGlobal = "fog_map_origin";
	private static readonly StringName MapExtentGlobal = "fog_map_extent";
	private static readonly StringName ElapsedGlobal = "fog_elapsed";
	private static readonly StringName FadeSecondsGlobal = "fog_fade_seconds";
	private static readonly StringName FeatherWidthGlobal = "fog_feather_width";
	private static readonly StringName WallMaskGlobal = "floor_wall_mask";
	private static readonly StringName PlayerGroup = "player";

	private GeneratedFloor _floor;
	private DungeonDiscovery _model;
	private Func<Vector2I, Vector2I, bool> _canSeeAcross;
	private WallMask _walls;
	private ImageTexture _wallTexture;
	private bool _wallsDirty;
	private readonly Dictionary<Vector2I, List<Door>> _doorsByConnector = new();
	private readonly Dictionary<Vector2I, List<Door>> _indicatorDoors = new();
	private readonly HashSet<Door> _indicatorsShown = new();
	private Image _image;
	private ImageTexture _texture;
	private MeshInstance3D _surface;
	private bool _textureDirty;
	private double _clockStart;
	private float _fadeUntil;
	private Player _player;
	private double _untilPoll;
	private Vector3 _lastPosition = Vector3.Inf;
	private float _lastRadius;
	private bool _refresh = true;
	private HashSet<Vector2I> _mappedTiles;
	private bool _forgetful;
	/// <summary>The room the hero is in, its doorways included, or -1 in a corridor.</summary>
	private int _heroRoom = -1;
	/// <summary>Coverage left of samples the fog is closing over again.</summary>
	private readonly Dictionary<int, float> _forgetting = new();
	/// <summary>Reused copy of <see cref="_forgetting"/>, which changes while it is walked: a whole floor is some 25,000 samples.</summary>
	private readonly List<KeyValuePair<int, float>> _closing = [];
	private double _untilForgetStep;

	/// <summary>Seconds since this floor's exploration began, offset so immediate reveals (stored as -1) are always faded in.</summary>
	private float Clock => 1f + (float)(FrameClock.Seconds - _clockStart);

	public override void _Ready()
	{
		SetProcess(false);
		if (Engine.IsEditorHint())
		{
			SetPhysicsProcess(false);
			return;
		}
		this.SubscribeUntilExit(SignalBus.Instance,
			bus => bus.PlayerSpawned += OnPlayerSpawned, bus => bus.PlayerSpawned -= OnPlayerSpawned);
		this.SubscribeUntilExit(SignalBus.Instance,
			bus => bus.DoorOpened += OnDoorChanged, bus => bus.DoorOpened -= OnDoorChanged);
		this.SubscribeUntilExit(SignalBus.Instance,
			bus => bus.DoorClosed += OnDoorChanged, bus => bus.DoorClosed -= OnDoorChanged);
	}

	/// <summary>Leaves no stale fog for silhouettes in scenes without a floor.</summary>
	public override void _ExitTree()
	{
		if (!Engine.IsEditorHint()) RenderingServer.GlobalShaderParameterSet(MapExtentGlobal, Vector2.Zero);
	}

	/// <summary>Drops the previous floor, so nothing reads its exploration while the next one generates.</summary>
	public void Clear()
	{
		RenderingServer.GlobalShaderParameterSet(MapExtentGlobal, Vector2.Zero);
		if (IsInstanceValid(_surface))
		{
			RemoveChild(_surface);
			_surface.QueueFree();
		}
		_surface = null;
		_texture = null;
		_image = null;
		_model = null;
		_floor = null;
		_player = null;
		_mappedTiles = null;
		_forgetful = false;
		_heroRoom = -1;
		_forgetting.Clear();
		_doorsByConnector.Clear();
		_indicatorDoors.Clear();
		_indicatorsShown.Clear();
		_textureDirty = false;
		_walls = null;
		Cutaway?.Clear();
		_wallTexture = null;
		_wallsDirty = false;
		SetProcess(false);
	}

	/// <summary>Starts an unexplored floor. Saved exploration is restored afterwards through <see cref="RestoreSamples"/>.</summary>
	public void Initialize(GeneratedFloor floor)
	{
		Clear();
		_floor = floor;
		_model = new DungeonDiscovery(floor.Map.Width, floor.Map.Height);
		_canSeeAcross = CanSeeAcross;
		foreach (var (door, connector) in floor.Doors)
		{
			if (!_doorsByConnector.TryGetValue(connector, out var doors)) _doorsByConnector[connector] = doors = new();
			doors.Add(door);
			if (!_indicatorDoors.TryGetValue(connector, out var indicators)) _indicatorDoors[connector] = indicators = new();
			indicators.Add(door);
		}
		foreach (var pair in floor.DoorBaselines.Values.Where(pair => pair.Door.Interior != null))
		{
			var tile = floor.Map.WorldToTile(pair.Door.GlobalPosition);
			if (!_indicatorDoors.TryGetValue(tile, out var indicators)) _indicatorDoors[tile] = indicators = new();
			indicators.Add(pair.Door);
		}
		Rect2 bounds = floor.Map.WorldBounds;
		RenderingServer.GlobalShaderParameterSet(MapOriginGlobal, bounds.Position);
		RenderingServer.GlobalShaderParameterSet(MapExtentGlobal, bounds.Size);
		PublishWalls();
		_clockStart = FrameClock.Seconds;
		_fadeUntil = 0;
		_refresh = true;
		_untilPoll = 0;
		_player = GetTree().GetFirstNodeInGroup(PlayerGroup) as Player;
		CreateSurface();
	}

	private void CreateSurface()
	{
		if (DiscoveryMaterial == null)
		{
			GD.PushError($"{Name}: assign a DiscoveryMaterial; the fog surface is disabled.");
			return;
		}
		_image = Image.CreateEmpty(_model.Width, _model.Height, false, Image.Format.Rgf);
		_image.Fill(new Color(0, 0, 0, 0));
		_texture = ImageTexture.CreateFromImage(_image);
		var material = (ShaderMaterial)DiscoveryMaterial.Duplicate();
		material.RenderPriority = FogRenderPriority;
		RenderingServer.GlobalShaderParameterSet(ExplorationGlobal, _texture);
		RenderingServer.GlobalShaderParameterSet(FadeSecondsGlobal, FadeSeconds);
		RenderingServer.GlobalShaderParameterSet(FeatherWidthGlobal, FeatherWidth);
		_surface = new MeshInstance3D
		{
			Name = "DiscoverySurface", Mesh = new QuadMesh { Size = Vector2.One * 2 },
			MaterialOverride = material, ExtraCullMargin = 16384,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, IgnoreOcclusionCulling = true,
		};
		AddChild(_surface);
		SetProcess(true);
	}

	private void OnPlayerSpawned(Player player)
	{
		_player = player;
		_untilPoll = 0;
		_refresh = true;
	}

	private void OnDoorChanged(Node3D door)
	{
		MapRevision++;
		_untilPoll = 0;
		_refresh = true;
		if (_walls == null) return;
		_wallsDirty = true;
		SetProcess(true);
	}

	/// <summary>Uploads the floor's solid walls. Doors join on the next frame, after a save restore has set them.</summary>
	private void PublishWalls()
	{
		_walls = new WallMask(_floor.Map, _floor.SolidWalls);
		_wallTexture = ImageTexture.CreateFromImage(WallImage());
		RenderingServer.GlobalShaderParameterSet(WallMaskGlobal, _wallTexture);
		_wallsDirty = true;
		Cutaway?.Initialize(_floor, _walls);
		SetProcess(true);
	}

	/// <summary>Closed doors, concealed ones included, block like the walls around them, so clipping never singles them out.</summary>
	private void RefreshDoorWalls()
	{
		_wallsDirty = false;
		_walls.SetClosedDoors(_floor.DoorBaselines.Values.Select(pair => pair.Door)
			.Where(door => IsInstanceValid(door) && door.IsInsideTree() && !door.IsOpen && door.Collision?.Shape != null)
			.Select(door => door.LeafOutline(open: false, door.GlobalTransform).Polygon));
		_wallTexture.Update(WallImage());
		Cutaway?.Refresh();
	}

	private Image WallImage() => Image.CreateFromData(_walls.Width, _walls.Height, false, Image.Format.R8, _walls.Data);

	public override void _PhysicsProcess(double delta)
	{
		_untilPoll -= delta;
		if (_untilPoll > 0 || _model == null || !IsInstanceValid(_player) || !_player.IsInsideTree()) return;
		_untilPoll = PollSeconds;
		if (_forgetful != HeroIsForgetful)
		{
			_forgetful = !_forgetful;
			_refresh = true;
		}
		// Only while it lasts: magic mapping ends it and draws the map in one go.
		if (_forgetful) _mappedTiles = null;
		if (!_refresh && _lastRadius == SightRadius && _lastPosition.DistanceSquaredTo(_player.GlobalPosition) < 0.0225f) return;
		_refresh = false;
		_lastPosition = _player.GlobalPosition;
		_lastRadius = SightRadius;
		TrackRoom(_lastPosition);
		RevealFrom(_lastPosition);
		if (_forgetful) ForgetFrom(_lastPosition);
	}

	public override void _Process(double delta)
	{
		if (_wallsDirty) RefreshDoorWalls();
		if (_forgetting.Count > 0) CloseFog(delta);
		if (_textureDirty)
		{
			_texture.Update(_image);
			_textureDirty = false;
		}
		float clock = Clock;
		RenderingServer.GlobalShaderParameterSet(ElapsedGlobal, clock);
		if (clock > _fadeUntil && _forgetting.Count == 0) SetProcess(false);
	}

	public bool IsRevealedAt(Vector3 worldPosition) => _model != null && _model.RevealedTiles.Contains(_floor.Map.WorldToTile(worldPosition));

	/// <summary>Tiles with explored samples on this floor, or null before exploration is initialized.</summary>
	internal IReadOnlySet<Vector2I> RevealedTiles => _model?.RevealedTiles;

	/// <summary>
	/// Whether the hero senses every monster on the floor (<see cref="ActorState.MindVision"/>), so monsters show wherever
	/// they are: their silhouettes through walls and fog, and their marks on the floor map.
	/// </summary>
	public bool HeroSensesMonsters => IsInstanceValid(_player) && _player.BuffController?.HasState(ActorState.MindVision) == true;

	/// <summary>
	/// Whether the hero cannot hold on to where they have been (<see cref="ActorState.Forgetful"/>): there is no map, and
	/// only the room they stand in and what they see stays explored. What was forgotten stays lost afterwards.
	/// </summary>
	public bool HeroIsForgetful => IsInstanceValid(_player) && _player.BuffController?.HasState(ActorState.Forgetful) == true;

	/// <summary>Whether the hero holds this floor's map (<see cref="Map"/>).</summary>
	public bool IsMapped => _mappedTiles != null;

	/// <summary>
	/// The tiles the floor map draws: the explored ones, and once the floor is mapped every tile the hero's passages lead
	/// to. Null before exploration is initialized.
	/// </summary>
	internal IReadOnlySet<Vector2I> MapTiles => _mappedTiles ?? RevealedTiles;

	/// <summary>Whether the floor map draws the tile under <paramref name="worldPosition"/> (<see cref="MapTiles"/>).</summary>
	public bool IsMappedAt(Vector3 worldPosition) => MapTiles?.Contains(_floor.Map.WorldToTile(worldPosition)) == true;

	/// <summary>
	/// Puts the floor's layout on the hero's map (a scroll of magic mapping): every room, corridor, door and stair the
	/// explored passages lead to, through closed and locked doors alike. The world's fog stays, so rooms, their loot and
	/// what waits in them are still found by walking in. An undiscovered secret door stays wall, so what lies only
	/// behind it stays off the map, and hidden plates stay hidden.
	/// </summary>
	public void Map()
	{
		if (_model == null || IsMapped) return;
		_mappedTiles = new HashSet<Vector2I>(_model.RevealedTiles);
		var frontier = new Queue<Vector2I>(_mappedTiles);
		while (frontier.TryDequeue(out var tile))
		{
			foreach (var direction in MapData.CardinalOffsets)
			{
				var next = tile + direction;
				if (!_mappedTiles.Contains(next) && CanCross(tile, next, mapping: true) && _mappedTiles.Add(next)) frontier.Enqueue(next);
			}
		}
	}

	/// <summary>Whether this door borders explored space on a side that can see the threshold.</summary>
	internal bool IsDoorRevealed(Door door) => _indicatorsShown.Contains(door);

	/// <summary>Changes when a connector may have opened or closed or ground was forgotten, invalidating any cached map outline.</summary>
	internal uint MapRevision { get; private set; }

	/// <summary>Whether wall-clipped visuals are cut off at this position: it lies inside a solid wall or a closed door.</summary>
	public bool IsWallAt(Vector3 worldPosition) => _walls?.IsWall(new Vector2(worldPosition.X, worldPosition.Z)) == true;

	/// <summary>Reveals only visible sample centers within reach. Closed door thresholds and sanctioned room edges
	/// are authoritative blockers; furnishing does not block exploration. No RNG or room traversal is involved.</summary>
	public void RevealFrom(Vector3 worldPosition)
	{
		if (_model == null) return;
		MapData map = _floor.Map;
		Vector2I tile = map.WorldToTile(worldPosition);
		if (!map.IsExplorable(tile.X, tile.Y)) return;
		Vector2 origin = map.WorldToTileSpace(worldPosition);
		Present(_model.Reveal(origin, SightRadius / Room.TileSize, _canSeeAcross), false);
	}

	/// <summary>A doorway belongs to no room by itself, so a hero standing in one is still in the room they came from.</summary>
	private void TrackRoom(Vector3 worldPosition)
	{
		Vector2I tile = _floor.Map.WorldToTile(worldPosition);
		int room = _floor.RoomIdAt(tile);
		if (room < 0 && _heroRoom >= 0 && _floor.Rooms[_heroRoom].ConnectorTiles.Contains(tile)) return;
		_heroRoom = room;
	}

	/// <summary>Closes the fog over all explored ground but the hero's room and what they see from here.</summary>
	private void ForgetFrom(Vector3 worldPosition)
	{
		MapData map = _floor.Map;
		Vector2I tile = map.WorldToTile(worldPosition);
		if (!map.IsExplorable(tile.X, tile.Y)) return;
		var keep = _heroRoom < 0 ? new HashSet<Vector2I>() : _floor.Rooms[_heroRoom].Tiles.ToHashSet();
		var forgotten = _model.Forget(map.WorldToTileSpace(worldPosition), SightRadius / Room.TileSize, _canSeeAcross, keep);
		if (forgotten.Count == 0) return;
		MapRevision++;
		var beside = DoorsBeside(_model.RevealedTiles).ToHashSet();
		foreach (var door in _indicatorsShown.Where(door => !beside.Contains(door)).ToList())
		{
			_indicatorsShown.Remove(door);
			if (IsInstanceValid(door)) door.SetIndicatorVisible(false);
		}
		if (_surface != null)
		{
			foreach (int sample in forgotten) _forgetting[sample] = CoverageOf(sample);
			SetProcess(true);
		}
		EmitSignalGroundForgotten();
	}

	/// <summary>How much of a sample shows right now: <c>fog_faded</c> in the shader, so one still fading in closes from there.</summary>
	private float CoverageOf(int sample)
	{
		Color stored = _image.GetPixel(sample % _model.Width, sample / _model.Width);
		return stored.R * Mathf.SmoothStep(0f, FadeSeconds, Clock - stored.G / Mathf.Max(stored.R, 0.00001f));
	}

	/// <summary>Fades forgotten samples out. The texture's own clock only fades ground in, so their coverage is stepped here.</summary>
	private void CloseFog(double delta)
	{
		_untilForgetStep -= delta;
		if (_untilForgetStep > 0) return;
		_untilForgetStep = ForgetStepSeconds;
		float step = (float)(ForgetStepSeconds / FadeSeconds);
		_closing.Clear();
		_closing.AddRange(_forgetting);
		foreach (var (sample, coverage) in _closing)
		{
			float left = Mathf.Max(0f, coverage - step);
			// Green is the discovery time times coverage; -1 counts as long faded in.
			_image.SetPixel(sample % _model.Width, sample / _model.Width, new Color(left, -left, 0, 1));
			if (left > 0f) _forgetting[sample] = left;
			else _forgetting.Remove(sample);
		}
		_textureDirty = true;
	}

	/// <summary>Explicit debug/test reveal of one room, without revealing connected corridors or rooms.</summary>
	public void RevealRoom(int roomId)
	{
		if (_model == null || roomId < 0 || roomId >= _floor.Rooms.Count) return;
		RevealTiles(_floor.Rooms[roomId].Tiles);
	}

	/// <summary>Debug: explores every playable tile, so exploration-gated loot, traps and effects appear with the fog.</summary>
	public void RevealAll()
	{
		if (_model == null) return;
		MapData map = _floor.Map;
		var tiles = new List<Vector2I>();
		for (int x = 0; x < map.Width; x++)
		for (int z = 0; z < map.Height; z++)
			if (map.IsExplorable(x, z)) tiles.Add(new Vector2I(x, z));
		RevealTiles(tiles);
	}

	/// <summary>Explicit full-tile reveal for debug tools and scene acceptance tests; gameplay uses RevealFrom.</summary>
	internal void RevealTiles(IEnumerable<Vector2I> tiles)
	{
		if (_model == null) return;
		var added = new List<int>();
		foreach (var tile in tiles)
		{
			if (!_floor.Map.IsWithinBounds(tile.X, tile.Y)) continue;
			foreach (int sample in _model.TileSamples(tile))
				if (_model.Explore(sample)) added.Add(sample);
		}
		Present(added, true);
	}

	/// <summary>The explored samples a save records, in ascending order.</summary>
	public List<int> CaptureSamples() => _model?.Explored.OrderBy(i => i).ToList() ?? [];

	/// <summary>Restores saved exploration immediately, without a fade. Validates before changing anything.</summary>
	public void RestoreSamples(IReadOnlyList<int> samples)
	{
		if (_model == null) return;
		DungeonDiscovery.ValidateSamples(_floor.Map, samples);
		var added = new List<int>();
		foreach (int sample in samples)
			if (_model.Explore(sample)) added.Add(sample);
		Present(added, true);
	}

	internal bool CanSeeAcross(Vector2I from, Vector2I to) => CanCross(from, to, mapping: false);

	/// <summary>
	/// Whether sight, or with <paramref name="mapping"/> a magic mapping, crosses from one tile to the next. Every closed
	/// door seals its connector's authored outward edge to sight, concealed passages included; a mapping passes every door
	/// but an undiscovered secret one.
	/// </summary>
	private bool CanCross(Vector2I from, Vector2I to, bool mapping)
	{
		MapData map = _floor.Map;
		if (!map.IsExplorable(from.X, from.Y) || !map.IsExplorable(to.X, to.Y)) return false;
		Vector2I direction = to - from;
		if (map.RequiresInteriorWall(from.X, from.Y, direction)) return false;
		return !(IsSealed(from, mapping) && map.IsConnectorOpenToward(from.X, from.Y, direction))
			&& !(IsSealed(to, mapping) && map.IsConnectorOpenToward(to.X, to.Y, -direction));
	}

	/// <summary>A doored connector stays sealed while any of its doors is closed, or for a mapping still undiscovered.</summary>
	private bool IsSealed(Vector2I connector, bool mapping)
	{
		if (!_doorsByConnector.TryGetValue(connector, out var doors)) return false;
		foreach (var door in doors)
		{
			if (IsInstanceValid(door) && (mapping ? !door.IsDiscovered : !door.IsOpen)) return true;
		}
		return false;
	}

	/// <summary>Paints newly explored samples and allows the x-ray indicator of each door next to a newly revealed tile,
	/// so doors still buried in the fog never leak their location.</summary>
	private void Present(List<int> added, bool immediate)
	{
		if (added.Count == 0) return;
		float time = immediate ? -1 : Clock;
		var tiles = new HashSet<Vector2I>();
		foreach (int sample in added)
		{
			_image?.SetPixel(sample % _model.Width, sample / _model.Width, new Color(1, time, 0, 1));
			_forgetting.Remove(sample);
			tiles.Add(_model.TileAt(sample));
		}
		// Ground explored after a mapping, such as behind a secret door found since, joins the map.
		_mappedTiles?.UnionWith(tiles);
		foreach (var door in DoorsBeside(tiles))
			if (_indicatorsShown.Add(door) && IsInstanceValid(door)) door.SetIndicatorVisible(true);
		if (_surface == null) return;
		_textureDirty = true;
		if (!immediate) _fadeUntil = time + FadeSeconds;
		SetProcess(true);
	}

	/// <summary>The doors whose threshold borders one of <paramref name="tiles"/> on a side that can see it.</summary>
	private IEnumerable<Door> DoorsBeside(IEnumerable<Vector2I> tiles)
	{
		foreach (var tile in tiles)
		foreach (var offset in MapData.CardinalOffsets)
		{
			if (_floor.Map.RequiresInteriorWall(tile.X, tile.Y, offset) || !_indicatorDoors.TryGetValue(tile + offset, out var doors)) continue;
			foreach (var door in doors) yield return door;
		}
	}
}