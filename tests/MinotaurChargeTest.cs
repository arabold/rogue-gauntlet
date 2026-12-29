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

	/// <summary>A rush strikes with the body: the blow lands once the runner is on the hero, not at an arm's reach ahead of it.</summary>
	[TestCase(Minotaur, "charge", 9f, "minotaur", 2.4f)]
	[TestCase("res://scenes/enemies/werewolf/werewolf.tscn", "Pounce", 6f, "werewolf", 2.2f)]
	public async Task ARushCrashesIntoTheHeroWhenTheBodiesMeet(string scene, string action, float distance, string crashName, float touching)
	{
		using var runner = TestFactories.LoadCombatHarness();
		var (harness, monster) = await TestFactories.StageMonsterWithAction(runner, scene, action, distance);
		var player = harness.Player;
		var crash = TestFactories.Load<LandedBlow>($"res://scenes/effects/combat/landed_blows/{crashName}_crash.tres");
		float gap = float.PositiveInfinity;
		int crashes = 0;
		void Land(in CombatContactFeedback contact)
		{
			if (contact.Context.OwnerNode == monster && float.IsInfinity(gap))
				gap = new Vector2(player.GlobalPosition.X - monster.GlobalPosition.X, player.GlobalPosition.Z - monster.GlobalPosition.Z).Length();
		}
		void Hear(SoundCueProfile cue, Node source, Vector3 position) => crashes += cue == crash.Cue ? 1 : 0;
		SignalBus.CombatContactResolved += Land;
		SignalBus.Instance.WorldSoundEmitted += Hear;
		try
		{
			AssertBool(monster.EnemyBehaviorComponent.TryAttack()).OverrideFailureMessage("the rush must start").IsTrue();
			await TestFactories.AwaitPhysicsUntil(runner, () => !monster.AttackController.IsAttacking, 4);
		}
		finally
		{
			SignalBus.CombatContactResolved -= Land;
			SignalBus.Instance.WorldSoundEmitted -= Hear;
		}
		AssertFloat(gap).IsLess(touching);
		AssertInt(crashes).IsEqual(1);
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
