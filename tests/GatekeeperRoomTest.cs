namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The fight for the way out: the doors that hold the hero in the room, and what keeps them from shooting a gatekeeper from
/// afar, for those without a rush have an attack that crosses the room.
/// </summary>
[TestSuite, RequireGodotRuntime]
public class GatekeeperRoomTest
{
	/// <summary>
	/// The way in slams shut on the hero's heels, a monster in the doorway or not, and neither walking nor a teleport gets them
	/// out until the gatekeeper dies; then it is an ordinary door. The way out opens in a cutscene that shows its front, whichever way the player looks.
	/// </summary>
	[TestCase]
	public async Task DoorsHoldTheHeroUntilTheGatekeeperDies()
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var scope = runner;
		TestFactories.Regenerate(level, 12345, TestFactories.GarrisonGatekeeperDepth);
		// A run saved in mid-fight, its way in standing open, starts over with the same rules.
		level.Floor.Rooms.Single(region => region.WayOut != null).Doors.ForEach(door => door.Open());
		var saved = level.CaptureFloorDeltas();
		level.ConfigureGeneration(level.Run, TestFactories.GarrisonGatekeeperDepth, saved.Items, saved.Exploration);
		level.Generate();
		var enemies = TestFactories.Monsters(level);
		foreach (var enemy in enemies) enemy.EnemyBehaviorComponent.AIEnabled = false;
		var boss = TestFactories.Gatekeeper(level);
		var hero = level.GetTree().GetNodesInGroup("player").OfType<Player>().Single();
		hero.InputController.SetPhysicsProcess(false);
		var room = level.Floor.Rooms.Single(region => region.WayOut != null);
		var (wayOut, wayIn) = (room.WayOut, room.Doors.Single(door => door != room.WayOut));
		var exitRoom = level.Floor.Rooms.Single(region => region.SlotId == "exit");
		bool ExitAccessible() => exitRoom.Tiles.Any(level.Floor.FreelyAccessibleTiles().Contains);
		var hallway = level.Floor.Arrival.GlobalPosition;

		AssertBool(wayOut.IsSealed && !wayOut.IsOpen).IsTrue();
		AssertBool(wayOut.SealVisual.Visible).OverrideFailureMessage("nothing shows what holds the way out").IsTrue();
		AssertBool(wayIn.IsSealed).OverrideFailureMessage("a reload locked the hero out").IsFalse();
		AssertBool(ExitAccessible()).OverrideFailureMessage("a teleport could land behind the sealed way out").IsFalse();

		// Open for a hero outside who stays near, shut once they walk away.
		TestFactories.PlaceAt(hero, wayIn.GlobalPosition - wayIn.GlobalBasis.Z.Normalized() * 2);
		wayIn.Open();
		await TestFactories.AwaitPhysicsSeconds(runner, 1);
		AssertBool(wayIn.IsOpen && !wayIn.IsSealed).OverrideFailureMessage("the door must wait for the hero").IsTrue();
		TestFactories.PlaceAt(hero, hallway);
		await TestFactories.AwaitPhysicsUntil(runner, () => !wayIn.IsOpen, 1);
		AssertBool(wayIn.IsSealed).IsFalse();

		// One step inside: sealed at once, though a minion stands in the doorway, and nothing gets the hero back out.
		var minion = enemies.First(enemy => enemy != boss);
		wayIn.Open();
		TestFactories.PlaceAt(minion, wayIn.GlobalPosition);
		TestFactories.PlaceAt(hero, wayIn.GlobalPosition + wayIn.GlobalBasis.Z.Normalized() * 1.2f);
		await TestFactories.AwaitPhysicsFrames(runner, 3);
		AssertBool(wayIn.IsSealed && !wayIn.IsOpen && !wayIn.Collision.Disabled).OverrideFailureMessage("the way in does not bar the hero at once").IsTrue();
		using var rng = new RandomNumberGenerator { Seed = 7 };
		for (int i = 0; i < 10; i++)
		{
			AssertBool(level.Floor.TryPickRandomFreePosition(hero.GlobalPosition, rng, out var landing)).IsTrue();
			AssertBool(room.Tiles.Contains(level.Floor.Map.WorldToTile(landing))).OverrideFailureMessage("a teleport leaves the fight").IsTrue();
		}
		await TestFactories.AwaitPhysicsSeconds(runner, 1);
		AssertBool(wayIn.IsSealed && !wayIn.IsOpen).IsTrue();
		AssertFloat(Mathf.Abs(wayIn.ToLocal(minion.GlobalPosition).Z)).OverrideFailureMessage("the minion is stuck in the door").IsGreater(.5f);

