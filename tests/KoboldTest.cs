namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The Mines' kobolds: the kobold mobs in with a hatchet chop, and the shaman keeps its distance behind chain lightning,
/// which never relays back through it, and shoves off a hero who closes in.
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class KoboldTest
{
	private const string KoboldScene = "res://scenes/enemies/kobold/kobold.tscn";
	private const string ForemanScene = "res://scenes/enemies/kobold/kobold_foreman.tscn";
	private const string ShamanScene = "res://scenes/enemies/kobold/kobold_shaman.tscn";

	[TestCase]
	public async Task KoboldChopsAHeroBesideIt()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var kobold = TestFactories.SpawnHarnessMonster(harness, KoboldScene, 1.8f);
		var hits = TestFactories.FaceOff(harness, kobold);
		await TestFactories.AwaitPhysicsFrames(runner);

		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => hits.Count > 0, 3);
	}

	[TestCase]
	public async Task ForemanChopsWithPickaxeAndCarriesAGuard()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var foreman = TestFactories.SpawnHarnessMonster(harness, ForemanScene, 2.0f);
		var hits = TestFactories.FaceOff(harness, foreman);
		await TestFactories.AwaitPhysicsFrames(runner);

		AssertBool(foreman.DefinitionValid).OverrideFailureMessage("the kobold foreman must pass monster validation").IsTrue();
		AssertObject(foreman.GuardComponent).IsNotNull();
		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => hits.Any(hit => hit.Context.DeliveryKind == DamageDeliveryKind.DirectMelee), 3);
	}

	[TestCase]
	public async Task ShamanCallsLightningAtRangeAndShovesAHeroBesideItBackOutOfReach()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var hero = harness.Player;
		var shaman = TestFactories.SpawnHarnessMonster(harness, ShamanScene, 7);
		var hits = TestFactories.FaceOff(harness, shaman);
		await TestFactories.AwaitPhysicsFrames(runner);

		// At range it calls chain lightning down its staff onto the hero, once: a monster's chain never relays back
		// through its caster, so a lone hero takes one arc.
		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => hits.Count > 0, 4);
		await TestFactories.AwaitPhysicsUntil(runner, () => !shaman.AttackController.IsAttacking
			&& !runner.Scene().FindChildren("*", nameof(TargetedSpell), true, false).OfType<TargetedSpell>().Any(spell => spell.IsPhysicsProcessing()), 3);
		AssertInt(hits.Count).OverrideFailureMessage("the chain relayed back onto the hero").IsEqual(1);

		// A hero beside it is jabbed and knocked back past the jab's reach, where the lightning reaches again.
		TestFactories.PlaceAt(shaman, hero.GlobalPosition + Vector3.Forward * 1.2f);
		await TestFactories.AwaitPhysicsFrames(runner);
		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => hits.Any(hit => hit.Context.DeliveryKind == DamageDeliveryKind.DirectMelee), 3);
		await TestFactories.AwaitPhysicsUntil(runner, () => !hero.MovementComponent.IsPushed && !shaman.AttackController.IsAttacking, 3);
		var lightning = shaman.Definition.Behavior.Combat.Actions.OfType<MonsterSpellAction>().Single();
		var jab = shaman.Definition.Behavior.Combat.Actions.OfType<MonsterAttackAction>().Single();
		float distance = shaman.GlobalPosition.HorizontalDistanceTo(hero.GlobalPosition);
		AssertBool(jab.IsInRange(distance)).OverrideFailureMessage($"the hero stands {distance:0.00} m away, still within the jab").IsFalse();
		AssertBool(lightning.IsInRange(distance)).OverrideFailureMessage($"the hero stands {distance:0.00} m away, outside the lightning").IsTrue();
	}
}