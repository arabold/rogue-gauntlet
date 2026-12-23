namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>Homing, launch ramp, staggered volley release and wall stops for projectile attacks.</summary>
[TestSuite]
[RequireGodotRuntime]
public class ProjectileFlightTest
{
	private const float Tick = 1f / 60f;
	private static readonly ProjectileFlight MissileFlight = new(360, .05f, .5f, .15f);
	/// <summary>Flights start far above any arena or level another suite leaves in the shared engine, so world rays never stop them.</summary>
	private static readonly Vector3 Sky = new(0, 500, 0);
	private readonly PackedScene _scene = TestFactories.Load<PackedScene>("res://scenes/attacks/projectile.tscn");

	/// <summary>A projectile stepped by hand from <see cref="Sky"/> toward <paramref name="direction"/>, homing on a target placed relative to it.</summary>
	private (Projectile Projectile, Node3D Target) Launch(Vector3 direction, Vector3 targetPosition, ProjectileFlight flight, float speed = 16)
	{
		var root = TestFactories.AddToSceneTree(new Node3D { Position = Sky });
		var target = new Node3D { Position = targetPosition };
		root.AddChild(target);
		var projectile = _scene.Instantiate<Projectile>();
		root.AddChild(projectile);
		projectile.Initialize(Sky, direction, speed, 30, new AttackStats(1, 1, 0));
		projectile.SetPhysicsProcess(false);
		projectile.ConfigureFlight(flight, target);
		return (projectile, target);
	}

	[TestCase(-20f, 2f)]
	[TestCase(20f, 2f)]
	[TestCase(-20f, 8f)]
	[TestCase(20f, 16f)]
	public void EveryFanAngleConvergesOnAStationaryTarget(float fanDegrees, float distance)
	{
		var (projectile, target) = Launch(Vector3.Forward.Rotated(Vector3.Up, Mathf.DegToRad(fanDegrees)), new Vector3(0, 0, -distance), MissileFlight);
		AssertFloat(ClosestApproach(projectile, target)).IsLess(.1f);
	}

	/// <summary>
	/// The authored wand volley's outer missiles open wide enough to read as a fan, yet still pass within
	/// contact of a minion-sized enemy (0.75 m hurtbox plus the 0.3 m missile) from point-blank to full range.
	/// </summary>
	[TestCase]
	public void AuthoredMissileFanEdgesReachAnEnemyAtEveryRange()
	{
		foreach (string element in new[] { "fire", "water", "earth", "air" })
		{
			var attack = TestFactories.Load<AttackDefinition>($"res://scenes/magic/missile/magic_missile_{element}_attack.tres");
			var edge = Vector3.Forward.Rotated(Vector3.Up, Mathf.DegToRad(attack.SpreadAngle * .5f));
			foreach (float distance in new[] { 1.5f, 2f, 4f, 8f, 16f })
			{
				var (projectile, target) = Launch(edge, new Vector3(0, 0, -distance), attack.Flight, attack.ProjectileSpeed);
				AssertFloat(ClosestApproach(projectile, target)).OverrideFailureMessage($"{element} at {distance} m").IsLess(.8f);
			}
		}
	}

	/// <summary>Steps the projectile until it passes its target, ending homing, and returns its closest approach.</summary>
	private static float ClosestApproach(Projectile projectile, Node3D target)
	{
		float closest = float.MaxValue;
		for (int tick = 0; tick < 240 && projectile.IsHoming; tick++)
		{
			Vector3 start = projectile.GlobalPosition;
			projectile._PhysicsProcess(Tick);
			Vector3 point = target.GlobalPosition;
			closest = Mathf.Min(closest, point.DistanceTo(Geometry3D.GetClosestPointToSegment(point, start, projectile.GlobalPosition)));
		}
		return closest;
	}

	[TestCase]
	public void TurningNeverExceedsTheRatePerTick()
	{
		var (projectile, _) = Launch(Vector3.Forward, new Vector3(8, 0, -1), new ProjectileFlight(360, 0), speed: 8);
		float maxTurn = Mathf.DegToRad(360) * Tick;
		for (int tick = 0; tick < 10; tick++)
		{
			Vector3 before = projectile.Direction;
			projectile._PhysicsProcess(Tick);
			AssertFloat(before.AngleTo(projectile.Direction)).IsLessEqual(maxTurn + .0001f);
		}
		// The target stayed far off the nose, so every tick used the full turn.
		AssertFloat(Vector3.Forward.AngleTo(projectile.Direction)).IsGreater(maxTurn * 9.9f);
	}

