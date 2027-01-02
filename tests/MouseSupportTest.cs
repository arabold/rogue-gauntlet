namespace RogueGauntlet.Tests;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite]
[RequireGodotRuntime]
public partial class MouseSupportTest
{
	[TestCase]
	public async Task ClickToMoveNavigatesGeneratedFloorAndRespectsFogOfWar()
	{
		var (runner, level) = await TestFactories.GenerateLevel(23, 1);
		using var scope = runner;
		Player player = level.GetTree().GetNodesInGroup("player").OfType<Player>().FirstOrDefault();
		if (player == null)
		{
			player = TestFactories.Load<PackedScene>("res://scenes/player/player.tscn").Instantiate<Player>();
			Vector3 spawnPos = level.Floor.Arrival?.LandingPosition ?? Vector3.Zero;
			level.AddWorldNode(player, spawnPos);
		}
		await TestFactories.AwaitPhysicsUntil(runner, () => !StairAutoWalk.IsActive(player), 4f);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		player.InputComponent.DeviceEnabled = false;

		// Fog-of-war safety: an unrevealed closed door must not be pickable before discovery.
		Door hiddenDoor = level.Floor.NavigationGates.FirstOrDefault(d => !d.IsOpen && level.Discovery?.IsDoorRevealed(d) == false);
		if (hiddenDoor != null)
		{
			AssertBool(player.PointerController.IsPickableInteractive(hiddenDoor.Interactive)).IsFalse();
		}

		foreach (var door in level.Floor.NavigationGates) door.IsOpen = true;

		FloorNavigation nav = level.NavigationFor(NavigationLayer.Ground);
		AssertObject(nav).IsNotNull();

		// Fog-of-war safety: a distant unrevealed staircase must not be pickable before discovery.
		if (level.Floor.Descent != null && level.Discovery != null
			&& !level.Discovery.IsRevealedAt(level.Floor.Descent.GlobalPosition))
		{
			AssertBool(player.PointerController.IsPickableStairs(level.Floor.Descent)).IsFalse();
		}

		// After arriving on the entrance stairs, clicking anywhere on the floor must walk off the stairs to the destination.
		Vector3 arrivalPos = player.GlobalPosition;
		AssertBool(player.MovementComponent.StairsTrigger.stairs > 0).IsTrue();

		Vector3 start = level.Floor.Arrival?.LandingPosition ?? arrivalPos;
		Vector3 destination = Vector3.Zero;
		bool found = false;
		var waypoints = new List<Vector2>();
		ClearanceGrid grid = nav.Grid;

		for (int x = 0; x < grid.Size.X && !found; x += 2)
		for (int z = 0; z < grid.Size.Y && !found; z += 2)
		{
			var cell = new Vector2I(x, z);
			if (grid.ClearanceAt(cell) < 0.7f) continue;
			Vector2 center = grid.CellCenter(cell);
			Vector3 world = new(center.X, start.Y, center.Y);
			float dist = start.HorizontalDistanceTo(world);
			if (dist is >= 4f and <= 10f && nav.TryFindPath(start, world, 0.5f, waypoints))
			{
				destination = world;
				found = true;
			}
		}
		AssertBool(found).IsTrue();

		player.PointerController.IssueGroundMove(destination);
		AssertBool(player.PointerController.HasActiveOrder).IsTrue();

		await TestFactories.AwaitPhysicsUntil(runner, () => !player.PointerController.HasActiveOrder, 8f);
		AssertFloat(player.GlobalPosition.HorizontalDistanceTo(destination))
			.IsLessEqual(player.PointerController.ArrivalRadius + 0.4f);

		// Clicking a revealed staircase routes onto it and approaches its transition trigger.
		if (level.Floor.Descent != null && level.Floor.ArrivalFromBelow != null)
		{
			Vector3 nearDescent = level.Floor.ArrivalFromBelow.LandingPosition with { Y = 0.1f };
			player.GlobalPosition = nearDescent;
			player.ResetPhysicsInterpolation();
			await TestFactories.AwaitPhysicsUntil(
				runner,
				() => player.PointerController.IsPickableStairs(level.Floor.Descent),
				1f);

			AssertBool(player.PointerController.IsPickableStairs(level.Floor.Descent)).IsTrue();
			bool wasMonitoring = level.Floor.Descent.Monitoring;
			level.Floor.Descent.Monitoring = false;
			try
			{
				player.PointerController.IssueUseStairs(level.Floor.Descent);
				AssertBool(player.PointerController.HasActiveOrder).IsTrue();
				await TestFactories.AwaitPhysicsUntil(
					runner,
					() => player.GlobalPosition.HorizontalDistanceTo(level.Floor.Descent.GlobalPosition) <= 1.6f,
					6f);
				AssertFloat(player.GlobalPosition.HorizontalDistanceTo(level.Floor.Descent.GlobalPosition)).IsLessEqual(1.6f);
				// Step clear of Descent before re-enabling Monitoring so finally does not trigger a scene transition.
				player.GlobalPosition = destination;
				player.ResetPhysicsInterpolation();
				await TestFactories.AwaitPhysicsFrames(runner, 2);
			}
			finally
			{
				level.Floor.Descent.Monitoring = wasMonitoring;
			}
		}

		// Fog-of-war safety: an enemy placed in an unrevealed tile must not be pickable.
		Vector3? hiddenPos = null;
		for (int x = 0; x < level.Floor.Map.Width && !hiddenPos.HasValue; x++)
		for (int z = 0; z < level.Floor.Map.Height && !hiddenPos.HasValue; z++)
		{
			if (!level.Floor.Map.IsWalkable(x, z)) continue;
			Vector3I tileWorld = level.Floor.Map.TileToWorld(x, z);
			Vector3 world = new(tileWorld.X, start.Y, tileWorld.Z);
			if (!level.Discovery.IsRevealedAt(world))
			{
				hiddenPos = world;
			}
		}

		if (hiddenPos.HasValue)
		{
			EnemyBase hiddenEnemy = TestFactories.SpawnCombatMonster(level, hiddenPos.Value, "FogEnemy");
			await TestFactories.AwaitPhysicsFrames(runner, 2);
			AssertBool(player.PointerController.IsPickableEnemy(hiddenEnemy)).IsFalse();
		}

		// Closed and open doors: picking a revealed closed door navigates up and opens it;
		// picking the swung-open door leaf navigates and closes it again.
		Door testDoor = level.Floor.NavigationGates.FirstOrDefault(d =>
			d.Interactive != null
			&& d.Interactive.GetOffer(player.InteractionContext).IsActionable
			&& nav.TryFindTraversable(d.GlobalPosition, 0.5f, 3.5f, out _));
		AssertObject(testDoor).IsNotNull();

		testDoor.IsOpen = false;
		AssertBool(nav.TryFindTraversable(testDoor.GlobalPosition, 0.5f, 3.5f, out Vector3 doorSidePos)).IsTrue();
		TestFactories.PlaceAt(player, doorSidePos);
		await TestFactories.AwaitPhysicsUntil(
			runner,
			() => level.Discovery?.IsDoorRevealed(testDoor) == true
				&& player.PointerController.IsPickableInteractive(testDoor.Interactive),
			1f);

		Vector3 approachPos = doorSidePos;
		bool foundApproach = false;
		var approachCheck = new List<Vector2>();
		for (int x = 0; x < grid.Size.X && !foundApproach; x++)
		for (int z = 0; z < grid.Size.Y && !foundApproach; z++)
		{
			var cell = new Vector2I(x, z);
			if (grid.ClearanceAt(cell) < 0.7f) continue;
			Vector2 center = grid.CellCenter(cell);
			Vector3 world = new(center.X, doorSidePos.Y, center.Y);
			float dist = world.HorizontalDistanceTo(testDoor.GlobalPosition);
			if (dist is >= 2.8f and <= 5.0f && nav.TryFindPath(doorSidePos, world, 0.5f, approachCheck))
			{
				approachPos = world;
				foundApproach = true;
			}
		}

		if (foundApproach)
		{
			TestFactories.PlaceAt(player, approachPos);
			await TestFactories.AwaitPhysicsFrames(runner, 2);
		}

		Vector3 closedTarget = testDoor.GlobalPosition + Vector3.Up * 1.3f;
		Vector3 closedOrigin = closedTarget + new Vector3(0f, 8f, 6f);
		AssertObject(player.PointerController.PickInteractiveRayForTest(closedOrigin, (closedTarget - closedOrigin).Normalized()))
			.IsSame(testDoor.Interactive);

		player.PointerController.IssueInteract(testDoor.Interactive);
		await TestFactories.AwaitPhysicsUntil(runner, () => testDoor.IsOpen, 6f);
		AssertBool(testDoor.IsOpen).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => testDoor.Interactive.IsInteractive, 2f);

