namespace RogueGauntlet.Tests;

using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The Cathedral's Werewolf: closes ground with its pounce dash and batters heroes in melee.
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class WerewolfTest
{
	private const string WerewolfScene = "res://scenes/enemies/werewolf/werewolf.tscn";

	[TestCase]
	public async Task WerewolfValidatesPouncesToCloseDistanceAndMeleesTheHero()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var hero = harness.Player;
		var werewolf = TestFactories.SpawnHarnessMonster(harness, WerewolfScene, 6.5f);
		var hits = TestFactories.FaceOff(harness, werewolf);
		AssertString(string.Join("; ", MonsterSceneValidator.Validate(werewolf))).IsEmpty();
		await TestFactories.AwaitPhysicsFrames(runner);

		float initialDistance = werewolf.GlobalPosition.DistanceTo(hero.GlobalPosition);
		AssertBool(harness.ExecuteCommand("automation", value: 1)).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => werewolf.AttackController.IsAttacking && werewolf.AttackController.CurrentStyle == "werewolf.pounce", 3);
		await TestFactories.AwaitPhysicsUntil(runner, () => !werewolf.AttackController.IsAttacking, 3);

		float postPounceDistance = werewolf.GlobalPosition.DistanceTo(hero.GlobalPosition);
		AssertFloat(postPounceDistance).OverrideFailureMessage($"pounce should close distance (before {initialDistance:0.0} m, after {postPounceDistance:0.0} m)").IsLess(initialDistance - 2.0f);

		// Once in melee reach, its claw/smash attacks hit the hero.
		await TestFactories.AwaitPhysicsUntil(runner, () => hits.Count > 0, 5);
		AssertInt(hits.Count).IsGreater(0);
	}
}
