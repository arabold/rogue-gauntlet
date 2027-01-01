namespace RogueGauntlet.Tests;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Real monsters on real generated floors: chasers reach targets in other rooms through doorways and around furniture,
/// a closed door ends a walker's chase but not a ghost's, and a fleeing monster gets away. Runs headless because
/// navigation is computed on the clearance grid, which needs no baked navigation mesh.
/// </summary>
[TestSuite, RequireGodotRuntime]
public class MonsterChaseTest
{
	private const float MeleeReach = 3.2f;
	private const int Copies = 2;
	private const string GhostScene = "res://scenes/enemies/undead/ghost.tscn";
	private const string WalkerScene = "res://scenes/enemies/skeleton/skeleton_minion.tscn";
	private static readonly Rect2 DoorwayBounds = new(-.5f, -6, 1, 12);
	private static readonly string[] Chasers =
	[
		"res://scenes/enemies/rat/rat.tscn",
		WalkerScene,
		"res://scenes/enemies/skeleton/skeleton_warrior.tscn",
	];

	[TestCase(23ul, 1u)]
	[TestCase(7ul, 5u)]
	[TestCase(11ul, 8u)]
	public async Task ChasersReachTargetsInOtherRooms(ulong seed, uint depth)
	{
		var (runner, level) = await TestFactories.GenerateLevel(seed, depth);
		using var scope = runner;
		foreach (var door in level.Floor.NavigationGates) door.IsOpen = true;
		var rng = new RandomNumberGenerator { Seed = seed * 7919 + depth };
		var chases = new List<(EnemyBase Monster, Node3D Target, string Label)>();
		foreach (string path in Chasers)
		{
			var scene = TestFactories.Load<PackedScene>(path);
			for (int copy = 0; copy < Copies; copy++)
			for (int attempt = 0; attempt < 10; attempt++)
			{
				// Rooms behind locked or secret doors stay sealed; re-roll a spawn there.
				var monster = Spawn(level, scene, rng);
				if (monster == null) break;
				var goal = PickTarget(level, monster, rng);
				if (goal == null) { monster.Free(); continue; }
				chases.Add((monster, AddMarker(level, goal.Value), $"{path.GetFile()} from {Flat(monster.GlobalPosition)} to {Flat(goal.Value)}"));
				break;
			}
		}
		AssertInt(chases.Count).IsEqual(Chasers.Length * Copies);
		await Settle(runner);
		foreach (var (monster, target, _) in chases)
		{
			monster.EnemyBehaviorComponent.SetTarget(target);
			monster.EnemyBehaviorComponent.SetBehavior(EnemyBehaviorState.Chasing);
		}

		// Arrival latches: a rat bites and then backs off, which still counts as having reached its target.
		var arrived = new HashSet<EnemyBase>();
		for (int frame = 0; frame < 1600 && arrived.Count < chases.Count; frame++)
		{
			await TestFactories.AwaitPhysicsFrames(runner, 1);
			foreach (var (monster, target, _) in chases)
				if (Arrived(monster, target)) arrived.Add(monster);
		}

		var missed = chases.Where(chase => !arrived.Contains(chase.Monster))
			.Select(chase => $"{chase.Label}: stopped at {Flat(chase.Monster.GlobalPosition)}, {chase.Monster.EnemyBehaviorComponent.CurrentBehavior}").ToArray();
		AssertArray(missed).OverrideFailureMessage($"Did not arrive: {string.Join("; ", missed)}").IsEmpty();
	}