		// It cannot be killed, nor the doors move, before its entrance is over.
		level.Encounters.Entrance.Skip();
		await TestFactories.AwaitPhysicsUntil(runner, () => !level.GetTree().Paused, 2);

		// The gatekeeper falls while the player looks at the back of the way out: once the death has played out, the game
		// stops and the camera shows its front as it opens.
		TestFactories.PlaceAt(hero, wayOut.GlobalPosition + wayOut.GlobalBasis.Z.Normalized() * 8);
		var camera = TestFactories.Load<PackedScene>("res://scenes/main/camera/game_camera.tscn").Instantiate<GameCameraRig>();
		level.AddChild(camera);
		camera.Camera.MakeCurrent();
		var front = wayOut.GlobalBasis.Z.Normalized();
		float Facing() => camera.PhantomCamera.GlobalBasis.Z.Horizontal().Normalized().Dot(front);
		camera.PhantomCamera.GlobalBasis = new Basis(Vector3.Up, camera.PhantomCamera.GlobalBasis.Z.Horizontal().SignedAngleTo(-front, Vector3.Up))
			* camera.PhantomCamera.GlobalBasis;
		var tree = level.GetTree();
		boss.HealthComponent.TakeDamage(100000);
		await TestFactories.AwaitPhysicsSeconds(runner, 1);
		AssertBool(wayOut.IsSealed && !tree.Paused).OverrideFailureMessage("the way out took the stage from the death").IsTrue();
		AssertBool(wayIn.IsSealed).IsFalse();
		wayIn.Open();
		AssertFloat(Facing()).IsLess(-.9f);

		await TestFactories.AwaitPhysicsUntil(runner, () => tree.Paused, 4);
		var stood = hero.GlobalPosition;
		await TestFactories.AwaitPhysicsUntil(runner, () => wayOut.IsOpen, 3);
		AssertBool(tree.Paused).OverrideFailureMessage("the way out opened unseen").IsTrue();
		AssertFloat(Facing()).OverrideFailureMessage("the camera shows the back of the way out").IsGreater(.9f);
		await TestFactories.AwaitPhysicsUntil(runner, () => !tree.Paused, 4);
		AssertBool(wayIn.IsOpen).OverrideFailureMessage("the way in is no ordinary door after the fight").IsTrue();
		AssertVector(hero.GlobalPosition).IsEqualApprox(stood, Vector3.One * .05f);
		AssertFloat(Facing()).OverrideFailureMessage("the player's own view did not come back").IsLess(-.9f);
		AssertBool(wayOut.SealVisual.Visible).OverrideFailureMessage("the seal never broke").IsFalse();
		foreach (var leaf in new[] { wayOut.Leaf, wayOut.SecondLeaf })
			AssertFloat(wayOut.ToLocal(leaf.ToGlobal(Vector3.Right)).Z).OverrideFailureMessage($"{leaf.GetParent().Name} opens into the fight").IsLess(-.9f);
		AssertBool(ExitAccessible()).OverrideFailureMessage("the way out leads nowhere").IsTrue();
	}

	/// <summary>A hero who stays out of the gatekeeper's reach is struck all the same; the Warden's chain also drags them in.</summary>
	[TestCase("res://scenes/enemies/forsaken_warden/forsaken_warden.tscn", "Jailer's Chain", 11f, 4f)]
	[TestCase("res://scenes/enemies/golem/stone_golem.tscn", "Hurl Boulder", 15f, 0f)]
	[TestCase("res://scenes/enemies/demon/demon.tscn", "Hellfire Wave", 15f, 0f)]
	public async Task ThrownAttacksReachAHeroAcrossTheRoom(string scene, string attack, float distance, float pulled)
	{
		using var runner = TestFactories.LoadCombatHarness();
		var (harness, boss) = await TestFactories.StageMonsterWithAction(runner, scene, attack, distance);
		var hero = harness.Player;
		float health = hero.HealthComponent.CurrentHealth;

		AssertBool(boss.EnemyBehaviorComponent.TryAttack()).OverrideFailureMessage($"{attack} must start at {distance} m").IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => hero.HealthComponent.CurrentHealth < health, 5);
		await TestFactories.AwaitPhysicsSeconds(runner, .8f);

		AssertFloat(distance - hero.GlobalPosition.DistanceTo(boss.GlobalPosition)).IsGreaterEqual(pulled - .5f);
	}
}
