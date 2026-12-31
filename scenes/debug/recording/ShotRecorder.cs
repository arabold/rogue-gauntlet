using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

/// <summary>
/// Stages and films one shot for trailers and clips. A shot is a JSON file: a world, either a generated floor
/// (<c>main.tscn</c> at a run seed and depth) or one room of a realm in the room harness, and a timeline of steps that
/// act through the debug menu's tools and the hero's own input actions, so the hero moves and fights as a player would.
/// Run it windowed under Movie Maker, which renders every frame at a fixed rate however slow the scene:
/// <c>Godot --path . res://scenes/debug/recording/shot_recorder.tscn --write-movie shot.avi --fixed-fps 60 -- --shot=shot.json</c>.
/// The timeline starts once the world has settled; its first frame is printed as <c>SHOT_START</c>, so the loading
/// before it can be trimmed. The run quits when the shot's length has played.
/// </summary>
public partial class ShotRecorder : Node
{
	/// <summary>The gameplay scene a <c>floor</c> shot plays.</summary>
	[Export] public PackedScene FloorScene { get; set; }
	/// <summary>The room harness a <c>room</c> shot plays.</summary>
	[Export] public PackedScene RoomScene { get; set; }
	/// <summary>The open combat arena an <c>arena</c> shot plays.</summary>
	[Export] public PackedScene ArenaScene { get; set; }
	/// <summary>The map harness a <c>map</c> shot plays: whole floors from above, with no hero.</summary>
	[Export] public PackedScene MapScene { get; set; }
	/// <summary>Seconds the world settles once the hero is in it (the loading card fades, the room builds) before the timeline starts.</summary>
	[Export] public double SettleSeconds { get; set; } = 1.5;