	/// <summary>
	/// On one floor: a rat flees a threat standing beside it and puts real distance between them, then a minion chasing
	/// a target across a door gives up once every door shuts, while a ghost drifts through the shut door to it.
	/// </summary>
	[TestCase]
	public async Task AFleeingMonsterGetsAwayAndAClosedDoorStopsAWalkerButNotAGhost()
	{
		var (runner, level) = await TestFactories.GenerateLevel(22, 1);
		using var scope = runner;
		foreach (var door in level.Floor.NavigationGates) door.IsOpen = true;
		foreach (var p in level.GetTree().GetNodesInGroup("player").OfType<Player>()) p.RemoveFromGroup("player");

		var rng = new RandomNumberGenerator { Seed = 9 };
		var rat = Spawn(level, TestFactories.Load<PackedScene>(Chasers[0]), rng);
		var navigation = rat.EnemyBehaviorComponent.Navigation;
		await Settle(runner);
		rat.EnemyBehaviorComponent.AIEnabled = false;
		// The threat stands right next to the rat, with open floor on its other side so it is not cornered; fleeing must
		// put real distance between them.
		var open = Enumerable.Range(0, 8).Select(turn => Vector3.Right.Rotated(Vector3.Up, turn * Mathf.Tau / 8)).FirstOrDefault(away =>
			Enumerable.Range(1, 8).All(step => navigation.TryFindTraversable(rat.GlobalPosition + away * step, .3f, out _)));
		AssertBool(open != Vector3.Zero).OverrideFailureMessage("The rat has no open floor to flee over.").IsTrue();
		AssertBool(navigation.TryFindTraversable(rat.GlobalPosition - open * 2, 2, out var near)).IsTrue();
		var threat = AddMarker(level, near);
		float before = rat.GlobalPosition.HorizontalDistanceTo(threat.GlobalPosition);
		for (int frame = 0; frame < 180 && rat.GlobalPosition.HorizontalDistanceTo(threat.GlobalPosition) <= before + 6; frame++)
		{
			navigation.Flee(threat);
			await TestFactories.AwaitPhysicsFrames(runner, 1);
		}
		AssertFloat(rat.GlobalPosition.HorizontalDistanceTo(threat.GlobalPosition)).IsGreater(before + 6);
		rat.QueueFree();
		threat.QueueFree();

		// Either side of a door that is the only way between them once every door shuts.
		var minion = Instantiate(TestFactories.Load<PackedScene>(WalkerScene));
		Vector3? start = null, goal = null;
		var ground = level.NavigationFor(NavigationLayer.Ground);
		foreach (var door in level.Floor.NavigationGates)
		{
			var across = door.GlobalBasis.Z.Normalized() * 3;
			if (!ground.TryFindTraversable(door.GlobalPosition - across, minion.BodyRadius, 1.5f, out var a)
				|| !ground.TryFindTraversable(door.GlobalPosition + across, minion.BodyRadius, 1.5f, out var b)
				|| a.HorizontalDistanceTo(b) <= 4f
				|| !ground.TryFindPath(a, b, minion.BodyRadius, new List<Vector2>())) continue;
			foreach (var gate in level.Floor.NavigationGates) gate.IsOpen = false;
			await TestFactories.AwaitPhysicsFrames(runner, 1);
			bool separated = !ground.TryFindPath(a, b, minion.BodyRadius, new List<Vector2>());
			foreach (var gate in level.Floor.NavigationGates) gate.IsOpen = true;
			await TestFactories.AwaitPhysicsFrames(runner, 1);
			if (!separated) continue;
			start = a;
			goal = b;
			break;
		}
		AssertBool(start.HasValue).OverrideFailureMessage("No door separates two reachable points on this floor.").IsTrue();
		minion.Position = start.Value + Vector3.Up * .1f;
		level.AddWorldNode(minion);
		var target = AddMarker(level, goal.Value);
		// No patrolling through the open door before the chase starts.
		minion.EnemyBehaviorComponent.AIEnabled = false;
		await Settle(runner);
		minion.EnemyBehaviorComponent.SetTarget(target);
		minion.EnemyBehaviorComponent.AIEnabled = true;
		await TestFactories.AwaitPhysicsFrames(runner, 4);
		AssertInt((int)minion.EnemyBehaviorComponent.CurrentBehavior).IsEqual((int)EnemyBehaviorState.Chasing);
		foreach (var door in level.Floor.NavigationGates) door.IsOpen = false;
		await TestFactories.AwaitPhysicsUntil(runner, () => minion.EnemyBehaviorComponent.CurrentBehavior != EnemyBehaviorState.Chasing, 2);
		minion.QueueFree();

		// The door between them stays shut, and the target stands about 3 m past it.
		var ghost = Instantiate(TestFactories.Load<PackedScene>(GhostScene));
		ghost.Position = start.Value + Vector3.Up * .1f;
		level.AddWorldNode(ghost);
		await Settle(runner);
		ghost.EnemyBehaviorComponent.SetTarget(target);
		ghost.EnemyBehaviorComponent.SetBehavior(EnemyBehaviorState.Chasing);
		await TestFactories.AwaitPhysicsUntil(runner, () => ghost.GlobalPosition.HorizontalDistanceTo(target.GlobalPosition) < 2, 8);
	}