	[TestCase]
	public void HomingWaitsForItsDelay()
	{
		var (projectile, _) = Launch(Vector3.Forward, new Vector3(4, 0, -4), new ProjectileFlight(360, .1f));
		for (int tick = 0; tick < 4; tick++) projectile._PhysicsProcess(.02);
		AssertBool(projectile.Direction.IsEqualApprox(Vector3.Forward)).IsTrue();
		projectile._PhysicsProcess(.02);
		projectile._PhysicsProcess(.02);
		AssertBool(projectile.Direction.IsEqualApprox(Vector3.Forward)).IsFalse();
	}

	[TestCase]
	public void FreedTargetEndsHomingForGood()
	{
		var (projectile, target) = Launch(Vector3.Forward, new Vector3(2, 0, -6), new ProjectileFlight(360, 0));
		projectile._PhysicsProcess(Tick);
		AssertBool(projectile.IsHoming).IsTrue();
		target.Free();
		Vector3 heading = projectile.Direction;
		projectile._PhysicsProcess(Tick);
		AssertBool(projectile.IsHoming).IsFalse();
		AssertBool(projectile.Direction.IsEqualApprox(heading)).IsTrue();
	}

	[TestCase]
	public void TargetBehindTheNoseEndsHomingInsteadOfCircling()
	{
		var (projectile, _) = Launch(Vector3.Forward, new Vector3(1, 0, 3), new ProjectileFlight(360, 0));
		projectile._PhysicsProcess(Tick);
		AssertBool(projectile.IsHoming).IsFalse();
		AssertBool(projectile.Direction.IsEqualApprox(Vector3.Forward)).IsTrue();
	}

	[TestCase]
	public void LaunchRampsFromAFractionToFullSpeed()
	{
		var (projectile, _) = Launch(Vector3.Forward, Vector3.Zero, new ProjectileFlight(0, 0, .5f, .2f), speed: 10);
		projectile._PhysicsProcess(.1);
		AssertFloat(-projectile.GlobalPosition.Z).IsEqualApprox(.75f, .001f);
		projectile._PhysicsProcess(.1);
		AssertFloat(-projectile.GlobalPosition.Z).IsEqualApprox(1.75f, .001f);
	}

	[TestCase]
	public void PooledReuseFliesStraight()
	{
		var root = TestFactories.AddToSceneTree(new Node3D { Position = Sky });
		var target = new Node3D { Position = new Vector3(4, 0, -4) };
		root.AddChild(target);
		var first = ScenePool.Spawn<Projectile>(_scene, root);
		first.Initialize(Sky, Vector3.Forward, 16, 30, new AttackStats(1, 1, 0));
		first.ConfigureFlight(MissileFlight, target);
		AssertBool(first.IsHoming).IsTrue();
		ScenePool.Despawn(first);
		var second = ScenePool.Spawn<Projectile>(_scene, root);
		AssertBool(second.IsHoming).IsFalse();
		second.Initialize(Sky, Vector3.Forward, 16, 30, new AttackStats(1, 1, 0));
		second.SetPhysicsProcess(false);
		for (int tick = 0; tick < 10; tick++) second._PhysicsProcess(Tick);
		AssertBool(second.Direction.IsEqualApprox(Vector3.Forward)).IsTrue();
		AssertFloat(-second.GlobalPosition.Z).IsEqualApprox(16 * 10 * Tick, .001f);
		ScenePool.Despawn(second);
	}

