namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>Whirlwind spawns its level's roaming tornadoes around the player, damages enemies, and cancels cleanly.</summary>
[TestSuite, RequireGodotRuntime]
public partial class WhirlwindSpellTest
{
	[TestCase]
	public async Task SpawnsTheLevelsTornadoesThatDamageEnemies()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;

		var spell = TestFactories.GetSpell<WhirlwindSpell>(harness, "Whirlwind");
		AssertBool(TestFactories.CastSpell(harness, spell.DisplayName, 1)).IsTrue();
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		var level1Fields = spell.VisualRoot.GetChildren().OfType<WhirlwindField>().ToArray();
		AssertInt(level1Fields.Length).IsEqual(1);
		AssertInt(level1Fields[0].GetChildren().Count(c => c is VisualEffectInstance)).IsEqual(spell.Definition.CountByLevel[0]);

		spell.Cancel();
		await TestFactories.AwaitPhysicsFrames(runner, 2);

		// Stage a ring of targets around the player so roaming tier-3 tornadoes sweep through them.
		var targets = new[]
		{
			TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(2.8f, 0, 0), "North"),
			TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(-2.8f, 0, 0), "South"),
			TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(0, 0, 2.8f), "East"),
			TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(0, 0, -2.8f), "West")
		};
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		foreach (var target in targets) TestFactories.PrepareCombatMonster(target);

		AssertBool(TestFactories.CastSpell(harness, spell.DisplayName, 3)).IsTrue();
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		var level3Fields = spell.VisualRoot.GetChildren().OfType<WhirlwindField>().ToArray();
		AssertInt(level3Fields.Length).IsEqual(1);
		AssertInt(level3Fields[0].GetChildren().Count(c => c is VisualEffectInstance)).IsEqual(spell.Definition.CountByLevel[2]);

		await TestFactories.AwaitPhysicsUntil(runner, () => targets.Any(t => t.HealthComponent.CurrentHealth < 50), 3.0f);
		float damagedSum = targets.Sum(t => 50 - t.HealthComponent.CurrentHealth);
		AssertFloat(damagedSum).IsGreater(0);

		// Cancel ends the field and prevents further damage.
		spell.Cancel();
		float snapshot = targets.Sum(t => t.HealthComponent.CurrentHealth);
		await TestFactories.AwaitPhysicsSeconds(runner, 0.5f);
		AssertFloat(targets.Sum(t => t.HealthComponent.CurrentHealth)).IsEqual(snapshot);
	}
}