	/// <summary>
	/// A secret door is a wall until the hero finds it: walkers cannot pass it, and a ghost phases through it like any
	/// wall without giving it away. Found, it is a door: shut, it stops walkers; open, a walker chases its target through.
	/// </summary>
	[TestCase]
	public async Task ASecretDoorIsAWallUntilFoundAndThenADoor()
	{
		var (runner, level) = await TestFactories.GenerateLevel(17, 7);
		using var scope = runner;
		var door = level.Floor.NavigationGates.FirstOrDefault(gate => gate.Secret?.IsSecret == true);
		AssertObject(door).OverrideFailureMessage("This floor has no secret door.").IsNotNull();
		// The leaf spans the door's local X, so its sides lie along local Z; "inside" is a room's side.
		var across = door.GlobalBasis.Z.Normalized();
		if (level.Floor.RoomIdAt(door.GlobalPosition - across * 2.5f) >= 0) across = -across;
		var outside = door.GlobalPosition - across * 2.5f;
		var inside = door.GlobalPosition + across * 2.5f;
		var ground = level.NavigationFor(NavigationLayer.Ground);
		var phasing = level.NavigationFor(NavigationLayer.Phasing);
		AssertBool(ground.HasClearLine(outside, inside, .45f)).IsFalse();
		AssertBool(phasing.HasClearLine(outside, inside, .45f)).IsTrue();

		var marker = AddMarker(level, inside);
		var ghost = Instantiate(TestFactories.Load<PackedScene>(GhostScene));
		ghost.Position = outside + Vector3.Up * .1f;
		level.AddWorldNode(ghost);
		await Settle(runner);
		ghost.EnemyBehaviorComponent.SetTarget(marker);
		ghost.EnemyBehaviorComponent.SetBehavior(EnemyBehaviorState.Chasing);
		await TestFactories.AwaitPhysicsUntil(runner, () => ghost.GlobalPosition.HorizontalDistanceTo(inside) < 1.5f, 6);
		AssertBool(door.IsDiscovered).IsFalse();
		ghost.QueueFree();
		marker.QueueFree();

		AssertBool(door.Secret.Reveal()).IsTrue();
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertBool(ground.HasClearLine(outside, inside, .45f)).IsFalse();
		door.IsOpen = true;
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertBool(ground.HasClearLine(outside, inside, .45f)).IsTrue();

		// Walk the actual player capsule across the threshold while a walker follows it.
		var player = TestFactories.Load<PackedScene>("res://scenes/player/player.tscn");
		var target = TestFactories.CreatePlayerBody(player, outside + Vector3.Up * .15f);
		target.CollisionLayer = 0;
		level.AddWorldNode(target);
		var walker = Instantiate(TestFactories.Load<PackedScene>(WalkerScene));
		var behavior = walker.EnemyBehaviorComponent;
		behavior.AIEnabled = false;
		// Behind the target along the corridor, whichever way it runs from the door.
		var along = new Vector3(across.Z, 0, -across.X);
		walker.Position = new[] { -across, along, -along }.Select(way => target.Position + way * 2.25f)
			.First(spot => ground.HasClearLine(target.Position, spot, walker.BodyRadius));
		level.AddWorldNode(walker);
		await Settle(runner);
		behavior.SetTarget(target);
		behavior.AIEnabled = true;
		for (int frame = 0; frame < 82; frame++)
		{
			target.MoveAndCollide(across * .1f);
			await TestFactories.AwaitPhysicsFrames(runner, 1);
			if (behavior.Target != target)
				AssertBool(false).OverrideFailureMessage($"The walker lost its chase at {target.GlobalPosition}").IsTrue();
		}
		AssertInt(level.Floor.RoomIdAt(target.GlobalPosition)).IsGreaterEqual(0);
		await TestFactories.AwaitPhysicsUntil(runner, () => Arrived(walker, target), 5);
	}