	/// <summary>
	/// A trap's shot runs down a tile's center line, where a wall junction's piece meets the half piece beside it: a shot
	/// down the hairline between two pieces (<see cref="WorldSight.FirstHit"/>), and its measured lane, stop at the wall.
	/// </summary>
	[TestCase]
	public async Task AShotDownTheSeamBetweenTwoWallPiecesStopsAtTheWall()
	{
		const float hairline = 1e-5f;
		var piece = new ConvexPolygonShape3D { Points = CollisionOutlines.Points(new BoxShape3D { Size = new Vector3(2, 3, 1) }) };
		var wall = TestFactories.AddToSceneTree(new StaticBody3D { Position = Sky + new Vector3(0, 0, -4), CollisionLayer = 2, CollisionMask = 0 });
		foreach (float side in new[] { -1f, 1f })
			wall.AddChild(new CollisionShape3D { Position = new Vector3(side * (1 + hairline), 0, 0), Shape = piece });
		var tree = (SceneTree)Engine.GetMainLoop();
		await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
		AssertFloat(WorldSight.ClearDistance(wall.GetWorld3D(), Sky, Vector3.Forward, 30)).IsEqualApprox(3.5f, .01f);

		var (projectile, _) = Launch(Vector3.Forward, Vector3.Zero, ProjectileFlight.Straight);
		for (int tick = 0; tick < 30; tick++) projectile._PhysicsProcess(Tick);
		AssertFloat(-projectile.GlobalPosition.Z).IsEqualApprox(3.5f, .01f);
	}

	[TestCase]
	public async Task AProjectileLaunchedWithoutADirectionIsRetiredInsteadOfHovering()
	{
		var root = TestFactories.AddToSceneTree(new Node3D { Position = Sky });
		var projectile = _scene.Instantiate<Projectile>();
		root.AddChild(projectile);
		projectile.Initialize(Sky, Vector3.Zero, 16, 30, new AttackStats(1, 1, 0));
		// Retirement is a deferred call, which a frame that already began may not have run yet.
		var tree = (SceneTree)Engine.GetMainLoop();
		for (int frame = 0; frame < 2; frame++) await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
		AssertBool(!GodotObject.IsInstanceValid(projectile) || projectile.IsQueuedForDeletion()).IsTrue();
	}

	private static AttackDefinition Volley(float stagger = .05f) => new()
	{
		AttackStyle = "crossbow.shoot", IsRanged = true, ProjectilePattern = ProjectilePattern.Spread, ProjectileCount = 3,
		SpreadAngle = 40, ProjectileStagger = stagger, HomingTurnRate = 360, HomingDelay = .05f, Range = 30, AimingAngle = 180,
		Element = DamageElement.Fire,
	};

	private static Projectile[] Released(Node parent, Projectile[] before) =>
		parent.GetChildren().OfType<Projectile>().Where(projectile => projectile.IsInsideTree()).Except(before).ToArray();

	/// <summary>
	/// Volleys release on the attack clock: a staggered volley fires its first bolt at the release and each later one on
	/// its own beat, and cancelling drops the rest; a tick past several release times fires every due bolt across the
	/// fan; bolts released while a monster is in reach home on it.
	/// </summary>
	[TestCase]
	public async Task VolleysReleaseOnTheAttackClockAndHomeOnTheirTarget()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		var controller = harness.Player.AttackController;
		Node parent = harness.Player.GetTree().CurrentScene ?? runner.Scene();
		Projectile[] before = [];
		void Start(AttackDefinition definition)
		{
			before = parent.GetChildren().OfType<Projectile>().ToArray();
			AssertBool(controller.TryPrepareAttack(definition, "", 1, out var attack)).IsTrue();
			AssertBool(controller.StartAttack(attack, new AttackStats(1, 1, 0), 0)).IsTrue();
			controller.SetPhysicsProcess(false);
		}
		async Task Clear(Projectile[] released)
		{
			controller.CancelAttack();
			foreach (var projectile in released) ScenePool.Despawn(projectile);
			await TestFactories.AwaitPhysicsFrames(runner, 1); // Despawned projectiles leave the tree deferred.
		}

		// crossbow.shoot releases at 0.45 of the one-second duration, then every 0.05 s.
		using (var staggered = Volley())
		{
			Start(staggered);
			controller._PhysicsProcess(.45);
			AssertInt(Released(parent, before).Length).IsEqual(1);
			controller._PhysicsProcess(.04);
			AssertInt(Released(parent, before).Length).IsEqual(1);
			controller._PhysicsProcess(.02);
			var released = Released(parent, before);
			AssertInt(released.Length).IsEqual(2);
			AssertBool(released.All(projectile => projectile.Element == DamageElement.Fire)).IsTrue();
			controller.CancelAttack();
			controller._PhysicsProcess(.2);
			AssertInt(Released(parent, before).Length).IsEqual(2);
			await Clear(released);
		}

