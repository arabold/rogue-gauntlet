namespace RogueGauntlet.Tests;

using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>Life Drain latches its level's beams onto the nearest visible enemies, heals the caster, and breaks on range/LOS/cancel.</summary>
[TestSuite, RequireGodotRuntime]
public partial class LifeDrainSpellTest
{
	[TestCase]
	public async Task LatchesTheLevelsBeamsOntoTheNearestAndHealsCaster()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;

		var first = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(2, 0, 0), "First");
		var second = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(3.5f, 0, 0), "Second");
		var third = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(5, 0, 0), "Third");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(first);
		TestFactories.PrepareCombatMonster(second);
		TestFactories.PrepareCombatMonster(third);

		var spell = TestFactories.GetSpell<LifeDrainSpell>(harness, "Life Drain");
		var player = harness.Player;
		player.HealthComponent.SetHealth(40, 100);

		// Level 1 latches only 1 beam (closest); the initial tick lands on Cast.
		AssertBool(TestFactories.CastSpell(harness, spell.DisplayName, 1)).IsTrue();
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertFloat(first.HealthComponent.CurrentHealth).IsLess(50);
		AssertFloat(second.HealthComponent.CurrentHealth).IsEqual(50);
		AssertFloat(third.HealthComponent.CurrentHealth).IsEqual(50);
		AssertFloat(player.HealthComponent.CurrentHealth).IsGreater(40);

		spell.Cancel();
		first.HealthComponent.SetHealth(50, 50);
		player.HealthComponent.SetHealth(40, 100);

		// Level 3 latches its level's beams onto the nearest monsters at once and leaves the rest alone.
		AssertBool(TestFactories.CastSpell(harness, spell.DisplayName, 3)).IsTrue();
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		var byDistance = new[] { first, second, third };
		int beams = spell.Definition.BeamsByLevel[2];
		for (int i = 0; i < byDistance.Length; i++)
		{
			if (i < beams) AssertFloat(byDistance[i].HealthComponent.CurrentHealth).IsLess(50);
			else AssertFloat(byDistance[i].HealthComponent.CurrentHealth).IsEqual(50);
		}
		AssertFloat(player.HealthComponent.CurrentHealth).IsGreater(40);
		spell.Cancel();
	}

	[TestCase]
	public async Task MovingBeyondBreakRangeOrBlockingSightBreaksTheBeam()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;

		var target = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(3, 0, 0), "Target");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(target);

		var spell = TestFactories.GetSpell<LifeDrainSpell>(harness, "Life Drain");
		AssertBool(TestFactories.CastSpell(harness, spell.DisplayName, 1)).IsTrue();
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		float afterInitialTick = target.HealthComponent.CurrentHealth;
		AssertFloat(afterInitialTick).IsLess(50);

		// Move target beyond break range (Range * BreakRangeMultiplier = 8 * 1.25 = 10 m).
		TestFactories.PlaceAt(target, new Vector3(13, 0, 0));
		await TestFactories.AwaitPhysicsSeconds(runner, 0.6f);
		AssertFloat(target.HealthComponent.CurrentHealth).IsEqual(afterInitialTick);
		spell.Cancel();

		// Blocking line of sight also breaks an active beam.
		TestFactories.PlaceAt(target, new Vector3(4, 0, 0));
		target.HealthComponent.SetHealth(50, 50);
		AssertBool(TestFactories.CastSpell(harness, spell.DisplayName, 1)).IsTrue();
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		float beforeWall = target.HealthComponent.CurrentHealth;

		var wall = TestFactories.Box(new Vector3(2, 1, 0), new Vector3(0.4f, 2, 4), 2);
		runner.Scene().AddChild(wall);
		await TestFactories.AwaitPhysicsSeconds(runner, 0.6f);
		AssertFloat(target.HealthComponent.CurrentHealth).IsEqual(beforeWall);
		spell.Cancel();
		wall.QueueFree();
	}
}