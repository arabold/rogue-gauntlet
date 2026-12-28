namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The leprechaun steals gold rather than items: its touch takes half the hero's purse and leaves the pack alone, and
/// killing it before it gets away drops the coins at its feet.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class LeprechaunTheftTest
{
	private const string Leprechaun = "res://scenes/enemies/kobold/leprechaun.tscn";

	[TestCase]
	public async Task ItTakesHalfThePurseAndDropsTheCoinsWhenKilled()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 4);
		harness.Player.InputController.SetPhysicsProcess(false);
		GameLog.ClearPlayerHistory();
		var stats = harness.Player.Stats;
		stats.PayGold(stats.Gold, GoldReason.Spent);
		stats.AddGold(120, GoldReason.Found);
		var pack = harness.Player.Inventory.Items.ToList();
		var leprechaun = TestFactories.SpawnHarnessMonster(harness, Leprechaun, 2.5f);
		harness.ExecuteCommand("automation", value: 1);

		await TestFactories.AwaitPhysicsUntil(runner, () => leprechaun.TheftComponent.IsCarrying, 10);
		AssertInt(stats.Gold).IsEqual(60);
		AssertBool(pack.All(harness.Player.Inventory.Items.Contains)).IsTrue();
		AssertBool(GameLog.GetPlayerHistory().Any(entry => entry.Message.Contains("stole your"))).IsTrue();

		TestFactories.Tool<MonsterTool>(runner.Scene()).KillAll();
		await TestFactories.AwaitPhysicsUntil(runner, () => runner.Scene().FindChildren("*", "", true, false)
			.OfType<LootableItem>().Any(pickup => pickup.Item is Gold && pickup.Quantity == 60), 3);

		// The coins count as taken back, not found, however they return to the purse.
		(int Coins, GoldReason Reason) gained = default;
		stats.GoldChanged += (coins, reason) => gained = (coins, reason);
		var coins = runner.Scene().FindChildren("*", "", true, false).OfType<LootableItem>().Single(pickup => pickup.Item is Gold);
		coins.Item.OnPickup(harness.Player, coins.Quantity);
		AssertObject(gained).IsEqual((60, GoldReason.Recovered));
	}
}
