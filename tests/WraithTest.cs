namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>The wraith's scythe sweep drains: each unblocked blow heals it by its share of the damage dealt; defending starves it.</summary>
[TestSuite]
[RequireGodotRuntime]
public class WraithTest
{
	private const string Wraith = "res://scenes/enemies/undead/wraith.tscn";

	[TestCase]
	public async Task AHurtWraithHealsByItsShareOfTheDamageItsSweepDeals()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var wraith = TestFactories.SpawnHarnessMonster(harness, Wraith, 2);
		await TestFactories.AwaitPhysicsFrames(runner);
		var health = wraith.HealthComponent;
		health.TakeDamage(health.MaxHealth / 2);
		float before = health.CurrentHealth;
		// What the hero's hurtbox actually took, after its armor: the drain feeds on that, not on the rolled blow.
		float dealt = 0;
		harness.Player.HurtBoxComponent.DamageResolved += (outcome, amount, _) =>
		{
			if ((DamageOutcome)outcome == DamageOutcome.Damaged) dealt += amount;
		};

		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => dealt > 0, 3);
		await TestFactories.AwaitPhysicsFrames(runner, 1);
		var sweep = wraith.EnemyBehaviorComponent.Profile.Combat.Actions.OfType<MonsterAttackAction>().First();
		float share = sweep.Attack.Effects.OfType<HealthEffect>().First(e => e.HealsAttacker).HitShare;
		AssertFloat(share).IsGreater(0);
		AssertFloat(health.CurrentHealth - before).IsEqualApprox(dealt * share, .01f);

		// Blocking the sweep starves drain completely even if chip damage passes through.
		await TestFactories.AwaitPhysicsUntil(runner, () => !wraith.AttackController.IsAttacking, 3);
		await TestFactories.AwaitPhysicsUntil(runner, () => wraith.EnemyBehaviorComponent.CanRequestAction(MonsterActionFilter.AttacksAndSpells), 3);
		float beforeBlocked = health.CurrentHealth;
		DamageOutcome? blockedOutcome = null;
		harness.Player.HurtBoxComponent.DamageResolved += (outcome, _, _) => blockedOutcome = (DamageOutcome)outcome;
		AssertBool(harness.Player.GuardComponent.TryBeginGuard(Vector3.Forward) == DefenseRequestResult.Success).IsTrue();
		await TestFactories.AwaitPhysicsSeconds(runner, 0.25f); // past parry window so the blow blocks instead of parrying
		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => blockedOutcome != null, 3);
		await TestFactories.AwaitPhysicsFrames(runner, 1);
		AssertInt((int)blockedOutcome!.Value).IsEqual((int)DamageOutcome.Blocked);
		AssertFloat(health.CurrentHealth).IsEqualApprox(beforeBlocked, .001f);
	}
}
