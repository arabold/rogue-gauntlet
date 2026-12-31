namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>The looks of cast buffs: one burst when a buff starts, a look while it lasts, pulses for healing.</summary>
[TestSuite, RequireGodotRuntime]
public partial class BuffAppearanceTest
{
	private const string CaptainScene = "res://scenes/enemies/orc/orc_captain.tscn";
	private const string TrollScene = "res://scenes/enemies/troll/troll.tscn";

	private static int Showing(WorldEffectHost host, string id) => host.InstancesRoot.GetChildren().OfType<WorldEffectInstance>()
		.Count(effect => effect.Definition?.Id == id && !effect.IsEnding);

	[TestCase]
	public async Task ABuffBurstsOnceShowsWhileItLastsAndClears()
	{
		var (runner, harness, orc) = await TestFactories.StageHarnessMonster(CaptainScene, 5, ai: false);
		using var scope = runner;
		var raging = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/raging.tres");
		var rage = new LookOnlyEffect { Look = raging, Seconds = 2.5f };
		orc.BuffController.ApplyBuff(rage);
		AssertInt(Showing(orc.WorldEffects, "rage_burst")).IsEqual(1);
		AssertInt(Showing(orc.WorldEffects, "rage")).IsEqual(1);

		await TestFactories.AwaitPhysicsSeconds(runner, 1.4f);
		AssertInt(Showing(orc.WorldEffects, "rage_burst")).IsEqual(0);
		orc.BuffController.ApplyBuff(rage);
		AssertInt(Showing(orc.WorldEffects, "rage_burst")).OverrideFailureMessage("a refresh must not burst again").IsEqual(0);
		AssertInt(Showing(orc.WorldEffects, "rage")).IsEqual(1);

		await TestFactories.AwaitPhysicsUntil(runner, () => Showing(orc.WorldEffects, "rage") == 0, 5);
		AssertInt(Showing(orc.WorldEffects, "rage")).IsEqual(0);
	}

	/// <summary>A loaded save shows what still lasts without starting it again, and a cut-off effect has no ending to hear.</summary>
	[TestCase]
	public async Task ARestoredBuffAndACutOffEffectStaySilent()
	{
		var (runner, harness, orc) = await TestFactories.StageHarnessMonster(CaptainScene, 5, ai: false);
		using var scope = runner;
		var rage = new LookOnlyEffect { Look = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/raging.tres"), Seconds = 5 };
		var frozen = TestFactories.Load<WorldEffectDefinition>("res://scenes/effects/world/frozen/frozen.tres");
		using var sounds = new CueLog();
		orc.BuffController.RestoreBuff(rage, null, 4, 0, 0);
		AssertInt(Showing(orc.WorldEffects, "rage")).IsEqual(1);
		AssertInt(Showing(orc.WorldEffects, "rage_burst")).IsEqual(0);
		AssertInt(sounds.CountFrom(orc.WorldEffects)).IsEqual(0);

		orc.WorldEffects.SetSustained(this, frozen, true, 0);
		orc.WorldEffects.SetSustained(this, frozen, false, 0, immediate: true);
		AssertInt(sounds.Count(frozen.EndCue)).IsEqual(0);
		orc.WorldEffects.SetSustained(this, frozen, true, 0);
		orc.WorldEffects.SetSustained(this, frozen, false, 0);
		AssertInt(sounds.Count(frozen.EndCue)).IsEqual(1);
	}

	[TestCase]
	public async Task RegenerationPulsesUntilItEnds()
	{
		var (runner, harness, troll) = await TestFactories.StageHarnessMonster(TrollScene, 5, ai: false);
		using var scope = runner;
		var regenerating = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/regenerating.tres");
		troll.BuffController.ApplyBuff(new LookOnlyEffect { Look = regenerating, Seconds = 3 });
		AssertInt(Showing(troll.WorldEffects, "healing")).IsEqual(1);
		await TestFactories.AwaitPhysicsUntil(runner, () => Showing(troll.WorldEffects, "healing") == 0, 1.6f);
		AssertInt(Showing(troll.WorldEffects, "healing")).IsEqual(0);
		await TestFactories.AwaitPhysicsUntil(runner, () => Showing(troll.WorldEffects, "healing") == 1, 1);
		AssertInt(Showing(troll.WorldEffects, "healing")).IsEqual(1);

		await TestFactories.AwaitPhysicsSeconds(runner, 3);
		AssertInt(Showing(troll.WorldEffects, "healing")).OverrideFailureMessage("pulses must stop with the buff").IsEqual(0);
	}

	[TestCase("rage", "rage")]
	[TestCase("protection", "arcane_ward")]
	public async Task ReadingABuffScrollShowsItOnTheHero(string name, string effect)
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var hero = harness.Player;
		var scroll = (Scroll)ItemFactory.CopyDefinition(TestFactories.Load<Scroll>($"res://scenes/items/scrolls/scroll_{name}.tres"));
		scroll.Set("PerformDuration", 0f);
		hero.Inventory.TryAdd(scroll, 1);
		AssertBool(hero.InventoryController.TryUse(hero.Inventory.Items.First(slot => slot?.Item == scroll)).Success).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => Showing(hero.WorldEffects, effect) == 1, 2);
		AssertInt(Showing(hero.WorldEffects, effect)).IsEqual(1);
	}
}