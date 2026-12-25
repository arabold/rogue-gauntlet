namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The gatekeepers' rooms and what keeps a hero from shooting from afar in them: each stands in its own room with its back
/// to the far end, which the camera always sees, and those without a rush have an attack that crosses the room.
/// </summary>
[TestSuite, RequireGodotRuntime]
public class GatekeeperRoomTest
{
	/// <summary>Every realm's gatekeeper waits in its realm's room, facing the camera's side, where the way in opens.</summary>
	[TestCase]
	public async Task GatekeepersWaitInTheirOwnRoomFacingTheWayIn()
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var scope = runner;
		var generator = level.MapGenerator;
		foreach (var realm in generator.Atlas.Realms)
		for (ulong seed = 1; seed <= 2; seed++)
		{
			TestFactories.Regenerate(level, seed, generator.Atlas.LastDepthOf(realm));
			string label = $"{realm.Id} seed {seed}";
			AssertBool(generator.Floor.GatekeeperSite.HasValue).OverrideFailureMessage($"{label}: no site").IsTrue();
			var site = generator.Floor.GatekeeperSite.Value;
			var room = generator.Floor.Rooms[generator.Floor.RoomIdAt(site.Origin)];
			AssertString(room.TypeId).OverrideFailureMessage(label).IsEqual(realm.GatekeeperRoom.Id);
			AssertFloat((-site.Basis.Z).Dot(new Vector3(1, 0, 1).Normalized())).OverrideFailureMessage($"{label}: its back is to the camera").IsGreater(.5f);
		}
	}

	/// <summary>A hero who stays out of the gatekeeper's reach is struck all the same; the Warden's chain also drags them in.</summary>
	[TestCase("res://scenes/enemies/forsaken_warden/forsaken_warden.tscn", "Jailer's Chain", 11f, 4f)]
	[TestCase("res://scenes/enemies/golem/stone_golem.tscn", "Hurl Boulder", 15f, 0f)]
	[TestCase("res://scenes/enemies/demon/demon.tscn", "Hellfire Wave", 15f, 0f)]
	public async Task ThrownAttacksReachAHeroAcrossTheRoom(string scene, string attack, float distance, float pulled)
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		TestFactories.MovePracticeTargetAway(harness);
		var hero = harness.Player;
		hero.InputController.SetPhysicsProcess(false);
		var boss = TestFactories.Load<PackedScene>(scene).Instantiate<EnemyBase>();
		var combat = TestFactories.UsePrivateCombatProfile(boss);
		combat.Actions = [.. combat.Actions.Where(action => action.ResourceName == attack)];
		boss.EnemyBehaviorComponent.AIEnabled = false;
		boss.Position = hero.Position + Vector3.Back * distance;
		runner.Scene().AddChild(boss);
		boss.MovementComponent.SetLookAtDirection(hero.GlobalPosition - boss.GlobalPosition);
		boss.EnemyBehaviorComponent.SetTarget(hero);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertBool(boss.DefinitionValid).IsTrue();
		float health = hero.HealthComponent.CurrentHealth;

		AssertBool(boss.EnemyBehaviorComponent.TryAttack()).OverrideFailureMessage($"{attack} must start at {distance} m").IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => hero.HealthComponent.CurrentHealth < health, 5);
		await TestFactories.AwaitPhysicsSeconds(runner, .8f);

		AssertFloat(distance - hero.GlobalPosition.DistanceTo(boss.GlobalPosition)).IsGreaterEqual(pulled - .5f);
	}
}