	[TestCase]
	public async Task AGhostChasesThroughAWallBetweenAGeneratedRoomAndCorridor()
	{
		var (runner, level) = await TestFactories.GenerateLevel(17, 7);
		using var scope = runner;
		var ghost = Instantiate(TestFactories.Load<PackedScene>(GhostScene));
		var ground = level.NavigationFor(NavigationLayer.Ground);
		var phasing = level.NavigationFor(NavigationLayer.Phasing);
		var map = level.Floor.Map;
		var world = level.MapGenerator.GetWorld3D();
		var wall = (from x in Enumerable.Range(0, map.Width)
			from z in Enumerable.Range(0, map.Height)
			where map.IsRoom(x, z)
			from direction in MapData.CardinalOffsets
			let adjacent = new Vector2I(x, z) + direction
			where map.IsWithinBounds(adjacent.X, adjacent.Y) && map.IsCorridor(adjacent.X, adjacent.Y)
			let inside = (Vector3)map.TileToWorld(x, z) + Vector3.Up * .1f
			let outside = (Vector3)map.TileToWorld(adjacent) + Vector3.Up * .1f
			where phasing.HasClearLine(outside, inside, ghost.BodyRadius)
				&& !ground.HasClearLine(outside, inside, ghost.BodyRadius)
				&& !WorldSight.IsClear(world, outside + Vector3.Up, inside + Vector3.Up, mask: CollisionOutlines.WallLayer)
			select (Outside: outside, Inside: inside)).FirstOrDefault();
		AssertBool(wall != default).OverrideFailureMessage("No walkable room and corridor share a phaseable wall on this floor.").IsTrue();
		var target = AddMarker(level, wall.Inside);
		ghost.Position = wall.Outside;
		level.AddWorldNode(ghost);
		ghost.EnemyBehaviorComponent.SetTarget(target);
		ghost.EnemyBehaviorComponent.SetBehavior(EnemyBehaviorState.Chasing);
		int room = level.Floor.RoomIdAt(target.GlobalPosition);
		await TestFactories.AwaitPhysicsUntil(runner, () => level.Floor.RoomIdAt(ghost.GlobalPosition) == room, 5);
	}

	[TestCase(MapTile.Chasm)]
	[TestCase(MapTile.Empty)]
	public async Task AGhostCrossesASharedWallAndStopsAtAWallBesideAGap(MapTile gap)
	{
		var map = new MapData(5, 1);
		map.SetTile(0, 0, MapTile.Room);
		map.SetTile(1, 0, MapTile.Corridor);
		map.SetTile(2, 0, gap);
		map.SetTile(3, 0, MapTile.Room);
		var arena = new DebugArena
		{
			NavigationProfile = new NavigationProfile(), Bounds = new Rect2(0, 0, 20, 4), MapLayout = (map, new Vector3(2, 0, 2)),
		};
		arena.AddChild(TestFactories.Box(new Vector3(4, -.1f, 2), new Vector3(8, .2f, 4), 1));
		arena.AddChild(TestFactories.Box(new Vector3(14, -.1f, 2), new Vector3(4, .2f, 4), 1));
		foreach (float x in new[] { 4f, 8f })
			arena.AddChild(TestFactories.Box(new Vector3(x, 1.5f, 2), new Vector3(.5f, 3, 4), CollisionOutlines.WallLayer));
		TestFactories.AddToSceneTree(arena);
		var target = new Node3D();
		// Putting the target just beyond the wall also exercises sight while the ghost is inside collision.
		arena.AddWorldNode(target, new Vector3(4.8f, .1f, 2));
		var ghost = Instantiate(TestFactories.Load<PackedScene>(GhostScene));
		arena.AddWorldNode(ghost, new Vector3(1.5f, .1f, 2));
		var behavior = ghost.EnemyBehaviorComponent;
		var route = new List<Vector2>();
		AssertBool(arena.NavigationFor(NavigationLayer.Ground).TryFindPath(ghost.GlobalPosition, target.GlobalPosition, ghost.BodyRadius, route)).IsFalse();
		behavior.SetTarget(target);
		behavior.SetBehavior(EnemyBehaviorState.Chasing);
		const float farFaceOfWall = 4.25f;
		await TestFactories.AwaitPhysicsUntil(arena, () => ghost.GlobalPosition.X > farFaceOfWall, 240f / Engine.PhysicsTicksPerSecond);

		// Forced movement still has to respect the physical wall with no walkable floor beyond it.
		behavior.AIEnabled = false;
		ghost.MovementComponent.SetLocomotionOverride(arena, Vector3.Right, 6f);
		await TestFactories.AwaitPhysicsFrames(arena, 60);
		AssertFloat(ghost.GlobalPosition.X).IsBetween(6.9f, 7.6f);
		AssertBool(arena.NavigationFor(NavigationLayer.Phasing).TryFindPath(ghost.GlobalPosition, new Vector3(14, .1f, 2), ghost.BodyRadius, route)).IsFalse();
	}

