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
	/// The way in lets the hero enter, falls shut behind them and stays shut while they fight, but never holds a hero who got
	/// out another way. The way out stays sealed, and no teleport lands behind it, until the gatekeeper dies.
	/// </summary>
	[TestCase]
	public async Task DoorsHoldTheHeroUntilTheGatekeeperDies()
	{
		using var runner = TestFactories.LoadScene("res://scenes/main/main.tscn");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		var level = runner.Scene().GetNode<Level>("Level");
		var run = new RunState(12345);
		level.ConfigureGeneration(run, TestFactories.GarrisonGatekeeperDepth, null, null);
		level.Generate();
		// A run saved in mid-fight, its way in standing open, starts over with the same rules.
		level.Floor.Rooms.Single(region => region.WayOut != null).Doors.ForEach(door => door.Open());
		var saved = level.CaptureFloorDeltas();
		level.ConfigureGeneration(run, TestFactories.GarrisonGatekeeperDepth, saved.Items, saved.Exploration);
		level.Generate();
		var enemies = level.FindChildren("*", "", true, false).OfType<EnemyBase>().ToList();
		foreach (var enemy in enemies) enemy.EnemyBehaviorComponent.AIEnabled = false;
		var boss = enemies.Single(enemy => enemy.GetMeta("persistent_id", "").AsString() == level.Encounters.GatekeeperId);
		var hero = level.GetTree().GetNodesInGroup("player").OfType<Player>().Single();
		hero.InputController.SetPhysicsProcess(false);
		var room = level.Floor.Rooms.Single(region => region.WayOut != null);
		var (wayOut, wayIn) = (room.WayOut, room.Doors.Single(door => door != room.WayOut));
		var exitRoom = level.Floor.Rooms.Single(region => region.SlotId == "exit");
		bool ExitAccessible() => exitRoom.Tiles.Any(level.Floor.FreelyAccessibleTiles().Contains);
		var hallway = level.Floor.Arrival.GlobalPosition;
		// From the doorway toward the middle of the room.
		var inward = (boss.GlobalPosition - wayIn.GlobalPosition) with { Y = 0 };

		AssertBool(wayOut.IsSealed && !wayOut.IsOpen).IsTrue();
		AssertBool(wayOut.SealVisual.Visible).OverrideFailureMessage("nothing shows what holds the way out").IsTrue();
		AssertBool(wayIn.IsSealed).OverrideFailureMessage("a reload locked the hero out").IsFalse();
		AssertBool(ExitAccessible()).OverrideFailureMessage("a teleport could land behind the sealed way out").IsFalse();

		// The hero opens the way in and stands in it: it waits for them.
		TestFactories.PlaceAt(hero, wayIn.GlobalPosition + inward.Normalized() * 2.5f);
		wayIn.Open();
		await TestFactories.AwaitPhysicsSeconds(runner, 1);
		AssertBool(wayIn.IsOpen && !wayIn.IsSealed).OverrideFailureMessage("the door must not shut on the hero").IsTrue();

		TestFactories.PlaceAt(hero, wayIn.GlobalPosition + inward.Normalized() * 6);
		await TestFactories.AwaitPhysicsUntil(runner, () => wayIn.IsSealed && !wayIn.IsOpen, 1);

		// Out by teleport: no longer sealed, so the hero may come back, but shut, so nobody shoots in from afar.
		TestFactories.PlaceAt(hero, hallway);
		await TestFactories.AwaitPhysicsUntil(runner, () => !wayIn.IsSealed, 1);
		wayIn.Open();
		await TestFactories.AwaitPhysicsUntil(runner, () => !wayIn.IsOpen, 1);
		AssertBool(wayIn.IsSealed).IsFalse();

		TestFactories.PlaceAt(hero, wayIn.GlobalPosition + inward.Normalized() * 6);
		await TestFactories.AwaitPhysicsUntil(runner, () => wayIn.IsSealed, 1);
		boss.HealthComponent.TakeDamage(100000);
		await TestFactories.AwaitPhysicsUntil(runner, () => wayOut.IsOpen, 5);
		AssertBool(wayIn.IsSealed || wayOut.IsSealed).IsFalse();
		await TestFactories.AwaitPhysicsSeconds(runner, wayOut.SwingSeconds + .2f);
		AssertBool(wayOut.SealVisual.Visible).OverrideFailureMessage("the seal never broke").IsFalse();
		foreach (var leaf in new[] { wayOut.Leaf, wayOut.SecondLeaf })
			AssertFloat(wayOut.ToLocal(leaf.ToGlobal(Vector3.Right)).Z).OverrideFailureMessage($"{leaf.GetParent().Name} opens into the fight").IsLess(-.9f);
		AssertBool(ExitAccessible()).OverrideFailureMessage("the way out leads nowhere").IsTrue();

		// The same floor on a later visit, its gatekeeper dead: nothing is sealed.
		level.Generate();
		AssertBool(level.Floor.Rooms.SelectMany(region => region.Doors).Any(door => door.IsSealed)).IsFalse();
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
