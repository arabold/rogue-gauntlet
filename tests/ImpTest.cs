namespace RogueGauntlet.Tests;

using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>The Imp, the Cathedral's flocking swarmer: it claws the hero and blinks around them.</summary>
[TestSuite, RequireGodotRuntime]
public partial class ImpTest
{
	private const string ImpScene = "res://scenes/enemies/demon/imp.tscn";

	[TestCase]
	public async Task ItsClawHurtsAndItsBlinkLandsItElsewhereAroundTheHero()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var hero = harness.Player;
		var imp = TestFactories.SpawnHarnessMonster(harness, ImpScene, 1.3f);
		AssertBool(imp.DefinitionValid).IsTrue();
		hero.HurtBoxComponent.Armor = 0;
		hero.MovementComponent.SetLookAtDirection(Vector3.Forward);
		imp.MovementComponent.SetLookAtDirection(Vector3.Back);
		await TestFactories.AwaitPhysicsFrames(runner);

		float health = hero.HealthComponent.CurrentHealth;
		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => hero.HealthComponent.CurrentHealth < health, 2);
		await TestFactories.AwaitPhysicsUntil(runner, () => imp.EnemyBehaviorComponent.CurrentAction == EnemyAction.None, 2);

		// With its claw cooling down, the blink is what it has left: from a few strides out it lands close by the hero.
		TestFactories.PlaceAt(imp, hero.GlobalPosition + Vector3.Forward * 5.5f);
		await TestFactories.AwaitPhysicsFrames(runner);
		var start = imp.GlobalPosition;
		AssertInt((int)imp.EnemyBehaviorComponent.TryRequestAction()).IsEqual((int)ActorActionRequestResult.Success);
		await TestFactories.AwaitPhysicsUntil(runner, () => imp.GlobalPosition.HorizontalDistanceTo(start) > 1.5f, 2);
		AssertFloat(imp.GlobalPosition.HorizontalDistanceTo(hero.GlobalPosition)).IsBetween(.5f, 4.5f);
	}
}