	[TestCase]
	public async Task AWalkerReplansItsCachedRouteWhenTheDoorCloses()
	{
		var (arena, door) = CreateFlatDoorway();
		door.IsOpen = true;

		// Bind the door directly so this test exercises route invalidation independently of arena gate discovery.
		var grid = new ClearanceGrid(DoorwayBounds);
		grid.AddFloor(DoorwayBounds);
		grid.AddGate(door.NavigationFootprint(door.GlobalTransform));
		grid.Freeze();
		var skeleton = Instantiate(TestFactories.Load<PackedScene>(WalkerScene));
		skeleton.EnemyBehaviorComponent.AIEnabled = false;
		arena.AddWorldNode(skeleton, new Vector3(0, .1f, -3));
		var navigation = skeleton.EnemyBehaviorComponent.Navigation;
		navigation.SetNavigationOverride(new FloorNavigation(grid, arena.NavigationProfile, [door]));

		var goal = new Vector3(0, .1f, 3);
		AssertBool(navigation.MoveTo(goal)).IsTrue();
		AssertBool(navigation.MoveTo(goal)).IsTrue();
		door.IsOpen = false;
		await TestFactories.AwaitPhysicsFrames(arena);
		// No other navigation query runs between the state change and the cached route's next step.
		AssertBool(navigation.MoveTo(goal)).IsFalse();

		door.IsOpen = true;
		await TestFactories.AwaitPhysicsFrames(arena);
		AssertBool(navigation.MoveTo(goal)).IsTrue();
	}

	[TestCase]
	public async Task FlatArenaGatesItsSecretDoorForWalkersAndFlyersUntilDiscovery()
	{
		var (arena, door) = CreateFlatDoorway(secret: true);
		var ground = arena.NavigationFor(NavigationLayer.Ground);
		var air = arena.NavigationFor(NavigationLayer.Air);
		var phasing = arena.NavigationFor(NavigationLayer.Phasing);
		var start = new Vector3(0, 0, -3);
		var goal = new Vector3(0, 0, 3);
		bool CanCross(FloorNavigation navigation) => navigation.HasClearLine(start, goal, .45f);

		AssertBool(CanCross(ground)).IsFalse();
		AssertBool(CanCross(air)).IsFalse();
		AssertBool(CanCross(phasing)).IsTrue();
		door.Secret.Restore(true);
		await TestFactories.AwaitPhysicsFrames(arena);
		AssertBool(CanCross(ground)).IsFalse();
		AssertBool(CanCross(air)).IsFalse();
		AssertBool(CanCross(phasing)).IsTrue();
		door.IsOpen = true;
		await TestFactories.AwaitPhysicsFrames(arena);
		AssertBool(CanCross(ground)).IsTrue();
		AssertBool(CanCross(air)).IsTrue();
	}

