namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The minotaur's charge through the real gatekeeper in the combat harness: a charge that reaches the hero hits it and
/// knocks it back, and one the hero sidesteps runs on into the wall behind and leaves the minotaur staggered.
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class MinotaurChargeTest
{
	private const string Minotaur = "res://scenes/enemies/minotaur/minotaur.tscn";

	[TestCase]
	public async Task ChargeThatReachesTheHeroHitsAndKnocksItBack()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var (harness, minotaur) = await TestFactories.StageMonsterWithAction(runner, Minotaur, "charge", 9);
		var player = harness.Player;
		float health = player.HealthComponent.CurrentHealth;
		Vector3 heroStart = player.GlobalPosition, minotaurStart = minotaur.GlobalPosition;
		AssertBool(minotaur.EnemyBehaviorComponent.TryAttack()).OverrideFailureMessage("the charge must start").IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => !minotaur.AttackController.IsAttacking, 4);
		AssertFloat(player.HealthComponent.CurrentHealth).IsLess(health);
		// The charge runs toward -Z (from behind the hero), so the knockback carries the hero on along -Z.
		AssertFloat(heroStart.Z - player.GlobalPosition.Z).IsGreater(1);
		AssertFloat(minotaurStart.Z - minotaur.GlobalPosition.Z).IsGreater(5);
		AssertBool(minotaur.ActionGate.IsStaggered).IsFalse();
	}

	[TestCase]
	public async Task SidesteppedChargeRunsIntoTheWallAndStaggers()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var (harness, minotaur) = await TestFactories.StageMonsterWithAction(runner, Minotaur, "charge", 8);
		var player = harness.Player;
		var wall = new StaticBody3D { CollisionLayer = 2, Position = player.Position + new Vector3(0, 2.5f, -3) };
		wall.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(14, 5, 0.4f) } });
		runner.Scene().AddChild(wall);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		float health = player.HealthComponent.CurrentHealth;
		AssertBool(minotaur.EnemyBehaviorComponent.TryAttack()).OverrideFailureMessage("the charge must start").IsTrue();
		// Wait for the run to start along the locked lane, then step out of it.
		await TestFactories.AwaitPhysicsUntil(runner, () => minotaur.AttackController.Phase == ActorActionPhase.Active, 3);
		player.GlobalPosition += Vector3.Right * 5;
		player.ResetPhysicsInterpolation();
		// A charge into a wall staggers the minotaur.
		await TestFactories.AwaitPhysicsUntil(runner, () => minotaur.ActionGate.IsStaggered, 3);
		AssertBool(minotaur.AttackController.IsAttacking).IsFalse();
		AssertFloat(player.HealthComponent.CurrentHealth).IsEqual(health);
		AssertFloat(minotaur.GlobalPosition.Z - wall.GlobalPosition.Z).IsLess(2);
	}
}
