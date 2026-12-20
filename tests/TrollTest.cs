namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The Troll, a Mines club-wielding brute: swings its club up close and regenerates when wounded.
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class TrollTest
{
	private const string TrollScene = "res://scenes/enemies/troll/troll.tscn";

	[TestCase]
	public async Task ClubHitsUpCloseAndWoundedTrollRegenerates()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var troll = TestFactories.SpawnHarnessMonster(harness, TrollScene, 2.5f);
		var hits = TestFactories.FaceOff(harness, troll);
		await TestFactories.AwaitPhysicsFrames(runner);

		AssertBool(troll.DefinitionValid).OverrideFailureMessage("the troll must pass monster validation").IsTrue();

		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => hits.Any(hit => hit.Context.DeliveryKind == DamageDeliveryKind.DirectMelee), 3);

		await TestFactories.AwaitPhysicsUntil(runner, () => !troll.AttackController.IsAttacking, 3);
		troll.HealthComponent.SetHealth(30, 74);
		AssertBool(harness.ExecuteCommand("automation", value: 1)).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => troll.HealthComponent.CurrentHealth > 30, 8);
	}
}