		var leafVisual = (VisualInstance3D)testDoor.Leaf;
		Vector3 openLeafTarget = leafVisual.GlobalTransform * leafVisual.GetAabb().GetCenter();
		Vector3 openLeafOrigin = openLeafTarget + new Vector3(0f, 8f, 6f);
		AssertObject(player.PointerController.PickInteractiveRayForTest(openLeafOrigin, (openLeafTarget - openLeafOrigin).Normalized()))
			.IsSame(testDoor.Interactive);

		player.PointerController.IssueInteract(testDoor.Interactive);
		await TestFactories.AwaitPhysicsUntil(runner, () => !testDoor.IsOpen, 6f);
		AssertBool(testDoor.IsOpen).IsFalse();
	}

	[TestCase]
	public async Task WasdOverrideAndConfusionWorkWithClickToMove()
	{
		var runner = TestFactories.LoadCombatHarness();
		using var scope = runner;
		CombatHarness harness = await TestFactories.SettleCombatHarness(runner, 4);
		Player player = harness.Player;
		player.InputComponent.DeviceEnabled = false;
		TestFactories.MovePracticeTargetAway(harness);

		// 1. WASD overrides click-to-move immediately.
		Vector3 start = player.GlobalPosition;
		player.PointerController.IssueGroundMove(start + Vector3.Right * 8f);
		await TestFactories.AwaitPhysicsFrames(runner, 8);
		AssertBool(player.PointerController.HasActiveOrder).IsTrue();
		float beforeOverrideX = player.GlobalPosition.X;
		AssertFloat(beforeOverrideX).IsGreater(start.X + 0.1f);

		player.InputComponent.InputDirection = Vector3.Left;
		await TestFactories.AwaitPhysicsFrames(runner, 1);
		AssertBool(player.PointerController.HasActiveOrder).IsFalse();

		player.InputComponent.InputDirection = Vector3.Left;
		await TestFactories.AwaitPhysicsFrames(runner, 15);
		AssertFloat(player.GlobalPosition.X).IsLess(beforeOverrideX);
		player.InputComponent.InputDirection = Vector3.Zero;
		await TestFactories.AwaitPhysicsFrames(runner, 2);

		// 2. Confusion deflects pointer steering rather than cancelling it.
		var confuse = new StateEffect { State = ActorState.Confused, Seconds = 5f };
		AssertBool(confuse.TryApply(player, default)).IsTrue();
		await TestFactories.AwaitPhysicsFrames(runner, 2);

		player.PointerController.IssueGroundMove(player.GlobalPosition + Vector3.Forward * 10f);
		bool sawDeflection = false;
		for (int i = 0; i < 45; i++)
		{
			await TestFactories.AwaitPhysicsFrames(runner, 1);
			Vector3 dir = player.InputComponent.InputDirection;
			if (dir != Vector3.Zero && Mathf.Abs(dir.X) > 0.05f)
			{
				sawDeflection = true;
				break;
			}
		}

		AssertBool(sawDeflection).IsTrue();
		AssertBool(player.PointerController.HasActiveOrder).IsTrue();

		// 3. Window focus loss (e.g. opening a DebugMenu popup) cancels walk and stops MovementComponent.
		player.PointerController.Notification((int)Node.NotificationWMWindowFocusOut);
		player.InputController.Notification((int)Node.NotificationWMWindowFocusOut);
		await TestFactories.AwaitPhysicsUntil(runner, () => player.MovementComponent.GroundSpeed < 0.05f, 1.5f);
		AssertBool(player.PointerController.HasActiveOrder).IsFalse();
		AssertBool(player.MovementComponent.TargetDirection == Vector3.Zero).IsTrue();
		AssertFloat(player.MovementComponent.GroundSpeed).IsLess(0.05f);
	}

	[TestCase]
	public async Task ClickToAttackMeleeApproachesAndStandStillAttacksInPlace()
	{
		var runner = TestFactories.LoadCombatHarness();
		using var scope = runner;
		CombatHarness harness = await TestFactories.SettleCombatHarness(runner, 4);
		Player player = harness.Player;
		player.InputComponent.DeviceEnabled = false;

		EnemyBase monster = TestFactories.SpawnHarnessMonster(harness, TestFactories.MinionScene, 5.5f);
		TestFactories.PrepareCombatMonster(monster);
		monster.HealthComponent.SetHealth(100f, 100f);
		await TestFactories.AwaitPhysicsFrames(runner, 2);

		player.PointerController.IssueEnemyAttack(monster, hold: true);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertBool(player.IsPerformingAction).IsFalse();
		AssertBool(player.PointerController.IsPrimaryHeld).IsFalse();

		await TestFactories.AwaitPhysicsUntil(runner, () => monster.HealthComponent.CurrentHealth < 100f, 5f);
		// A quick item pressed meanwhile leaves the held attack in place.
		player.InputComponent.DeviceEnabled = true;
		AssertBool(player.InputController.TryUseQuickSlot(0)).IsTrue();
		player.InputComponent.DeviceEnabled = false;
		AssertBool(player.PointerController.IsPrimaryHeld).IsTrue();
		player.PointerController.CancelOrder(clearHolds: true);
		await TestFactories.AwaitPhysicsUntil(runner, () => !player.IsPerformingAction, 2f);

		// Heavy/power attack on an out-of-reach melee enemy walks over first, then strikes.
		TestFactories.PlaceAt(player, Vector3.Zero);
		TestFactories.PlaceAt(monster, Vector3.Forward * 5.5f);
		monster.HealthComponent.SetHealth(100f, 100f);
		await TestFactories.AwaitPhysicsFrames(runner, 2);

		player.PointerController.IssueEnemySecondary(monster);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertBool(player.IsPerformingAction).IsFalse();
		await TestFactories.AwaitPhysicsUntil(runner, () => player.ActionGate.CurrentKind == ActorActionKind.SecondaryTechnique, 5f);
		await TestFactories.AwaitPhysicsUntil(runner, () => monster.HealthComponent.CurrentHealth < 100f, 2f);
		await TestFactories.AwaitPhysicsUntil(runner, () => !player.IsPerformingAction, 2f);

		Vector3 beforeStandStill = player.GlobalPosition;
		player.PointerController.IssueStandStillPrimaryAt(beforeStandStill + Vector3.Right * 10f);
		await TestFactories.AwaitPhysicsUntil(runner, () => player.IsPerformingAction, 1f);
		AssertFloat(player.MovementComponent.LookAtDirection.Dot(Vector3.Right)).IsGreater(0.9f);
		await TestFactories.AwaitPhysicsUntil(runner, () => !player.IsPerformingAction, 2f);
		AssertFloat(player.GlobalPosition.HorizontalDistanceTo(beforeStandStill)).IsLess(0.25f);
	}

	[TestCase]
	public async Task ClickToAttackRangedFiresFromRangeAndRejectsHiddenEnemies()
	{
		var runner = TestFactories.LoadCombatHarness();
		using var scope = runner;
		CombatHarness harness = await TestFactories.SettleCombatHarness(runner, 4);
		Player player = harness.Player;
		player.InputComponent.DeviceEnabled = false;

		AssertBool(harness.ExecuteCommand("equip", "res://scenes/items/weapons/crossbow.tres")).IsTrue();
		EnemyBase monster = TestFactories.SpawnHarnessMonster(harness, TestFactories.MinionScene, 8f);
		TestFactories.PrepareCombatMonster(monster);
		monster.HealthComponent.SetHealth(1000, 1000); // it must outlive the shots
		monster.Position = player.GlobalPosition + Vector3.Back * 8f;
		monster.ResetPhysicsInterpolation();
		await TestFactories.AwaitPhysicsFrames(runner, 2);

		Vector3 startPos = player.GlobalPosition;
		float startHp = monster.HealthComponent.CurrentHealth;
		player.PointerController.IssueEnemyAttack(monster);
		await TestFactories.AwaitPhysicsUntil(runner, () => monster.HealthComponent.CurrentHealth < startHp, 4f);
		AssertFloat(player.GlobalPosition.HorizontalDistanceTo(startPos)).IsLess(0.4f);

		// Ranged weapons fire in place even when the target is beyond weapon range (never walk into danger).
		await TestFactories.AwaitPhysicsUntil(runner, () => !player.IsPerformingAction, 2f);
		((RangedWeapon)player.Inventory.EquippedWeapon).Range = 3f;
		player.PointerController.IssueEnemyAttack(monster);
		await TestFactories.AwaitPhysicsUntil(runner, () => player.IsPerformingAction, 1f);
		AssertFloat(player.GlobalPosition.HorizontalDistanceTo(startPos)).IsLess(0.4f);
		await TestFactories.AwaitPhysicsUntil(runner, () => !player.IsPerformingAction, 2f);

		// Magic spells on secondary count as ranged and cast in place toward the clicked enemy.
		AssertBool(harness.ExecuteCommand("equip", "res://scenes/items/weapons/wand.tres")).IsTrue();
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		player.PointerController.IssueEnemySecondary(monster);
		await TestFactories.AwaitPhysicsUntil(runner, () => player.IsPerformingAction, 1f);
		AssertFloat(player.GlobalPosition.HorizontalDistanceTo(startPos)).IsLess(0.4f);
		await TestFactories.AwaitPhysicsUntil(runner, () => !player.IsPerformingAction, 2f);

		// Hidden, possessed, dead, and disguised mimic enemies must never be picked.
		AssertBool(player.PointerController.IsPickableEnemy(monster)).IsTrue();
		monster.Invisible = true;
		AssertBool(player.PointerController.IsPickableEnemy(monster)).IsFalse();
		monster.Invisible = false;
		monster.Possessed = true;
		AssertBool(player.PointerController.IsPickableEnemy(monster)).IsFalse();
		monster.Possessed = false;
		monster.HealthComponent.SetHealth(0f, 100f);
		AssertBool(player.PointerController.IsPickableEnemy(monster)).IsFalse();

		EnemyBase mimic = TestFactories.SpawnCombatMonster(harness.Arena, player.GlobalPosition + Vector3.Right * 4f, "Mimic",
			"res://scenes/enemies/mimic/chest_mimic.tscn");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertBool(mimic.IsConcealed).IsTrue();
		AssertBool(player.PointerController.IsPickableEnemy(mimic)).IsFalse();
	}

	[TestCase]
	public async Task ClickToInteractWalksAutoChannelsAndCancelsOnMove()
	{
		var runner = TestFactories.LoadCombatHarness();
		using var scope = runner;
		CombatHarness harness = await TestFactories.SettleCombatHarness(runner, 4);
		Player player = harness.Player;
		player.InputComponent.DeviceEnabled = false;
		TestFactories.MovePracticeTargetAway(harness);

		int commits = 0;
		var prop = new Node3D { Position = player.GlobalPosition + new Vector3(0f, 0.8f, -4.5f) };
		var interactive = new InteractiveComponent
		{
			Name = "TestInteractive",
			CollisionLayer = 16,
			CollisionMask = 0,
			Text = "Open",
			CommitHandler = (_, _) =>
			{
				commits++;
				return InteractionCommitResult.Success;
			}
		};
		interactive.OfferProvider = _ => new InteractionOffer(interactive, "open", "Open", 0.5f, 2.5f, InteractionPermission.None, interactive.StateRevision);
		interactive.AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = 0.6f } });
		prop.AddChild(interactive);
		harness.Arena.AddChild(prop);
		await TestFactories.AwaitPhysicsFrames(runner, 2);

		player.PointerController.IssueInteract(interactive);
		await TestFactories.AwaitPhysicsUntil(runner, () => player.InteractionComponent.IsActive, 4f);
		AssertBool(player.PointerController.IsAutoChanneling).IsTrue();

		await TestFactories.AwaitPhysicsUntil(runner, () => commits == 1, 3f);
		AssertBool(player.PointerController.IsAutoChanneling).IsFalse();

		// Move back and start a second channel, then cancel it with WASD.
		TestFactories.PlaceAt(player, Vector3.Zero);
		await TestFactories.AwaitPhysicsFrames(runner, 2);

		player.PointerController.IssueInteract(interactive);
		await TestFactories.AwaitPhysicsUntil(runner, () => player.InteractionComponent.IsActive, 4f);
		player.InputComponent.InputDirection = Vector3.Right;
		await TestFactories.AwaitPhysicsUntil(runner, () => !player.InteractionComponent.IsActive, 1f);
		AssertBool(player.PointerController.IsAutoChanneling).IsFalse();
		AssertInt(commits).IsEqual(1);

		// Invoking a HUD quick slot cancels an active pointer walk or interaction channel.
		player.InputComponent.DeviceEnabled = true;
		TestFactories.PlaceAt(player, Vector3.Zero);
		player.PointerController.IssueGroundMove(Vector3.Right * 6f);
		AssertBool(player.PointerController.HasActiveOrder).IsTrue();
		AssertBool(player.InputController.TryUseQuickSlot(0)).IsTrue();
		AssertBool(player.PointerController.HasActiveOrder).IsFalse();
		player.InputComponent.DeviceEnabled = false;
	}

	[TestCase]
	public async Task CursorAimDrivesSecondaryClassMoveDodgeAndCameraZoom()
	{
		var runner = TestFactories.LoadCombatHarness();
		using var scope = runner;
		CombatHarness harness = await TestFactories.SettleCombatHarness(runner, 4);
		Player player = harness.Player;
		player.InputComponent.DeviceEnabled = false;
		TestFactories.MovePracticeTargetAway(harness);

		// Secondary faces cursor target.
		player.PointerController.IssueSecondaryAt(player.GlobalPosition + Vector3.Left * 6f);
		await TestFactories.AwaitPhysicsUntil(runner, () => player.IsPerformingAction, 1f);
		AssertFloat(player.MovementComponent.LookAtDirection.Dot(Vector3.Left)).IsGreater(0.9f);
		await TestFactories.AwaitPhysicsUntil(runner, () => !player.IsPerformingAction, 3f);

		// The Knight's charge runs toward the cursor, also with a movement key held.
		player.ClassAction.Action = TestFactories.Load<ClassAction>("res://scenes/player/classes/actions/charge/shield_charge_action.tres");
		Vector3 from = player.GlobalPosition;
		player.PointerController.IssueClassActionAt(from + Vector3.Back * 6f);
		player.InputComponent.InputDirection = Vector3.Left;
		await TestFactories.AwaitPhysicsUntil(runner, () => player.AttackController.IsTravelling, 1f);
		player.InputComponent.InputDirection = Vector3.Zero;
		await TestFactories.AwaitPhysicsUntil(runner, () => player.GlobalPosition.Z > from.Z + 3f, 2f);
		AssertFloat((player.GlobalPosition - from).Normalized().Dot(Vector3.Back)).IsGreater(0.9f);
		await TestFactories.AwaitPhysicsUntil(runner, () => !player.IsPerformingAction, 2f);

		// Neutral dodge uses cursor aim when standing still, while WASD still wins.
		player.InputController.RequireFreshInput();
		player.PointerController.SetCursorAimForTest(player.GlobalPosition + Vector3.Right * 6f);
		AssertFloat(player.InputController.GetDodgeDirection().Dot(Vector3.Right)).IsGreater(0.9f);

		player.InputComponent.InputDirection = Vector3.Forward;
		AssertFloat(player.InputController.GetDodgeDirection().Dot(Vector3.Forward)).IsGreater(0.9f);
		player.InputComponent.InputDirection = Vector3.Zero;

		// Camera scroll-wheel zoom clamps to [MinSize, MaxSize].
		GameCameraRig cameraRig = harness.Arena.GetNode<GameCameraRig>("GameCamera");
		player.InputComponent.DeviceEnabled = true;
		float startSize = cameraRig.Camera.Size;
		cameraRig._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.WheelUp, Pressed = true });
		AssertFloat(cameraRig.Camera.Size).IsLess(startSize);

		for (int i = 0; i < 30; i++)
		{
			cameraRig._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.WheelUp, Pressed = true });
		}
		AssertFloat(cameraRig.Camera.Size).IsEqualApprox(cameraRig.Profile.MinSize, 0.01f);

		for (int i = 0; i < 40; i++)
		{
			cameraRig._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.WheelDown, Pressed = true });
		}
		AssertFloat(cameraRig.Camera.Size).IsEqualApprox(cameraRig.Profile.MaxSize, 0.01f);
	}

	[TestCase]
	public async Task HoverOutlineHighlightsEnemiesInRedAndInteractivesInWhite()
	{
		var runner = TestFactories.LoadCombatHarness();
		using var scope = runner;
		CombatHarness harness = await TestFactories.SettleCombatHarness(runner, 4);
		Player player = harness.Player;
		player.InputComponent.DeviceEnabled = false;

		EnemyBase monster = TestFactories.SpawnHarnessMonster(harness, TestFactories.MinionScene, 5.5f);
		TestFactories.PrepareCombatMonster(monster);
		Chest chest = TestFactories.Load<PackedScene>("res://scenes/props/chest.tscn").Instantiate<Chest>();
		chest.Position = player.GlobalPosition + new Vector3(-3f, 0f, -3f);
		harness.Arena.AddChild(chest);
		await TestFactories.AwaitPhysicsFrames(runner, 2);

		// Hovering a hostile enemy creates marked 2-pass stencil outline meshes in warning red.
		player.PointerController.SetHoverForTest(enemy: monster);
		AssertInt(player.PointerFeedback.ActiveOutlineCount).IsGreater(0);
		AssertBool(player.PointerFeedback.ActiveOutlineColor == GamePalette.WarningUnblockable).IsTrue();
		List<Node> enemyOutlines = FindOutlineHelpers(monster).ToList();
		AssertInt(enemyOutlines.Count).IsEqual(player.PointerFeedback.ActiveOutlineCount);
		foreach (Node outline in enemyOutlines)
		{
			AssertBool(VisualHelper.IsHelper(outline)).IsTrue();
			var maskMat = (outline as MeshInstance3D)?.MaterialOverride as ShaderMaterial;
			AssertObject(maskMat).IsNotNull();
			AssertInt(maskMat.RenderPriority).IsEqual(FloorDiscovery.AboveFogRenderPriority + 1);
			var shellMat = maskMat.NextPass as ShaderMaterial;
			AssertObject(shellMat).IsNotNull();
			AssertInt(shellMat.RenderPriority).IsEqual(FloorDiscovery.AboveFogRenderPriority + 2);
		}

		// Switching hover to a chest removes the enemy outline immediately and outlines the chest in white.
		player.PointerController.SetHoverForTest(interactive: chest.Interactive);
		AssertInt(FindOutlineHelpers(monster).Count).IsEqual(0);
		AssertInt(player.PointerFeedback.ActiveOutlineCount).IsGreater(0);
		AssertBool(player.PointerFeedback.ActiveOutlineColor == GamePalette.FeedKeyword).IsTrue();
		AssertInt(FindOutlineHelpers(chest).Count).IsEqual(player.PointerFeedback.ActiveOutlineCount);

		// Hovering a door outlines its leaf mesh in white.
		Door door = TestFactories.Load<PackedScene>("res://scenes/props/door.tscn").Instantiate<Door>();
		door.Position = player.GlobalPosition + new Vector3(3f, 0f, -3f);
		harness.Arena.AddChild(door);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		player.PointerController.SetHoverForTest(interactive: door.Interactive);
		AssertInt(FindOutlineHelpers(chest).Count).IsEqual(0);
		AssertInt(player.PointerFeedback.ActiveOutlineCount).IsGreater(0);
		AssertBool(player.PointerFeedback.ActiveOutlineColor == GamePalette.FeedKeyword).IsTrue();
		AssertInt(FindOutlineHelpers(door.Leaf).Count).IsEqual(player.PointerFeedback.ActiveOutlineCount);

		// Clearing hover removes all outline helpers synchronously.
		player.PointerController.SetHoverForTest();
		AssertInt(player.PointerFeedback.ActiveOutlineCount).IsEqual(0);
		AssertInt(FindOutlineHelpers(door.Leaf).Count).IsEqual(0);
		AssertInt(FindOutlineHelpers(chest).Count).IsEqual(0);

		// Pausing clears an active outline cleanly.
		player.PointerController.SetHoverForTest(enemy: monster);
		AssertInt(player.PointerFeedback.ActiveOutlineCount).IsGreater(0);
		player.PointerFeedback.Notification((int)Node.NotificationPaused);
		AssertInt(player.PointerFeedback.ActiveOutlineCount).IsEqual(0);
		AssertInt(FindOutlineHelpers(monster).Count).IsEqual(0);
	}

	private static Godot.Collections.Array<Node> FindOutlineHelpers(Node root) =>
		root.FindChildren("*_HoverOutline", nameof(MeshInstance3D), true, false);
}