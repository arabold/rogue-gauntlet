namespace RogueGauntlet.Tests;

using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>Lingering fields resolve their contacts; the statuses their hits set are the target's own and outlast them.</summary>
[TestSuite, RequireGodotRuntime]
public partial class LingeringAreaSpellTest
{
	// Hailstorm's shards chill and Fire Wall's flames burn, only once they deal damage, and the status outlasts cancellation.
	[TestCase("Hailstorm", "res://scenes/buffs/conditions/chilled.tres", 2.6f, 0f)]
	[TestCase("Fire Wall", "res://scenes/buffs/conditions/burning.tres", 0f, -3f)]
	public async Task HitsSetTheirStatusAndItOutlastsTheSpell(string name, string conditionPath, float x, float z)
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		harness.Player.GlobalRotation = Vector3.Zero;
		var target = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(x, 0, z), "Target");
		await TestFactories.AwaitPhysicsFrames(runner, 2); TestFactories.PrepareCombatMonster(target);
		var condition = TestFactories.Load<StatusCondition>(conditionPath);
		var spell = TestFactories.GetSpell<LingeringAreaSpell>(harness, name);
		AssertBool(TestFactories.CastSpell(harness, name, 1)).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => target.BuffController.HasCondition(condition) && target.HealthComponent.CurrentHealth < 50);
		AssertFloat(target.HealthComponent.CurrentHealth).IsLess(50);
		spell.Cancel();
		AssertBool(target.BuffController.HasCondition(condition)).IsTrue();
	}

	[TestCase]
	public async Task HailstormShardsHitRepeatedlyThroughArmorWithoutInterrupting()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var target = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(2, 0, 0), "Target");
		await TestFactories.AwaitPhysicsFrames(runner, 2); TestFactories.PrepareCombatMonster(target);
		target.HurtBoxComponent.Armor = 100;
		var spell = TestFactories.GetSpell<LingeringAreaSpell>(harness, "Hailstorm");
		float shard = TestFactories.SpellAmount(spell.Definition.DamageScaleByLevel[0]);
		var hits = new System.Collections.Generic.List<float>();
		target.HurtBoxComponent.DamageResolved += (_, amount, _) => hits.Add(amount);
		AssertBool(TestFactories.CastSpell(harness, spell.DisplayName, 1)).IsTrue();
		// The storm drops shards for ~2.5 s; evenly spread ones reach a target this close several times.
		await TestFactories.AwaitPhysicsUntil(runner, () => hits.Count >= 2);
		// Armor took nothing: the first shard lands whole, and its mark raises the later ones half again.
		AssertFloat(hits[0]).IsEqualApprox(shard, .001);
		AssertFloat(hits[1]).IsEqualApprox(shard * StateEffect.VulnerableDamageScale, .001);
		AssertBool(target.ActionGate.IsStaggered).IsFalse();
	}

	[TestCase]
	public async Task HailstormHitsTargetWhenCastAwayFromWorldOrigin()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		harness.Player.InputController.SetPhysicsProcess(false);
		harness.Player.MovementComponent.SetPhysicsProcess(false);
		harness.Player.GlobalPosition = new Vector3(12, 0, 0);
		harness.Player.ResetPhysicsInterpolation();
		var target = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(14, 0, 0), "FarTarget");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(target);
		var chilled = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/chilled.tres");

		AssertBool(TestFactories.CastSpell(harness, "Hailstorm", 1)).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => target.BuffController.HasCondition(chilled) && target.HealthComponent.CurrentHealth < 50);

		AssertFloat(target.HealthComponent.CurrentHealth).IsLess(50);
		AssertBool(target.BuffController.HasCondition(chilled)).IsTrue();
	}
}