		using (var skipped = Volley())
		{
			Start(skipped);
			controller._PhysicsProcess(.6);
			var released = Released(parent, before);
			AssertInt(released.Length).IsEqual(3);
			// The fan opens 40 degrees from the first to the last projectile.
			AssertFloat(Mathf.RadToDeg(released.Max(a => released.Max(b => a.Direction.AngleTo(b.Direction))))).IsEqualApprox(40, .5);
			await Clear(released);
		}

		TestFactories.SpawnHarnessMonster(harness, TestFactories.MinionScene, 6);
		await TestFactories.AwaitPhysicsFrames(runner);
		using (var homing = Volley(stagger: 0))
		{
			Start(homing);
			controller._PhysicsProcess(.5);
			var released = Released(parent, before);
			AssertInt(released.Length).IsEqual(3);
			AssertBool(released.All(projectile => projectile.IsHoming)).IsTrue();
			await Clear(released);
		}
	}

	[TestCase]
	public async Task DeadEnemiesOnScreenAreIgnoredByMagicMissilesAndDoNotBlockVolleys()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		harness.Player.InputController.SetPhysicsProcess(false);
		harness.Player.MovementComponent.SetPhysicsProcess(false);
		TestFactories.MovePracticeTargetAway(harness);

		var root = runner.Scene();
		var dead = TestFactories.SpawnCombatMonster(root, new Vector3(0, 0, -3), "DeadTarget");
		var living = TestFactories.SpawnCombatMonster(root, new Vector3(0, 0, -6), "LivingTarget");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(dead);
		TestFactories.PrepareCombatMonster(living);

		dead.HealthComponent.TakeDamage(dead.HealthComponent.MaxHealth * 2);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertBool(dead.IsDead && dead.IsInsideTree()).IsTrue();

		var controller = harness.Player.AttackController;
		Node parent = harness.Player.GetTree().CurrentScene ?? root;
		using var volley = Volley(stagger: 0);
		AssertBool(controller.TryPrepareAttack(volley, "", 1, out var attack)).IsTrue();
		AssertBool(controller.StartAttack(attack, new AttackStats(10, 10, 0), 0)).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => living.HealthComponent.CurrentHealth < 50, 2);
		AssertFloat(living.HealthComponent.CurrentHealth).IsLess(50);

		await TestFactories.AwaitPhysicsUntil(runner, () => !controller.IsAttacking, 2);
		living.HealthComponent.TakeDamage(living.HealthComponent.MaxHealth * 2);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertBool(living.IsDead && living.IsInsideTree()).IsTrue();

		var before = parent.GetChildren().OfType<Projectile>().ToArray();
		AssertBool(controller.TryPrepareAttack(volley, "", 1, out var emptyAttack)).IsTrue();
		AssertBool(controller.StartAttack(emptyAttack, new AttackStats(10, 10, 0), 0)).IsTrue();
		controller.SetPhysicsProcess(false);
		controller._PhysicsProcess(.5);
		var released = Released(parent, before);
		AssertInt(released.Length).IsEqual(3);
		AssertBool(released.All(projectile => !projectile.IsHoming)).IsTrue();

		await TestFactories.AwaitPhysicsSeconds(runner, .7f);
		AssertBool(released.Any(projectile => projectile.IsInsideTree() && projectile.GlobalPosition.Z < -6.5f)).IsTrue();
		controller.CancelAttack();
		foreach (var projectile in released.Where(p => GodotObject.IsInstanceValid(p) && p.IsInsideTree())) ScenePool.Despawn(projectile);
	}

	/// <summary>A wand's volley deals its darts out over a pack, one monster each, and a lone monster still takes every dart.</summary>
	[TestCase]
	public async Task AWandVolleySpreadsOverAPackAndALoneMonsterTakesEveryDart()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		harness.Player.MovementComponent.SetPhysicsProcess(false);

		var root = runner.Scene();
		EnemyBase[] pack =
		[
			TestFactories.SpawnCombatMonster(root, new Vector3(-2.5f, 0, -6), "Left"),
			TestFactories.SpawnCombatMonster(root, new Vector3(0, 0, -7), "Middle"),
			TestFactories.SpawnCombatMonster(root, new Vector3(2.5f, 0, -6), "Right"),
		];
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		int[] hits = new int[pack.Length];
		for (int i = 0; i < pack.Length; i++)
		{
			TestFactories.PrepareCombatMonster(pack[i]);
			int index = i;
			pack[i].HurtBoxComponent.DamageResolved += (outcome, _, _) =>
			{
				if (outcome == (int)DamageOutcome.Damaged) hits[index]++;
			};
		}

		var controller = harness.Player.AttackController;
		var missiles = TestFactories.Load<AttackDefinition>("res://scenes/magic/missile/magic_missile_fire_attack.tres");
		async Task Volley(System.Func<bool> landed)
		{
			AssertBool(controller.TryPrepareAttack(missiles, "staff.cast", 1, out var attack)).IsTrue();
			AssertBool(controller.StartAttack(attack, new AttackStats(10, 10, 0), 0)).IsTrue();
			await TestFactories.AwaitPhysicsUntil(runner, landed, 3);
		}

		await Volley(() => hits.Sum() >= missiles.ProjectileCount);
		AssertArray(hits).ContainsExactly(1, 1, 1);

		pack[0].HealthComponent.TakeDamage(pack[0].HealthComponent.MaxHealth * 2);
		pack[2].HealthComponent.TakeDamage(pack[2].HealthComponent.MaxHealth * 2);
		await TestFactories.AwaitPhysicsUntil(runner, () => !controller.IsAttacking, 2);
		hits[1] = 0;
		await Volley(() => hits[1] >= missiles.ProjectileCount);
		AssertInt(hits[1]).IsEqual(missiles.ProjectileCount);
	}

	[TestCase]
	public async Task ConfigureFlightDoesNotHomeOnADeadTarget()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		TestFactories.MovePracticeTargetAway(harness);

		var dead = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(0, 0, -4), "DeadTarget");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(dead);
		dead.HealthComponent.TakeDamage(dead.HealthComponent.MaxHealth * 2);
		await TestFactories.AwaitPhysicsFrames(runner, 2);

		var projectile = _scene.Instantiate<Projectile>();
		runner.Scene().AddChild(projectile);
		projectile.Initialize(harness.Player.GlobalPosition + Vector3.Up, Vector3.Forward, 16, 30, new AttackStats(1, 1, 0), harness.Player);
		projectile.SetPhysicsProcess(false);
		projectile.ConfigureFlight(MissileFlight, dead);
		AssertBool(projectile.IsHoming).IsFalse();
	}

	[TestCase]
	public async Task StaggeredVolleyDropsTargetWhenItDiesMidVolley()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		TestFactories.MovePracticeTargetAway(harness);

		var target = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(0, 0, -6), "Target");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(target);

		var controller = harness.Player.AttackController;
		Node parent = harness.Player.GetTree().CurrentScene ?? runner.Scene();
		var before = parent.GetChildren().OfType<Projectile>().ToArray();
		using var staggered = Volley();
		AssertBool(controller.TryPrepareAttack(staggered, "", 1, out var attack)).IsTrue();
		AssertBool(controller.StartAttack(attack, new AttackStats(1, 1, 0), 0)).IsTrue();
		controller.SetPhysicsProcess(false);

		controller._PhysicsProcess(.45);
		var first = Released(parent, before);
		AssertInt(first.Length).IsEqual(1);
		AssertBool(first[0].IsHoming).IsTrue();

		target.HealthComponent.TakeDamage(target.HealthComponent.MaxHealth * 2);
		await TestFactories.AwaitPhysicsFrames(runner, 2);

		controller._PhysicsProcess(.06);
		var allReleased = Released(parent, before);
		var second = allReleased.Except(first).Single();
		AssertBool(second.IsHoming).IsFalse();

		controller.CancelAttack();
		foreach (var projectile in allReleased.Where(p => GodotObject.IsInstanceValid(p) && p.IsInsideTree())) ScenePool.Despawn(projectile);
	}
}
