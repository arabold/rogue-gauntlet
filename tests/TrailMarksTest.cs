namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>A gliding acid blob poisons its path until the last of the residue fades.</summary>
[TestSuite]
[RequireGodotRuntime]
public class TrailMarksTest
{
	[TestCase]
	public async Task AcidTrailPoisonsOnlyWhileStandingOnLiveResidue()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		var blob = TestFactories.SpawnHarnessMonster(harness, "res://scenes/enemies/slime/acid_blob.tscn", 8);
		var poison = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/poisoned.tres");
		var hero = harness.Player;
		var trail = blob.GetChildren().OfType<AcidTrailComponent>().Single();
		trail.Lifetime = 3;
		Vector3 safe = hero.GlobalPosition;
		Vector3 start = blob.GlobalPosition;
		blob.EnemyBehaviorComponent.AIEnabled = false;
		blob.MovementComponent.SetLocomotionOverride(this, safe - start, 2);
		await TestFactories.AwaitPhysicsUntil(runner, () => blob.GlobalPosition.DistanceTo(start) > 6 * trail.Spacing, 4);
		blob.MovementComponent.ClearLocomotionOverride(this);
		blob.MovementComponent.Stop();
		Vector3 path = start.Lerp(blob.GlobalPosition, .6f);
		TestFactories.PlaceAt(hero, path);
		float health = hero.HealthComponent.CurrentHealth;
		await TestFactories.AwaitPhysicsUntil(runner, () => hero.HealthComponent.CurrentHealth < health, 1);
		AssertBool(hero.BuffController.HasCondition(poison)).IsTrue();
		// Overlapping marks share one poison: the first tick costs one dose, not one per mark.
		AssertFloat(health - hero.HealthComponent.CurrentHealth).IsLessEqual(-trail.Poison.Points + .01f);

		TestFactories.PlaceAt(hero, safe);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertBool(hero.BuffController.HasCondition(poison)).IsFalse();
		TestFactories.PlaceAt(hero, path);
		await TestFactories.AwaitPhysicsUntil(runner, () => hero.BuffController.HasCondition(poison), 1);
		await TestFactories.AwaitPhysicsUntil(runner, () => !hero.BuffController.HasCondition(poison), 4);
		health = hero.HealthComponent.CurrentHealth;
		await TestFactories.AwaitPhysicsSeconds(runner, .5f);
		AssertFloat(hero.HealthComponent.CurrentHealth).IsEqual(health);
	}
}