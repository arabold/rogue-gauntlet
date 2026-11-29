namespace RogueGauntlet.Tests;

using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The giant spider webs a hero from a distance, holding them fast for a moment, then pounces and bites them with
/// venom while they are stuck.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class SpiderTest
{
	private const string Spider = "res://scenes/enemies/spider/giant_spider.tscn";
	private const string Webbed = "res://scenes/buffs/conditions/webbed.tres";
	private const string Poisoned = "res://scenes/buffs/conditions/poisoned.tres";

	[TestCase]
	public async Task SpiderWebsTheHeroFromAfarThenPouncesAndPoisonsThemWhileStuck()
	{
		var (runner, harness, spider) = await TestFactories.StageHarnessMonster(Spider, 7);
		using var _ = runner;
		var player = harness.Player;
		var webbed = TestFactories.Load<StatusCondition>(Webbed);
		var poisoned = TestFactories.Load<StatusCondition>(Poisoned);

		await TestFactories.AwaitPhysicsUntil(runner, () => player.BuffController.HasCondition(webbed), 6);
		AssertBool(player.BuffController.HasCondition(webbed)).OverrideFailureMessage("the spider never webbed the hero").IsTrue();
		// The web holds the hero completely, like a freeze.
		AssertBool(player.ActionGate.AllowsLocomotion).IsFalse();
		float distance = spider.GlobalPosition.DistanceTo(player.GlobalPosition);
		AssertFloat(distance).OverrideFailureMessage($"webbed from {distance:0.0} m").IsGreater(2.5f);

		// It closes in and bites before the hero breaks free.
		await TestFactories.AwaitPhysicsUntil(runner, () => player.BuffController.HasCondition(poisoned), 2.5f);
		AssertBool(player.BuffController.HasCondition(poisoned)).OverrideFailureMessage("the spider never bit the webbed hero").IsTrue();
		AssertBool(player.BuffController.HasCondition(webbed)).IsTrue();

		// The web lets go after its two seconds.
		await TestFactories.AwaitPhysicsUntil(runner, () => !player.BuffController.HasCondition(webbed), 2.5f);
		AssertBool(player.BuffController.HasCondition(webbed)).IsFalse();
	}
}
