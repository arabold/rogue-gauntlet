namespace RogueGauntlet.Tests;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The Mines' kobolds: the kobold mobs in with a hatchet chop, and the shaman keeps its distance behind a homing volley
/// and shoves off a hero who closes in.
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class KoboldTest
{
	private const string KoboldScene = "res://scenes/enemies/kobold/kobold.tscn";
	private const string ShamanScene = "res://scenes/enemies/kobold/kobold_shaman.tscn";

	/// <summary>Faces <paramref name="monster"/> and the hero at each other and records the monster's damaging hits on the hero.</summary>
	private static List<CombatContactFeedback> Engage(CombatHarness harness, EnemyBase monster)
	{
		var hero = harness.Player;
		AssertBool(monster.DefinitionValid).IsTrue();
		hero.HealthComponent.SetHealth(400, 400);
		hero.HurtBoxComponent.Armor = 0;
		hero.MovementComponent.SetLookAtDirection(Vector3.Forward);
		monster.MovementComponent.SetLookAtDirection(Vector3.Back);
		var hits = new List<CombatContactFeedback>();
		hero.HurtBoxComponent.ContactResolved += (in CombatContactFeedback contact) =>
		{
			if (contact.Outcome == DamageOutcome.Damaged && contact.Context.OwnerNode == monster) hits.Add(contact);
		};
		return hits;
	}

	[TestCase]
	public async Task KoboldChopsAHeroBesideIt()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var kobold = TestFactories.SpawnHarnessMonster(harness, KoboldScene, 1.8f);
		var hits = Engage(harness, kobold);
		await TestFactories.AwaitPhysicsFrames(runner);

		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => hits.Count > 0, 3);
		AssertThat(hits[0].Context.DeliveryKind).IsEqual(DamageDeliveryKind.DirectMelee);
	}

	[TestCase]
	public async Task ShamanVolleysAtRangeAndShovesAHeroBesideItBackOutOfReach()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var hero = harness.Player;
		var shaman = TestFactories.SpawnHarnessMonster(harness, ShamanScene, 7);
		var hits = Engage(harness, shaman);
		await TestFactories.AwaitPhysicsFrames(runner);

		// At range it casts its volley, and the missiles hit the hero.
		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => hits.Count > 0, 4);
		AssertThat(hits[0].Context.DeliveryKind).IsEqual(DamageDeliveryKind.Projectile);
		await TestFactories.AwaitPhysicsUntil(runner, () => !shaman.AttackController.IsAttacking, 3);

		// A hero beside it is jabbed and knocked back past the jab's reach, where the volley reaches again.
		TestFactories.PlaceAt(shaman, hero.GlobalPosition + Vector3.Forward * 1.2f);
		await TestFactories.AwaitPhysicsFrames(runner);
		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => hits.Any(hit => hit.Context.DeliveryKind == DamageDeliveryKind.DirectMelee), 3);
		await TestFactories.AwaitPhysicsUntil(runner, () => !hero.MovementComponent.IsPushed && !shaman.AttackController.IsAttacking, 3);
		var actions = shaman.Definition.Behavior.Combat.Actions.OfType<MonsterAttackAction>().ToArray();
		var volley = actions.Single(action => action.Attack.IsRanged);
		var jab = actions.Single(action => !action.Attack.IsRanged);
		float distance = shaman.GlobalPosition.HorizontalDistanceTo(hero.GlobalPosition);
		AssertBool(jab.IsInRange(distance)).OverrideFailureMessage($"the hero stands {distance:0.00} m away, still within the jab").IsFalse();
		AssertBool(volley.IsInRange(distance)).OverrideFailureMessage($"the hero stands {distance:0.00} m away, outside the volley").IsTrue();
	}
}