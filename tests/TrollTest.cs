namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The Troll, the Mines' club-wielding gatekeeper: it calls rocks down on a hero at range and swings its club up close.
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class TrollTest
{
	private const string TrollScene = "res://scenes/enemies/troll/troll.tscn";

	[TestCase]
	public async Task RocksFallOnAHeroAtRangeAndTheClubHitsUpClose()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var hero = harness.Player;
		var troll = TestFactories.SpawnHarnessMonster(harness, TrollScene, 7);
		var hits = TestFactories.FaceOff(harness, troll);
		await TestFactories.AwaitPhysicsFrames(runner);

		// Out of the club's reach it slams the ground, and only after that readable wind-up do rocks land on the hero.
		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsSeconds(runner, .6f);
		AssertInt(hits.Count).IsEqual(0);
		await TestFactories.AwaitPhysicsUntil(runner, () => hits.Count > 0, 3);
		// A rock landing on the hero strikes it directly.
		AssertThat(hits[0].Context.DeliveryKind).IsEqual(DamageDeliveryKind.Projectile);
		AssertThat(hits[0].Context.Element).IsEqual(DamageElement.Earth);

		// Up close it swings its club instead.
		await TestFactories.AwaitPhysicsUntil(runner, () => !troll.AttackController.IsAttacking, 3);
		TestFactories.PlaceAt(troll, hero.GlobalPosition + Vector3.Forward * 2.5f);
		await TestFactories.AwaitPhysicsFrames(runner);
		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => hits.Any(hit => hit.Context.DeliveryKind == DamageDeliveryKind.DirectMelee), 3);
	}
}