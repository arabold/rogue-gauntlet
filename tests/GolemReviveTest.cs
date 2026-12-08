namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The stone golem, the Mines' gatekeeper: it calls rocks down on a hero at range, strikes up close, and rises once
/// from rubble when killed before the next lethal blow destroys it for good.
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class GolemReviveTest
{
	private const string Golem = "res://scenes/enemies/golem/stone_golem.tscn";
	/// <summary>Short stand-ins for the authored downed and rise times, so the suite waits about a second.</summary>
	private const float DownedFor = 0.4f, RiseFor = 0.3f;

	[TestCase]
	public async Task ItRisesOnceWhateverTheHeroDoesAndTheNextLethalBlowIsFinal()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		harness.Player.InputController.SetPhysicsProcess(false);
		var golem = TestFactories.SpawnHarnessMonster(harness, Golem, 6);
		var revive = golem.GetNode<ReviveComponent>("ReviveComponent");
		revive.DownedDuration = DownedFor;
		revive.RiseDuration = RiseFor;
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertBool(golem.DefinitionValid).OverrideFailureMessage("the golem must pass monster validation").IsTrue();
		var health = golem.HealthComponent;
		bool died = false;
		health.Died += () => died = true;

		health.TakeDamage(health.MaxHealth * 2);
		AssertBool(revive.IsDowned).IsTrue();
		AssertBool(golem.ActionGate.IsStatusLocked).OverrideFailureMessage("a downed golem cannot act").IsTrue();
		// Striking the rubble, or anything that bypasses the hurtbox, cannot finish it.
		golem.TakeDamage(health.MaxHealth, Vector3.Forward, attackerFaction: DamageSourceFlags.Player);
		health.TakeDamage(health.MaxHealth);
		AssertBool(died).IsFalse();
		AssertBool(health.IsDead).IsFalse();

		await TestFactories.AwaitPhysicsUntil(runner, () => !revive.IsDowned, 3);
		AssertFloat(health.CurrentHealth).IsEqualApprox(health.MaxHealth * revive.ReviveHealthShare, 0.01f);
		AssertBool(golem.ActionGate.IsStatusLocked).IsFalse();

		golem.TakeDamage(health.MaxHealth, Vector3.Forward, attackerFaction: DamageSourceFlags.Player);
		AssertBool(died).OverrideFailureMessage("the lethal blow after its revive destroys it for good").IsTrue();
		AssertBool(revive.IsDowned).IsFalse();
	}

	[TestCase]
	public async Task RocksFallOnAHeroAtRangeAndMeleeHitsUpClose()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var hero = harness.Player;
		var golem = TestFactories.SpawnHarnessMonster(harness, Golem, 7);
		var hits = TestFactories.FaceOff(harness, golem);
		await TestFactories.AwaitPhysicsFrames(runner);

		// Out of punch/smash reach it slams the ground, and only after that readable wind-up do rocks land on the hero.
		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsSeconds(runner, .6f);
		AssertInt(hits.Count).IsEqual(0);
		await TestFactories.AwaitPhysicsUntil(runner, () => hits.Count > 0, 3);
		// A rock landing on the hero strikes it directly.
		AssertThat(hits[0].Context.DeliveryKind).IsEqual(DamageDeliveryKind.Projectile);
		AssertThat(hits[0].Context.Element).IsEqual(DamageElement.Earth);

		// Up close it punches or smashes instead.
		await TestFactories.AwaitPhysicsUntil(runner, () => !golem.AttackController.IsAttacking, 3);
		TestFactories.PlaceAt(golem, hero.GlobalPosition + Vector3.Forward * 2.8f);
		await TestFactories.AwaitPhysicsFrames(runner);
		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => hits.Any(hit => hit.Context.DeliveryKind == DamageDeliveryKind.DirectMelee), 3);
	}
}