	private static (DebugArena Arena, Door Door) CreateFlatDoorway(bool secret = false)
	{
		var structure = new Node3D();
		var door = TestFactories.Load<PackedScene>("res://scenes/props/door.tscn").Instantiate<Door>();
		structure.AddChild(door);
		if (secret)
		{
			var size = new Vector3(Room.TileSize, 3, .5f);
			var library = new MeshLibrary();
			library.CreateItem(0);
			library.SetItemMesh(0, new BoxMesh { Size = size });
			library.SetItemShapes(0, new Godot.Collections.Array { new BoxShape3D { Size = size }, Transform3D.Identity });
			door.Secret.InitializeRoomDoor(library, 0, new SecretDetectionProfile(), 1);
		}
		var arena = new DebugArena { Bounds = DoorwayBounds, NavigationProfile = new NavigationProfile(), Structure = structure };
		arena.AddChild(structure);
		arena.AddChild(TestFactories.Box(new Vector3(0, -.1f, 0), new Vector3(1, .2f, 12), 1));
		return (TestFactories.AddToSceneTree(arena), door);
	}

	/// <summary>A monster that starts without its spawn and stand-up actions, so its behavior is in control at once.</summary>
	private static EnemyBase Instantiate(PackedScene scene)
	{
		var monster = scene.Instantiate<EnemyBase>();
		TestFactories.UsePrivateCombatProfile(monster);
		monster.Definition.Behavior.InitialAction = EnemyAction.None;
		return monster;
	}

	/// <summary>A monster at a random roomy cell; positioned before entering the tree, as spawn points do.</summary>
	private static EnemyBase Spawn(Level level, PackedScene scene, RandomNumberGenerator rng)
	{
		var ground = level.NavigationFor(NavigationLayer.Ground);
		var grid = ground.Grid;
		for (int attempt = 0; attempt < 400; attempt++)
		{
			var cell = new Vector2I(rng.RandiRange(0, grid.Size.X - 1), rng.RandiRange(0, grid.Size.Y - 1));
			if (grid.ClearanceAt(cell) < 1.2f) continue;
			var center = grid.CellCenter(cell);
			var point = new Vector3(center.X, .1f, center.Y);
			if (ground.RoomAt(point) < 0) continue;
			var monster = Instantiate(scene);
			monster.Position = point;
			level.AddWorldNode(monster);
			return monster;
		}
		return null;
	}

	/// <summary>A point in another room that the monster's route reaches in 8-40 units.</summary>
	private static Vector3? PickTarget(Level level, EnemyBase monster, RandomNumberGenerator rng)
	{
		var ground = level.NavigationFor(NavigationLayer.Ground);
		var grid = ground.Grid;
		var route = new List<Vector2>();
		int home = ground.RoomAt(monster.Position);
		for (int attempt = 0; attempt < 2000; attempt++)
		{
			var cell = new Vector2I(rng.RandiRange(0, grid.Size.X - 1), rng.RandiRange(0, grid.Size.Y - 1));
			if (grid.ClearanceAt(cell) < 1f) continue;
			var center = grid.CellCenter(cell);
			var point = new Vector3(center.X, .1f, center.Y);
			int room = ground.RoomAt(point);
			if (room < 0 || room == home || !ground.TryFindPath(monster.Position, point, monster.BodyRadius, route)) continue;
			float length = GridPath.Length(monster.Position.Xz(), route);
			if (length >= 8 && length <= 40) return point;
		}
		return null;
	}

	private static Node3D AddMarker(Level level, Vector3 position)
	{
		var marker = new Node3D { Name = "ChaseTarget", Position = position };
		level.AddWorldNode(marker);
		return marker;
	}

	/// <summary>Monsters land on the floor; they start without spawn actions, so behavior states are in control.</summary>
	private static Task Settle(ISceneRunner runner) => TestFactories.AwaitPhysicsFrames(runner, 5);

	private static bool Arrived(EnemyBase monster, Node3D target) => monster.GlobalPosition.HorizontalDistanceTo(target.GlobalPosition) <= MeleeReach;
	private static string Flat(Vector3 point) => $"({point.X:0.0}, {point.Z:0.0})";
}