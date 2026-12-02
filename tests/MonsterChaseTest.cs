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
	private static readonly string[] Chasers =
	[
		"res://scenes/enemies/rat/rat.tscn",
		"res://scenes/enemies/skeleton/skeleton_minion.tscn",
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
		var (runner, level) = await TestFactories.GenerateLevel(23, 1);
		using var scope = runner;
		foreach (var door in level.Floor.NavigationGates) door.IsOpen = true;
		foreach (var p in level.GetTree().GetNodesInGroup("player").OfType<Player>()) p.RemoveFromGroup("player");

		var rng = new RandomNumberGenerator { Seed = 9 };
		var rat = Spawn(level, TestFactories.Load<PackedScene>(Chasers[0]), rng);
		var navigation = rat.EnemyBehaviorComponent.Navigation;
		await Settle(runner);
		rat.EnemyBehaviorComponent.AIEnabled = false;
		// The threat stands right next to the rat; fleeing must put real distance between them.
		AssertBool(navigation.TryFindTraversable(rat.GlobalPosition + Vector3.Right * 2, 2, out var near)).IsTrue();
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
		var minion = Instantiate(TestFactories.Load<PackedScene>(Chasers[1]));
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