	private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip };
	private static readonly StringName MoveLeft = "move_left", MoveRight = "move_right", MoveUp = "move_up", MoveDown = "move_down";
	/// <summary>The skeletons' state machine: the rise they spawn in, the stance it ends in, and its playback.</summary>
	private static readonly StringName RiseState = "Spawn", StandState = "Idle", Playback = "parameters/playback";

	private Shot _shot;
	private Node _world;
	private DebugMenu _menu;
	private double _settled;
	/// <summary>Timeline seconds of video time; negative until the world has settled.</summary>
	private double _clock = -1;
	private int _next;
	/// <summary>The monster scene the camera, walks and <c>hurt</c> look for, set by a <c>target</c> step; empty for any monster.</summary>
	private string _target = "";
	private readonly List<(double Until, StringName Action)> _held = [];
	private (double Until, Vector3 Direction, bool TowardEnemy)? _walk;
	/// <summary>Waypoints of a <c>goto</c> walk and the pace it walks them at.</summary>
	private readonly List<Vector2> _route = [];
	private float _routePace = 1;
	private GameCameraRig _rig;
	/// <summary>The camera's pose once a <c>camera</c> step has taken it over from the rig's plain follow; null before.</summary>
	private CameraPose? _pose;
	private (CameraPose From, CameraPose To, double Start, double Seconds, string Ease, string Focus, float Lift, Vector3 Offset) _move;
	private (double From, double To, double Start, double Seconds)? _timeRamp;

	public override void _Ready()
	{
		// Before the hero's input (CombatPhysics.Input), so a press made here is "just pressed" in this physics frame.
		ProcessPhysicsPriority = CombatPhysics.Input - 40;
		// After the camera rig's follow but before the Phantom Camera host (300) copies the pose to the camera and adds
		// hit shake.
		ProcessPriority = 100;
		// The timeline keeps running if something pauses the game, so a take always ends.
		ProcessMode = ProcessModeEnum.Always;
		GameDebug.InterfaceHidden = true;
		string path = OS.GetCmdlineUserArgs().FirstOrDefault(arg => arg.StartsWith("--shot="))?["--shot=".Length..];
		if (string.IsNullOrEmpty(path) || !File.Exists(path))
		{
			GD.PushError("ShotRecorder needs --shot=<path to a shot JSON file>.");
			GetTree().Quit(1);
			return;
		}
		_shot = JsonSerializer.Deserialize<Shot>(File.ReadAllText(path), Options);
		_shot.Steps = _shot.Steps.OrderBy(step => step.At).ToArray();
		// Door, monster and loot outlines through walls read as stray shapes in footage; a shot may turn them off.
		GameDebug.DoorXrayEnabled = GameDebug.MonsterXrayEnabled = GameDebug.LootXrayEnabled = _shot.Xray;
		GameDebug.WallCutawayEnabled = _shot.Cutaway;
		if (_shot.World == "floor") GameSession.Instance.PrepareUnsavedFloor(_shot.Seed, _shot.Depth);
		// Before the world enters the tree, so its hero is dressed as the class when it spawns.
		if (!string.IsNullOrEmpty(_shot.Class)) GameSession.Instance.UseCharacterClass(_shot.Class);
		if (_shot.World == "room")
		{
			_world = RoomScene.Instantiate();
			AddChild(_world);
			Callable.From(StageRoom).CallDeferred();
		}
		else if (_shot.World is "arena" or "map")
		{
			_world = (_shot.World == "arena" ? ArenaScene : MapScene).Instantiate();
			AddChild(_world);
			// The map harness's own controls are not in the interface group the menu hides.
			if (_shot.World == "map") _world.GetNode<CanvasLayer>("UI").Visible = false;
		}
		else
		{
			_world = FloorScene.Instantiate();
			AddChild(_world);
		}
	}

	/// <summary>Builds the shot's room in the harness, which then puts the hero at its entrance.</summary>
	private void StageRoom()
	{
		var harness = _world.GetNode<RoomGenerationHarness>("Harness");
		int realm = harness.Realms.ToList().FindIndex(candidate => candidate.Id == _shot.Realm);
		if (realm < 0) throw new InvalidDataException($"The room harness has no realm {_shot.Realm}.");
		harness.Seed = (uint)_shot.Seed;
		harness.SelectRealm(realm);
		int room = harness.Recipes.ToList().FindIndex(recipe => recipe?.Id == _shot.Room || recipe?.Id.EndsWith("." + _shot.Room) == true);
		if (room < 0)
		{
			throw new InvalidDataException($"The {_shot.Realm} realm has no room {_shot.Room}; it has "
				+ string.Join(", ", harness.Recipes.Select(recipe => recipe?.Id)));
		}
		harness.SelectRecipe(room);
		if (_shot.Rotation != 0) harness.RotatePreview(_shot.Rotation);
	}

	public override void _PhysicsProcess(double delta)
	{
		// The timeline runs in video time, so slow motion slows the world and not the shot's steps.
		double frame = delta / Math.Max(Engine.TimeScale, 0.01);
		if (_clock < 0)
		{
			_menu ??= _world?.FindChildren("*", "", true, false).OfType<DebugMenu>().FirstOrDefault();
			// The map harness has no hero or debug menu; its floor is built once it is ready.
			if ((_shot.World != "map" && _menu?.Player == null) || (_settled += frame) < SettleSeconds) return;
			_clock = 0;
			// The arena's practice dummy would stand in every shot of it.
			foreach (Node target in _world.FindChildren("*", "", true, false).OfType<CombatPracticeTarget>()) target.QueueFree();
			// The hidden interface takes the world's labels with it; a shot may draw them again.
			if (_shot.Plates && GetViewport().GetCamera3D() is { } camera) camera.CullMask |= VisualHelper.InterfaceRenderLayer;
			GD.Print($"SHOT_START frame={Engine.GetFramesDrawn()}");
		}
		else
		{
			_clock += frame;
		}

		while (_next < _shot.Steps.Length && _shot.Steps[_next].At <= _clock) Run(_shot.Steps[_next++]);
		if (_timeRamp is { } ramp)
		{
			Engine.TimeScale = Mathf.Lerp(ramp.From, ramp.To, Eased("smooth", ramp.Seconds <= 0 ? 1 : (_clock - ramp.Start) / ramp.Seconds));
		}
		for (int index = _held.Count - 1; index >= 0; index--)
		{
			if (_held[index].Until > _clock) continue;
			Input.ActionRelease(_held[index].Action);
			_held.RemoveAt(index);
		}
		if (_menu?.Player != null) Steer();
		if (_clock >= _shot.Length)
		{
			GD.Print($"SHOT_END frame={Engine.GetFramesDrawn()}");
			GetTree().Quit();
		}
	}

	private void Run(Step step)
	{
		Player player = _menu?.Player;
		switch (step.Do)
		{
			// Builds another floor in the map harness: Realm by id, Floor of it from 1, at Seed.
			case "map":
				var map = (MapGenerationHarness)_world;
				if (!string.IsNullOrEmpty(step.Realm)) map.SelectedRealm = map.Generator.Atlas.Realms.ToList().FindIndex(realm => realm.Id == step.Realm);
				map.SelectedFloor = Math.Max(step.Floor, 1);
				map.Seed = step.Seed;
				map.Regenerate();
				break;
			// Hides the hero's model and contact shadow (its light stays), so a monster performs for the camera alone.
			case "hide_hero":
				player.GetNode<Node3D>("Pivot").Visible = !step.On;
				player.GetNode<ContactShadowComponent>("ContactShadow").Enabled = !step.On;
				break;
			// The debug views: navigation (the clearance grid monsters path on), hurtboxes and hit volumes.
			case "debug":
				switch (step.Action)
				{
					case "navigation": _menu.GetTool<LevelTool>().NavigationEnabled = step.On; break;
					case "hurtboxes": _menu.GetTool<CombatDisplayTool>().HurtboxesEnabled = step.On; break;
					case "hit_volumes": _menu.GetTool<CombatDisplayTool>().DebugMeshesEnabled = step.On; break;
					default: GD.PushError($"Unknown debug view '{step.Action}'."); break;
				}
				break;
			case "interface": _menu.GetTool<VisualEffectsTool>().InterfaceHidden = step.On; break;
			case "dark": _menu.GetTool<LevelTool>().SetDark(step.On); break;
			case "ai": _menu.GetTool<MonsterTool>().AIEnabled = step.On; break;
			case "slowmo": _menu.GetTool<CombatDisplayTool>().SlowMotionEnabled = step.On; break;
			case "reveal": _menu.GetTool<LevelTool>().RevealMap(); break;
			case "invulnerable": player.HurtBoxComponent.Invulnerable = step.On; break;
			case "heal": _menu.GetTool<HeroTool>().Reset(); break;
			// Enough mana for any number of casts; the hero's own pool would allow one high-level cast.
			case "mana": player.ManaComponent.SetMana(999, 999); break;
			case "give":
				var items = _menu.GetTool<ItemSpawnTool>();
				var crystal = string.IsNullOrEmpty(step.Crystal) ? null : ResourceLoader.Load<SpellCrystal>(step.Crystal);
				items.Give(items.Create(ResourceLoader.Load<Item>(step.Path), crystal), equip: step.On);
				break;
			case "camera": MoveCamera(step); break;
			// Eases the world's speed to Strength (1 is normal) over Seconds, for slow motion at a spell's impact.
			case "timescale": _timeRamp = (Engine.TimeScale, step.Strength, _clock, step.Seconds); break;
			// Takes Strength of the nearest monster's health, as a fight would, to show what a monster does when hurt.
			case "hurt":
				EnemyBase target = NearestEnemy();
				target?.HealthComponent.TakeDamage(target.HealthComponent.MaxHealth * step.Strength);
				break;
			// Narrows "the nearest monster" to scenes whose path contains Path, such as a boss among its escorts; empty clears it.
			case "target": _target = step.Path; break;
			case "intent": player.InputController.PushIntent(Enum.Parse<PlayerIntent>(step.Action)); break;
			case "spawn":
				var monsters = _menu.GetTool<MonsterTool>();
				monsters.Count = step.Count;
				var known = monsters.Spawned.ToHashSet();
				monsters.Spawn(ResourceLoader.Load<PackedScene>(step.Path), step.Distance > 0 ? step.Distance : null, step.Animate);
				if (step.Animate) break;
				foreach (Node3D monster in monsters.Spawned.Where(monster => !known.Contains(monster))) StartStanding(monster);
				break;
			case "status":
				_menu.GetTool<HeroTool>().SetStatus(ResourceLoader.Load<StatusCondition>(step.Path), step.On);
				break;
			case "kill_all": _menu.GetTool<MonsterTool>().KillAll(); break;
			case "cast": _menu.GetTool<SpellCastTool>().Cast(ResourceLoader.Load<SpellDefinition>(step.Path), step.Level); break;
			case "class_move": // the move at `path` on L, for a hero of `level`
				player.ClassAction.Action = ResourceLoader.Load<ClassAction>(step.Path);
				player.ClassAction.RestoreRecharge(0);
				player.ActionManager.ClassActionSlot.CancelExecution(ActionInterruptReason.EquipChanged);
				player.Stats.SetLevel(step.Level);
				break;
			case "press":
				Input.ActionPress(step.Action, step.Strength);
				_held.Add((_clock + step.Seconds, step.Action));
				break;
			// "inward" walks a harness room's hero in from its entrance.
			case "walk":
				Vector3 heading = step.Path == "inward" ? _world.GetNode<RoomGenerationHarness>("Harness").Inward : Horizontal(step.Vector);
				_walk = (_clock + step.Seconds, heading * step.Strength, step.Path == "enemy");
				break;
			case "face": player.MovementComponent.FaceDirection(Horizontal(step.Vector)); break;
			case "goto": PlanRoute(player, step); break;
			// Opens every discovered, unlocked and unsealed door, so a goto walk can pass; the hero would open them by interacting.
			case "doors":
				foreach (Door door in _world.FindChildren("*", "", true, false).OfType<Door>().Where(door => !door.IsBarred))
					door.IsOpen = true;
				break;
			// Stands the hero before the open way into the gatekeeper's room and walks them in, which starts its entrance.
			case "enter_boss_room":
				RoomRegion arena = _menu.Level.Floor.GatekeeperRoom;
				Door wayIn = arena.Doors.First(door => door != arena.WayOut);
				Vector3 inward = wayIn.GlobalBasis.Z.Horizontal().Normalized();
				wayIn.IsOpen = true;
				player.GlobalPosition = (wayIn.GlobalPosition - inward * 2.5f) with { Y = player.GlobalPosition.Y };
				player.ResetPhysicsInterpolation();
				_walk = (_clock + step.Seconds, inward * step.Strength, false);
				break;
			case "stop": _route.Clear(); _walk = null; break;
			case "teleport": Teleport(player, step); break;
			case "rooms":
				foreach (RoomRegion region in _menu.Level.Floor.Rooms.OrderByDescending(region => region.Tiles.Count))
					GD.Print($"SHOT_ROOMS {region.TypeId} {region.Tiles.Count} tiles slot={region.SlotId}");
				break;
			default: GD.PushError($"Unknown shot step '{step.Do}'."); break;
		}
		GD.Print($"SHOT_STEP t={_clock:0.00} frame={Engine.GetFramesDrawn()} {step.Do} {step.Path}{step.Action}");
	}

	public override void _Process(double delta)
	{
		if (_pose == null || _rig == null) return;

		// The rig has just centred the view on the hero; this poses it for the shot instead.
		var move = _move;
		float eased = Eased(move.Ease, move.Seconds <= 0 ? 1 : (_clock - move.Start) / move.Seconds);
		var pose = new CameraPose(
			Mathf.Lerp(move.From.Size, move.To.Size, eased),
			Mathf.LerpAngle(move.From.Yaw, move.To.Yaw, eased),
			Mathf.Lerp(move.From.Pitch, move.To.Pitch, eased),
			move.From.Focus.Lerp(FocusPoint(move.Focus, move.Lift) + move.Offset, eased));
		_pose = pose;
		Basis basis = new Basis(Vector3.Up, pose.Yaw) * new Basis(Vector3.Right, -pose.Pitch);
		_rig.Camera.Size = pose.Size;
		// A wide view backs the camera off, so the floor nearer to it than the game's distance is not clipped.
		float distance = Mathf.Max(_rig.Profile.Distance, pose.Size * 1.5f);
		_rig.PhantomCamera.GlobalTransform = new Transform3D(basis, pose.Focus + basis.Z * distance);
	}

	/// <summary>
	/// Starts an eased camera move from the current pose to the step's: <see cref="Step.Size"/>, <see cref="Step.Yaw"/> and
	/// <see cref="Step.Pitch"/> where given, looking at <see cref="Step.Focus"/> moved by <see cref="Step.Vector"/>.
	/// </summary>
	private void MoveCamera(Step step)
	{
		_rig ??= _world.FindChildren("*", "", true, false).OfType<GameCameraRig>().First();
		CameraPose current = _pose ?? new CameraPose(_rig.Camera.Size, Mathf.DegToRad(_rig.Profile.YawDegrees),
			Mathf.DegToRad(_rig.Profile.PitchDegrees), FocusPoint("hero", 0));
		var target = new CameraPose(step.Size ?? current.Size, step.Yaw is { } yaw ? Mathf.DegToRad(yaw) : current.Yaw,
			step.Pitch is { } pitch ? Mathf.DegToRad(pitch) : current.Pitch, current.Focus);
		_move = (current, target, _clock, step.Seconds, step.Ease, step.Focus, step.Lift, Horizontal(step.Vector));
		_pose = current;
	}

	/// <summary>The point a camera focus names: <c>hero</c>, the nearest <c>enemy</c>, or the middle <c>between</c> them.</summary>
	private Vector3 FocusPoint(string focus, float lift)
	{
		Vector3 hero = _menu.Player.GlobalPosition;
		Vector3 point = NearestEnemy()?.GlobalPosition is { } enemy && focus != "hero"
			? focus == "between" ? (hero + enemy) / 2 : enemy
			: hero;
		return point + Vector3.Up * lift;
	}

	private static float Eased(string ease, double progress)
	{
		float t = Mathf.Clamp((float)progress, 0, 1);
		return ease switch
		{
			"linear" => t,
			"in" => t * t * t,
			"out" => 1 - Mathf.Pow(1 - t, 3),
			_ => t * t * (3 - 2 * t),
		};
	}

	/// <summary>
	/// Holds the move actions that walk the hero in a world direction, or toward the nearest monster, through the
	/// camera-relative mapping the hero's input uses.
	/// </summary>
	private void Steer()
	{
		Vector2 raw = Vector2.Zero;
		Vector3? routed = NextRouteDirection();
		if ((routed != null || _walk is { } walk && walk.Until > _clock) && GetViewport().GetCamera3D() is { } camera)
		{
			Vector3 direction = routed ?? (_walk.Value.TowardEnemy ? TowardNearestEnemy() : _walk.Value.Direction);
			// The move actions have a 0.5 deadzone that Input.GetVector rescales away: a pace p needs a stick at 0.5 + 0.5p.
			float pace = Mathf.Min(direction.Length(), 1);
			if (pace > 0.01f) direction = direction.Normalized() * (0.5f + 0.5f * pace);
			Vector3 right = camera.GlobalBasis.X with { Y = 0 }, toward = camera.GlobalBasis.Z with { Y = 0 };
			raw = new Vector2(direction.Dot(right.Normalized()), direction.Dot(toward.Normalized()));
		}
		else
		{
			_walk = null;
		}
		Press(MoveRight, raw.X); Press(MoveLeft, -raw.X);
		Press(MoveDown, raw.Y); Press(MoveUp, -raw.Y);
	}

	/// <summary>The pace-scaled direction to the route's next waypoint, dropping waypoints the hero has reached; null without a route.</summary>
	private Vector3? NextRouteDirection()
	{
		Vector3 hero = _menu.Player.GlobalPosition;
		while (_route.Count > 0 && hero.Xz().DistanceTo(_route[0]) < (_route.Count == 1 ? 0.4f : 0.8f)) _route.RemoveAt(0);
		if (_route.Count == 0) return null;
		Vector2 toward = (_route[0] - hero.Xz()).Normalized() * _routePace;
		return new Vector3(toward.X, 0, toward.Y);
	}

	/// <summary>Plans a walk along the floor's navigation to the middle of <see cref="Step.Room"/>, moved by <see cref="Step.Vector"/>; without a room, to <see cref="Step.Vector"/> itself.</summary>
	private void PlanRoute(Player player, Step step)
	{
		_route.Clear();
		_routePace = step.Strength;
		Vector3 goal = Horizontal(step.Vector) + (string.IsNullOrEmpty(step.Room) ? Vector3.Zero : RoomMiddle(step.Room));
		FloorNavigation navigation = player.GetAncestorOrNull<INavigableWorld>()?.NavigationFor(NavigationLayer.Ground);
		// The arrival stairs and props are not traversable cells; start and end on the nearest ones that are.
		Vector3 start = player.GlobalPosition;
		navigation?.TryFindTraversable(start, 0.5f, 4f, out start);
		navigation?.TryFindTraversable(goal, 0.5f, 4f, out goal);
		if (navigation == null || !navigation.TryFindPath(start, goal, 0.5f, _route, 200000))
		{
			GD.PushError($"No route to {step.Room}.");
		}
		GD.Print($"SHOT_ROUTE {step.Room}: {_route.Count} waypoints");
	}

	/// <summary>The middle tile of the largest room, or of the first whose type id or slot contains <paramref name="name"/>.</summary>
	private Vector3 RoomMiddle(string name)
	{
		GeneratedFloor floor = _menu.Level?.Floor ?? throw new InvalidOperationException("Rooms need a generated floor.");
		RoomRegion room = name == "largest" ? floor.Rooms.MaxBy(region => region.Tiles.Count)
			: floor.Rooms.FirstOrDefault(region => region.TypeId.Contains(name) || region.SlotId == name)
			?? throw new InvalidDataException($"The floor has no room '{name}'.");
		Vector2 mean = room.Tiles.Aggregate(Vector2.Zero, (sum, tile) => sum + tile) / room.Tiles.Count;
		Vector2I middle = room.Tiles.MinBy(tile => ((Vector2)tile).DistanceSquaredTo(mean));
		GD.Print($"SHOT_ROOM {room.TypeId} ({room.Tiles.Count} tiles)");
		return floor.Map.TileToWorld(middle.X, middle.Y);
	}

	/// <summary>
	/// Starts a spawned monster standing: skeletons rise out of the ground whenever they are made, which play hides by
	/// spawning them before the hero arrives, while a shot's spawn would show it.
	/// </summary>
	private static void StartStanding(Node3D monster)
	{
		foreach (AnimationTree tree in monster.FindChildren("*", nameof(AnimationTree), true, false).OfType<AnimationTree>())
		{
			if (tree.TreeRoot is AnimationNodeStateMachine machine && machine.HasNode(RiseState) && machine.HasNode(StandState)
				&& tree.Get(Playback).AsGodotObject() is AnimationNodeStateMachinePlayback playback)
			{
				playback.Start(StandState);
			}
		}
	}

	private static void Press(StringName action, float strength)
	{
		if (strength > 0.01f) Input.ActionPress(action, Mathf.Min(strength, 1));
		else Input.ActionRelease(action);
	}

	private Vector3 TowardNearestEnemy() =>
		NearestEnemy() is { } nearest ? ((nearest.GlobalPosition - _menu.Player.GlobalPosition) with { Y = 0 }).Normalized() : Vector3.Zero;

	private EnemyBase NearestEnemy()
	{
		Vector3 hero = _menu.Player.GlobalPosition;
		return GetTree().GetNodesInGroup("enemy").OfType<EnemyBase>().Where(enemy => !enemy.IsDead && enemy.SceneFilePath.Contains(_target))
			.OrderBy(enemy => enemy.GlobalPosition.DistanceSquaredTo(hero)).FirstOrDefault();
	}

	/// <summary>
	/// Puts the hero at a free spot: the middle of the floor's largest room or the first room whose type id contains
	/// <see cref="Step.Room"/>, moved by <see cref="Step.Vector"/>; without a room, at <see cref="Step.Vector"/> itself.
	/// </summary>
	private void Teleport(Player player, Step step)
	{
		Vector3 target = Horizontal(step.Vector);
		if (!string.IsNullOrEmpty(step.Room)) target += RoomMiddle(step.Room);
		Vector3 spot = _menu.DebugWorld.FindFreePositionNear(target with { Y = player.GlobalPosition.Y });
		player.GlobalPosition = spot with { Y = player.GlobalPosition.Y };
		player.ResetPhysicsInterpolation();
	}

	private static Vector3 Horizontal(float[] vector) => vector is { Length: >= 2 } ? new Vector3(vector[0], 0, vector[1]) : Vector3.Zero;

	internal sealed class Shot
	{
		/// <summary><c>floor</c> (a generated floor at <see cref="Seed"/> and <see cref="Depth"/>) or <c>room</c> (<see cref="Room"/> of <see cref="Realm"/>).</summary>
		public string World { get; set; } = "floor";
		public ulong Seed { get; set; } = 1;
		public uint Depth { get; set; } = 1;
		public string Realm { get; set; } = "";
		public string Room { get; set; } = "";
		/// <summary>Quarter turns of a harness room.</summary>
		public int Rotation { get; set; }
		/// <summary>
		/// The hero's class id (<c>barbarian</c>, <c>knight</c>, <c>rogue</c>, <c>mage</c>): its model, stats and starting
		/// gear. Empty, the hero is the player scene's own, the default class's model without its gear.
		/// </summary>
		public string Class { get; set; } = "";
		/// <summary>
		/// Whether the labels drawn in the world show (monster names and health bars, prompts over doors and chests),
		/// which the hidden interface takes with it otherwise: on for a shot that wants a boss's name and health bar.
		/// </summary>
		public bool Plates { get; set; }
		/// <summary>Whether doors, monsters and loot show through walls (<see cref="VisualEffectsTool"/>'s x-rays).</summary>
		public bool Xray { get; set; } = true;
		/// <summary>Whether walls that hide the hero are cut down (<see cref="WallCutaway"/>).</summary>
		public bool Cutaway { get; set; } = true;
		/// <summary>Seconds the timeline plays before the run quits.</summary>
		public double Length { get; set; } = 5;
		public Step[] Steps { get; set; } = [];
	}

	/// <summary>One timeline step; <see cref="Do"/> names it and the other fields are its arguments.</summary>
	internal sealed class Step
	{
		public double At { get; set; }
		public string Do { get; set; } = "";
		public bool On { get; set; } = true;
		/// <summary>Whether a <c>spawn</c> plays its entrance, such as a skeleton's rise out of the ground; off, the monster starts standing.</summary>
		public bool Animate { get; set; }
		/// <summary>The item, spell or monster scene; <c>enemy</c> for a walk toward the nearest monster; part of a monster scene's path for <c>target</c>.</summary>
		public string Path { get; set; } = "";
		public string Action { get; set; } = "";
		public double Seconds { get; set; } = 0.1;
		public float Strength { get; set; } = 1;
		public int Count { get; set; } = 1;
		public int Level { get; set; } = 1;
		/// <summary>Spawn distance in metres; 0 is the monster's preferred distance.</summary>
		public float Distance { get; set; }
		/// <summary>A world direction or position on the floor plane: [x, z].</summary>
		public float[] Vector { get; set; } = [];
		public string Room { get; set; } = "";
		/// <summary>The spell crystal a given wand or staff holds.</summary>
		public string Crystal { get; set; } = "";
		/// <summary>The orthographic camera's size: the metres the screen shows top to bottom; the game's view is 20.</summary>
		public float? Size { get; set; }
		/// <summary>The camera's heading around its focus, in degrees; the game's is 45.</summary>
		public float? Yaw { get; set; }
		/// <summary>How far the camera looks down, in degrees; the game's is 50, lower shows a monster's height.</summary>
		public float? Pitch { get; set; }
		/// <summary>What the camera looks at: <c>hero</c>, the nearest <c>enemy</c>, or the middle <c>between</c> them.</summary>
		public string Focus { get; set; } = "hero";
		/// <summary>Metres the camera's focus rises above the floor, to centre a tall monster.</summary>
		public float Lift { get; set; }
		/// <summary>A <c>map</c> step's realm id, its floor of that realm from 1, and run seed.</summary>
		public string Realm { get; set; } = "";
		public int Floor { get; set; } = 1;
		public uint Seed { get; set; } = 1;
		/// <summary>The curve of a camera move: <c>smooth</c>, <c>linear</c>, <c>in</c> (slow start) or <c>out</c> (slow end).</summary>
		public string Ease { get; set; } = "smooth";
	}

	/// <summary>Where the camera looks from and how much it shows; angles in radians.</summary>
	private readonly record struct CameraPose(float Size, float Yaw, float Pitch, Vector3 Focus);
}