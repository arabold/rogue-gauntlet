namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// What keeps a hero from shooting a gatekeeper from afar: those without a rush have an attack that crosses the room.
/// </summary>
[TestSuite, RequireGodotRuntime]
public class GatekeeperRoomTest
{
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
