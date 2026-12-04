namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Frost Nova's source-owned frozen status on real actors. Which actors a cast reaches is the shared area rule
/// (<see cref="AreaDamageSpellTest"/>).
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class FrostNovaCombatTest
{
	private sealed class ChipBlock : IDefenseEvaluator
	{
		public bool TryEvaluate(in DamageContext contact, out DefenseEvaluation evaluation)
		{
			evaluation = new DefenseEvaluation(DamageOutcome.Blocked, 1, false, true);
			return (contact.DefenseTraits & AttackDefenseTraits.Guardable) != 0;
		}
	}

	[TestCase]
	public async Task OnlyDamagedLivingTargetsAreFrozen()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		harness.Player.GlobalPosition = Vector3.Zero;
		var immune = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(2, 0, 0), "Immune");
		var lethal = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(0, 0, 2), "Lethal");
		var guarded = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(0, 0, -2), "Guarded");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(immune); TestFactories.PrepareCombatMonster(lethal); TestFactories.PrepareCombatMonster(guarded);
		var frost = TestFactories.GetSpell<FrostNovaSpell>(harness, "Frost Nova");
		immune.HurtBoxComponent.Invulnerable = true;
		guarded.HurtBoxComponent.RegisterDefenseEvaluator(new ChipBlock());
		lethal.HealthComponent.SetHealth(TestFactories.SpellAmount(frost.Definition.DamageScaleByLevel[0]), 50);
		AssertBool(frost.Cast(TestFactories.CastContext(harness.Player, TestFactories.SpellPower(1)), new RandomNumberGenerator { Seed = 2 })).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => lethal.HealthComponent.IsDead);
		AssertFloat(immune.HealthComponent.CurrentHealth).IsEqual(50);
		AssertBool(immune.BuffController.HasCondition(frost.Definition.Frozen)).IsFalse();
		AssertBool(lethal.HealthComponent.IsDead).IsTrue();
		AssertBool(lethal.BuffController.HasCondition(frost.Definition.Frozen)).IsFalse();
		AssertFloat(guarded.HealthComponent.CurrentHealth).IsEqual(49);
		AssertBool(guarded.BuffController.HasCondition(frost.Definition.Frozen)).IsFalse();
	}

	[TestCase]
	public async Task RecastingRefreshesAndCancelPreservesOtherSources()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		harness.Player.GlobalPosition = Vector3.Zero;
		var monster = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(2, 0, 0), "Monster");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(monster);
		var random = new RandomNumberGenerator { Seed = 3 };
		var frost = TestFactories.GetSpell<FrostNovaSpell>(harness, "Frost Nova");
		var other = new object();
		monster.BuffController.ApplyStatus(frost.Definition.Frozen, other, 8);
		float afterFirst = 50 - TestFactories.SpellAmount(frost.Definition.DamageScaleByLevel[0]), afterSecond = afterFirst - TestFactories.SpellAmount(frost.Definition.DamageScaleByLevel[1]);
		AssertBool(frost.Cast(TestFactories.CastContext(harness.Player, TestFactories.SpellPower(1)), random)).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => monster.HealthComponent.CurrentHealth <= afterFirst);
		AssertBool(frost.Cast(TestFactories.CastContext(harness.Player, TestFactories.SpellPower(2)), random)).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => monster.HealthComponent.CurrentHealth <= afterSecond);
		AssertFloat(monster.HealthComponent.CurrentHealth).IsEqual(afterSecond);
		// Frozen by both sources (the nova also exposes the monster, apart from its freeze).
		AssertInt(monster.BuffController.ActiveBuffs.Count(buff => buff.Buff.Condition == frost.Definition.Frozen)).IsEqual(2);
		AssertFloat(monster.BuffController.ActiveBuffs.First(buff => ReferenceEquals(buff.Source, frost)).RemainingDuration)
			.IsEqualApprox(frost.Definition.FreezeSecondsByLevel[1], .05);
		frost.Cancel();
		AssertBool(monster.BuffController.HasCondition(frost.Definition.Frozen)).IsTrue();
		AssertInt(monster.BuffController.ActiveBuffs.Count(buff => buff.Buff.Condition == frost.Definition.Frozen)).IsEqual(1);
		monster.BuffController.RemoveStatuses(other);
		AssertBool(monster.BuffController.HasCondition(frost.Definition.Frozen)).IsFalse();
	}

	[TestCase]
	public async Task CancelDuringStatusNotificationStopsRemainingContacts()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		harness.Player.GlobalPosition = Vector3.Zero;
		var first = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(2, 0, 0), "AFirst");
		var second = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(0, 0, 2), "BSecond");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(first); TestFactories.PrepareCombatMonster(second);
		var frost = TestFactories.GetSpell<FrostNovaSpell>(harness, "Frost Nova");
		first.BuffController.BuffsChanged += () =>
		{
			if (first.BuffController.HasCondition(frost.Definition.Frozen)) frost.Cancel();
		};
		AssertBool(frost.Cast(TestFactories.CastContext(harness.Player, TestFactories.SpellPower(1)), new RandomNumberGenerator { Seed = 4 })).IsTrue();
		await TestFactories.AwaitAreaContact(runner, frost.VisualScene, frost.Definition.RadiusByLevel[0], frost.Definition.ContactDelay);
		AssertFloat(first.HealthComponent.CurrentHealth).IsEqual(50 - TestFactories.SpellAmount(frost.Definition.DamageScaleByLevel[0]));
		AssertFloat(second.HealthComponent.CurrentHealth).IsEqual(50);
		AssertBool(first.BuffController.HasCondition(frost.Definition.Frozen)).IsFalse();
	}

	[TestCase]
	public async Task MonsterNovaCanDamageAndFreezeThePlayer()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		harness.Player.GlobalPosition = Vector3.Zero;
		harness.Player.HurtBoxComponent.Armor = 0;
		var monster = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(2, 0, 0), "Caster");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(monster);
		float before = harness.Player.HealthComponent.CurrentHealth;
		var frost = TestFactories.GetSpell<FrostNovaSpell>(harness, "Frost Nova");
		AssertBool(frost.Cast(TestFactories.CastContext(monster, TestFactories.SpellPower(1)), new RandomNumberGenerator { Seed = 5 })).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => harness.Player.HealthComponent.CurrentHealth < before);
		AssertFloat(harness.Player.HealthComponent.CurrentHealth).IsEqual(before - TestFactories.SpellAmount(frost.Definition.DamageScaleByLevel[0]));
		AssertBool(harness.Player.BuffController.HasCondition(frost.Definition.Frozen)).IsTrue();
		AssertFloat(monster.HealthComponent.CurrentHealth).IsEqual(50);
	}
}
