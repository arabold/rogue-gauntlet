namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The Horned Demon, a Cathedral brute: its greatsword cleave sets the hero burning, and it calls up to two imps that
/// leave when it dies.
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class DemonTest
{
	private const string DemonScene = "res://scenes/enemies/demon/demon.tscn";
	private const string SummonedImpScene = "res://scenes/enemies/demon/imp_summoned.tscn";

	[TestCase]
	public async Task ItsCleaveBurnsAndItCallsImpsThatLeaveWithIt()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var hero = harness.Player;
		var demon = TestFactories.SpawnHarnessMonster(harness, DemonScene, 3.5f);
		TestFactories.FaceOff(harness, demon);
		await TestFactories.AwaitPhysicsFrames(runner);

		// Its call comes first while it is ready, and brings two imps.
		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => Imps(harness).Length == 2, 2.5f);
		foreach (var imp in Imps(harness))
		{
			AssertBool(imp.DefinitionValid).IsTrue();
			AssertFloat((-imp.GlobalBasis.Z).Dot((hero.GlobalPosition - imp.GlobalPosition).Horizontal().Normalized())).IsGreater(.99f);
			AssertBool(imp.EnemyBehaviorComponent.TryAttack()).IsFalse();
			imp.EnemyBehaviorComponent.AIEnabled = false;
		}
		await TestFactories.AwaitPhysicsUntil(runner, () => demon.EnemyBehaviorComponent.CurrentAction == EnemyAction.None, 2);

		float health = hero.HealthComponent.CurrentHealth;
		AssertBool(demon.EnemyBehaviorComponent.TryAttack()).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => hero.HealthComponent.CurrentHealth < health, 2);
		AssertBool(hero.Burning).IsTrue();

		// The summon's cap and refill are SummonSpell's, covered by MedusaTest; its imps leave with it.
		demon.DeathComponent.Disintegration.RemainSeconds = 0;
		demon.HealthComponent.TakeDamage(demon.HealthComponent.MaxHealth);
		await TestFactories.AwaitPhysicsUntil(runner, () => Imps(harness).Length == 0, 2);
		// It burns away once it has fallen.
		await TestFactories.AwaitPhysicsUntil(runner, () => !GodotObject.IsInstanceValid(demon), 10);
	}

	private static EnemyBase[] Imps(CombatHarness harness) => harness.Arena.GetChildren().OfType<EnemyBase>()
		.Where(enemy => enemy.SceneFilePath == SummonedImpScene && !enemy.IsQueuedForDeletion()).ToArray();
}