namespace RogueGauntlet.Tests;

using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Rooted, the hero can neither walk nor dodge but still fights, and walks on once the root wears off.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class RootedHeroTest
{
	private const string Target = "res://scenes/enemies/skeleton/skeleton_warrior.tscn";
	private const string Sword = "res://scenes/items/weapons/shortsword.tres";

	[TestCase]
	public async Task ARootedHeroFightsButCannotWalkOrDodgeUntilItWearsOff()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 4);
		var hero = harness.Player;
		hero.InputComponent.SetPhysicsProcess(false);
		harness.ExecuteCommand("automation", value: 0);
		AssertBool(harness.ExecuteCommand("equip", Sword)).IsTrue();
		var target = TestFactories.SpawnHarnessMonster(harness, Target, 1.4f);
		TestFactories.FaceOff(harness, target);
		await TestFactories.AwaitPhysicsFrames(runner);

		hero.BuffController.ApplyBuff(new StateEffect { State = ActorState.Rooted, Seconds = 3 });

		// Rooted, the hero still strikes.
		float health = target.HealthComponent.CurrentHealth;
		harness.Attack();
		await TestFactories.AwaitPhysicsUntil(runner, () => target.HealthComponent.CurrentHealth < health, 2);
		await TestFactories.AwaitPhysicsUntil(runner, () => !hero.AttackController.IsAttacking, 2);

		// But neither walks nor dodges.
		AssertBool(hero.BuffController.HasState(ActorState.Rooted)).IsTrue();
		Vector3 start = hero.GlobalPosition;
		hero.InputComponent.InputDirection = Vector3.Back;
		await TestFactories.AwaitPhysicsSeconds(runner, .3f);
		AssertFloat(hero.GlobalPosition.HorizontalDistanceTo(start)).IsLess(.05f);
		AssertObject(hero.DodgeComponent.TryDodge(Vector3.Back)).IsEqual(DefenseRequestResult.Disabled);

		await TestFactories.AwaitPhysicsUntil(runner, () => !hero.BuffController.HasState(ActorState.Rooted), 4);
		start = hero.GlobalPosition;
		await TestFactories.AwaitPhysicsSeconds(runner, .3f);
		AssertFloat(hero.GlobalPosition.HorizontalDistanceTo(start)).IsGreater(.5f);
	}
}
