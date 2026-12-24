namespace RogueGauntlet.Tests;

using System.Threading.Tasks;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>The balance model's hero bot plays the real hero through its input.</summary>
[TestSuite]
public class HeroBotTest
{
	[TestCase]
	[RequireGodotRuntime]
	public async Task WalksUpToAMonsterAndKillsIt()
	{
		var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 4);
		TestFactories.MovePracticeTargetAway(harness);
		var monster = TestFactories.SpawnHarnessMonster(harness, TestFactories.MinionScene, 8);
		harness.Player.InputComponent.DeviceEnabled = false;
		var skill = new HeroBotSkill(.5f, .1f, 1, .2f, .1f, .5f);
		harness.Arena.AddChild(new HeroBot(harness.Player, skill, () => monster.IsDead ? null : monster, harness.Arena.Bounds, 1));

		await TestFactories.AwaitPhysicsUntil(runner, () => monster.IsDead, 30);

		AssertThat(monster.IsDead).IsTrue();
	}
}
