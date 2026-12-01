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
	public async Task ItsCleaveBurnsAndItCallsAtMostTwoImpsThatLeaveWithIt()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var hero = harness.Player;
		var demon = TestFactories.SpawnHarnessMonster(harness, DemonScene, 3.5f);
		AssertBool(demon.DefinitionValid).IsTrue();
		hero.HealthComponent.SetHealth(400, 400);
		hero.HurtBoxComponent.Armor = 0;
		hero.MovementComponent.SetLookAtDirection(Vector3.Forward);
		demon.MovementComponent.SetLookAtDirection(Vector3.Back);
		await TestFactories.AwaitPhysicsFrames(runner);

		// Its call comes first while it is ready, and brings two imps.
		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => Imps(harness).Length == 2, 2.5f);
		foreach (var imp in Imps(harness))
		{
			AssertBool(imp.DefinitionValid).IsTrue();
			imp.EnemyBehaviorComponent.AIEnabled = false;
		}
		await TestFactories.AwaitPhysicsUntil(runner, () => demon.EnemyBehaviorComponent.CurrentAction == EnemyAction.None, 2);

		float health = hero.HealthComponent.CurrentHealth;
		AssertBool(demon.EnemyBehaviorComponent.TryAttack()).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => hero.HealthComponent.CurrentHealth < health, 2);
		AssertBool(hero.Burning).IsTrue();

		// One imp falls; the next call, from beyond the cleave's reach, brings one back and never a third.
		var fallen = Imps(harness)[0];
		fallen.HealthComponent.TakeDamage(fallen.HealthComponent.MaxHealth);
		await TestFactories.AwaitPhysicsUntil(runner, () => demon.EnemyBehaviorComponent.CurrentAction == EnemyAction.None, 2);
		TestFactories.PlaceAt(demon, hero.GlobalPosition + Vector3.Forward * 6);
		await TestFactories.AwaitPhysicsUntil(runner, () => harness.ExecuteCommand("monster_attack"), 12);
		await TestFactories.AwaitPhysicsUntil(runner, () => LivingImps(harness) == 2, 2.5f);
		await TestFactories.AwaitPhysicsUntil(runner, () => demon.EnemyBehaviorComponent.CurrentAction == EnemyAction.None, 2);
		AssertInt(LivingImps(harness)).IsEqual(2);

		demon.HealthComponent.TakeDamage(demon.HealthComponent.MaxHealth);
		await TestFactories.AwaitPhysicsUntil(runner, () => Imps(harness).Length == 0, 2);
	}

	private static EnemyBase[] Imps(CombatHarness harness) => harness.Arena.GetChildren().OfType<EnemyBase>()
		.Where(enemy => enemy.SceneFilePath == SummonedImpScene && !enemy.IsQueuedForDeletion()).ToArray();

	private static int LivingImps(CombatHarness harness) => Imps(harness).Count(imp => !imp.IsDead);
}