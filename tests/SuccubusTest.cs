namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The Succubus, a Sanctum skirmisher: her kiss pulls a distant hero to her, and her dagger's stabs heal her by a share of
/// what they deal.
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class SuccubusTest
{
	private const string SuccubusScene = "res://scenes/enemies/succubus/succubus.tscn";

	/// <summary>Closing in on a distant hero she kisses first, rather than circling into dagger range without using it.</summary>
	[TestCase]
	public async Task SheKissesOnHerWayInAndLeavesTheHeroWeakened()
	{
		var (runner, harness, succubus) = await TestFactories.StageHarnessMonster(SuccubusScene, 8);
		using var scope = runner;
		var hero = harness.Player;
		var weakened = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/weakened.tres");
		await TestFactories.AwaitPhysicsUntil(runner, () => hero.BuffController.HasCondition(weakened), 3);
		AssertBool(hero.BuffController.HasCondition(weakened)).OverrideFailureMessage("she never kissed the hero").IsTrue();
		AssertFloat(succubus.GlobalPosition.HorizontalDistanceTo(hero.GlobalPosition)).IsGreater(2.6f);
		await TestFactories.AwaitPhysicsUntil(runner, () => !hero.BuffController.HasCondition(weakened), 5);
		AssertBool(hero.BuffController.HasCondition(weakened)).IsFalse();
	}

	[TestCase]
	public async Task HerKissPullsAHeroInAndHerStabsHealHer()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var hero = harness.Player;
		var succubus = TestFactories.SpawnHarnessMonster(harness, SuccubusScene, 7);
		var hits = TestFactories.FaceOff(harness, succubus);
		await TestFactories.AwaitPhysicsFrames(runner);

		// From a few strides out her kiss draws the hero toward her.
		float start = succubus.GlobalPosition.HorizontalDistanceTo(hero.GlobalPosition);
		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => hits.Count > 0, 4);
		await TestFactories.AwaitPhysicsUntil(runner, () => !hero.MovementComponent.IsPushed, 2);
		float pulled = succubus.GlobalPosition.HorizontalDistanceTo(hero.GlobalPosition);
		AssertFloat(start - pulled).OverrideFailureMessage($"the hero stands {pulled:0.00} m away, from {start:0.00} m").IsGreater(2.5f);
		await TestFactories.AwaitPhysicsUntil(runner, () => !succubus.AttackController.IsAttacking, 3);

		// Beside her, a stab that lands heals her by her drain's share of the damage the hero took.
		TestFactories.PlaceAt(succubus, hero.GlobalPosition + Vector3.Forward * 1.4f);
		var health = succubus.HealthComponent;
		health.TakeDamage(health.MaxHealth / 2);
		await TestFactories.AwaitPhysicsFrames(runner);
		float before = health.CurrentHealth;
		int kissHits = hits.Count;
		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => hits.Count > kissHits, 3);
		await TestFactories.AwaitPhysicsFrames(runner, 1);
		var stab = hits.Last();
		AssertInt((int)stab.Context.DeliveryKind).IsEqual((int)DamageDeliveryKind.DirectMelee);
		var stabAction = succubus.EnemyBehaviorComponent.Profile.Combat.Actions
			.OfType<MonsterAttackAction>().First(a => a.ResourceName == "Dagger stab");
		float share = stabAction.Attack.Effects.OfType<HealthEffect>().First(e => e.HealsAttacker).HitShare;
		AssertFloat(share).IsEqualApprox(0.5f, .001f);
		AssertFloat(health.CurrentHealth - before).IsEqualApprox(stab.Damage * share, .01f);
	}
}