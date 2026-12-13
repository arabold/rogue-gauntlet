namespace RogueGauntlet.Tests;

using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Striking a lichen roots the hero: rooted, the hero can neither walk nor dodge but still fights, and walks on once the
/// root wears off.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class LichenRootTest
{
	private const string Lichen = "res://scenes/enemies/slime/lichen.tscn";
	private const string Sword = "res://scenes/items/weapons/shortsword_common.tres";

	[TestCase]
	public async Task ARootedHeroFightsButCannotWalkOrDodgeUntilItWearsOff()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 4);
		var hero = harness.Player;
		hero.InputComponent.SetPhysicsProcess(false);
		harness.ExecuteCommand("automation", value: 0);
		AssertBool(harness.ExecuteCommand("equip", Sword)).IsTrue();
		var lichen = TestFactories.SpawnHarnessMonster(harness, Lichen, 1.6f);

		float health = lichen.HealthComponent.CurrentHealth;
		harness.Attack();
		await TestFactories.AwaitPhysicsUntil(runner, () => hero.BuffController.HasState(ActorState.Rooted), 3);
		AssertFloat(lichen.HealthComponent.CurrentHealth).IsLess(health);

		// Rooted, the hero still strikes.
		await TestFactories.AwaitPhysicsUntil(runner, () => !hero.AttackController.IsAttacking, 2);
		health = lichen.HealthComponent.CurrentHealth;
		harness.Attack();
		await TestFactories.AwaitPhysicsUntil(runner, () => lichen.HealthComponent.CurrentHealth < health, 2);
		await TestFactories.AwaitPhysicsUntil(runner, () => !hero.AttackController.IsAttacking, 2);

		// But neither walks nor dodges.
		AssertBool(hero.BuffController.HasState(ActorState.Rooted)).IsTrue();
		Vector3 start = hero.GlobalPosition;
		hero.InputComponent.InputDirection = Vector3.Back;
		await TestFactories.AwaitPhysicsSeconds(runner, .3f);
		AssertFloat(hero.GlobalPosition.HorizontalDistanceTo(start)).IsLess(.05f);
		AssertObject(hero.DodgeComponent.TryDodge(Vector3.Back)).IsEqual(DefenseRequestResult.Disabled);

		await TestFactories.AwaitPhysicsUntil(runner, () => !hero.BuffController.HasState(ActorState.Rooted), 3);
		start = hero.GlobalPosition;
		await TestFactories.AwaitPhysicsSeconds(runner, .3f);
		AssertFloat(hero.GlobalPosition.HorizontalDistanceTo(start)).IsGreater(.5f);
	}
}
