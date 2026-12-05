namespace RogueGauntlet.Tests;

using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>Lingering fields resolve their contacts; the statuses their hits set are the target's own and outlast them.</summary>
[TestSuite, RequireGodotRuntime]
public partial class LingeringAreaSpellTest
{
	// A shard's hit chills and a flare's touch lights a burn, only once it deals damage, and it outlasts the spell.
	[TestCase("Hailstorm", "res://scenes/buffs/conditions/chilled.tres")]
	[TestCase("Fire Serpent", "res://scenes/buffs/conditions/burning.tres")]
	public async Task HitsSetTheirStatusAndItOutlastsTheSpell(string name, string conditionPath)
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var target = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(2.6f, 0, 0), "Target");
		await TestFactories.AwaitPhysicsFrames(runner, 2); TestFactories.PrepareCombatMonster(target);
		var condition = TestFactories.Load<StatusCondition>(conditionPath);
		var spell = TestFactories.GetSpell<LingeringAreaSpell>(harness, name);
		AssertBool(TestFactories.CastSpell(harness, name, 1)).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => target.BuffController.HasCondition(condition));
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
	public async Task IceWallRepelsEnemiesInsideAndStaysWhereItWasCast()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var inside = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(1.5f, 0, 0), "Inside");
		var outside = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(5, 0, 0), "Outside");
		await TestFactories.AwaitPhysicsFrames(runner, 2); TestFactories.PrepareCombatMonster(inside); TestFactories.PrepareCombatMonster(outside);
		var spell = TestFactories.GetSpell<LingeringAreaSpell>(harness, "Ice Wall");
		float hit = TestFactories.SpellAmount(spell.Definition.DamageScaleByLevel[0]);
		Vector3 cast = harness.Player.GlobalPosition;
		AssertBool(TestFactories.CastSpell(harness, spell.DisplayName, 1)).IsTrue(); await TestFactories.AwaitPhysicsFrames(runner, 2);
		// The ring takes hold once its crystals have risen, not at release.
		AssertFloat(inside.HealthComponent.CurrentHealth).IsEqual(50);
		await TestFactories.AwaitAreaContact(runner, spell.VisualScene, spell.Definition.RadiusByLevel[0]);
		AssertFloat(inside.HealthComponent.CurrentHealth).IsEqual(50 - hit);
		AssertFloat(outside.HealthComponent.CurrentHealth).IsEqual(50);
		AssertBool(TestFactories.IsExposed(inside)).IsTrue();
		AssertBool(TestFactories.IsExposed(outside)).IsFalse();
		// The wall stays where it was cast when the caster walks away, and catches an enemy that steps in.
		harness.Player.GlobalPosition = cast + new Vector3(0, 0, 6);
		outside.GlobalPosition = cast + new Vector3(-1.5f, 0, 0);
		await TestFactories.AwaitPhysicsUntil(runner, () => outside.HealthComponent.CurrentHealth < 50);
		AssertFloat(outside.HealthComponent.CurrentHealth).IsEqual(50 - hit);
		// An enemy that stays inside is hit again once its repel cooldown passes, half again under the wall's own mark.
		await TestFactories.AwaitPhysicsUntil(runner, () => inside.HealthComponent.CurrentHealth < 50 - hit);
		AssertFloat(inside.HealthComponent.CurrentHealth).IsEqualApprox(50 - hit * (1 + StateEffect.VulnerableDamageScale), .01f);
		spell.Cancel();
	}

	[TestCase]
	public async Task FireSerpentHitsCloseMeleeTargetsRepeatedly()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var target = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(1.0f, 0, 0), "CloseTarget");
		await TestFactories.AwaitPhysicsFrames(runner, 2); TestFactories.PrepareCombatMonster(target);
		var spell = TestFactories.GetSpell<LingeringAreaSpell>(harness, "Fire Serpent");
		int hits = 0;
		target.HurtBoxComponent.DamageResolved += (_, _, _) => hits++;

		AssertBool(TestFactories.CastSpell(harness, spell.DisplayName, 1)).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => hits >= 2, 1.6f);
		AssertInt(hits).IsGreaterEqual(2);
	}
}
