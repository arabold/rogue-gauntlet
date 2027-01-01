namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Flash Freeze's freeze on real actors: only a hit that damages a living target freezes it, a frozen monster takes half
/// again from every hit, a repeat refreshes the one freeze, and a gatekeeper is never frozen. Which actors a cast reaches
/// is the shared area rule (<see cref="AreaDamageSpellTest"/>).
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class FrostNovaCombatTest
{
	/// <summary>The nova's freeze entry.</summary>
	private static StateEffect Freeze(AreaDamageSpell frost) => frost.Definition.Effects.OfType<StateEffect>().Single(effect => effect.State == ActorState.Stunned);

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
		var frost = TestFactories.GetSpell<AreaDamageSpell>(harness, "Flash Freeze");
		var frozen = Freeze(frost).Look;
		immune.HurtBoxComponent.Invulnerable = true;
		guarded.HurtBoxComponent.RegisterDefenseEvaluator(new ChipBlock());
		lethal.HealthComponent.SetHealth(TestFactories.SpellAmount(frost.Definition.DamageScaleByLevel[1]), 50);
		AssertBool(frost.Cast(TestFactories.CastContext(harness.Player, TestFactories.SpellPower(2)), new RandomNumberGenerator { Seed = 2 })).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => lethal.HealthComponent.IsDead && guarded.HealthComponent.CurrentHealth < 50);
		AssertFloat(immune.HealthComponent.CurrentHealth).IsEqual(50);
		AssertBool(immune.BuffController.HasCondition(frozen)).IsFalse();
		AssertBool(lethal.BuffController.HasCondition(frozen)).IsFalse();
		AssertFloat(guarded.HealthComponent.CurrentHealth).IsEqual(49);
		AssertBool(guarded.BuffController.HasCondition(frozen)).IsFalse();
	}

	/// <summary>
	/// One nova on a frozen monster, a free one and a gatekeeper: the frozen one takes half again and keeps one freeze, the
	/// free one freezes, and the gatekeeper takes the plain hit and stays free, as it shrugs off every state that would
	/// take it out of the fight (stunned or confused) while lesser ones, a chill, still land.
	/// </summary>
	[TestCase]
	public async Task AFrozenMonsterTakesHalfAgainARepeatRefreshesItAndAGatekeeperShrugsItOff()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		harness.Player.GlobalPosition = Vector3.Zero;
		var held = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(2, 0, 0), "Held");
		var free = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(-2, 0, 0), "Free");
		var gatekeeper = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(0, 0, 3), "Gatekeeper",
			"res://scenes/enemies/minotaur/minotaur.tscn");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(held); TestFactories.PrepareCombatMonster(free); TestFactories.PrepareCombatMonster(gatekeeper);
		var frost = TestFactories.GetSpell<AreaDamageSpell>(harness, "Flash Freeze");
		var freeze = Freeze(frost);
		held.BuffController.ApplyBuff(new StateEffect { State = freeze.State, Seconds = 8, Look = freeze.Look });
		float amount = TestFactories.SpellAmount(frost.Definition.DamageScaleByLevel[1]);
		AssertBool(frost.Cast(TestFactories.CastContext(harness.Player, TestFactories.SpellPower(2)), new RandomNumberGenerator { Seed = 3 })).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => held.HealthComponent.CurrentHealth < 50
			&& free.HealthComponent.CurrentHealth < 50 && gatekeeper.HealthComponent.CurrentHealth < 50);
		AssertFloat(free.HealthComponent.CurrentHealth).IsEqualApprox(50 - amount, .01);
		AssertFloat(gatekeeper.HealthComponent.CurrentHealth).IsEqualApprox(50 - amount, .01);
		AssertBool(gatekeeper.BuffController.HasState(ActorState.Stunned)).IsFalse();
		AssertObject(gatekeeper.BuffController.ApplyBuff(new StateEffect { State = ActorState.Confused, Seconds = 4 }))
			.IsEqual(BuffApplication.Rejected);
		AssertObject(gatekeeper.BuffController.ApplyBuff(new StateEffect { State = ActorState.Slowed, Seconds = 4 }))
			.IsEqual(BuffApplication.Applied);
		AssertFloat(held.HealthComponent.CurrentHealth).IsEqualApprox(50 - amount * StateEffect.VulnerableDamageScale, .01);
		// The nova's own freeze refreshes the one already there: one activation, still the longer of the two.
		var freezes = held.BuffController.ActiveBuffs.Where(buff => buff.Effect.Look == freeze.Look).ToArray();
		AssertInt(freezes.Length).IsEqual(1);
		AssertFloat(freezes[0].RemainingDuration).IsGreater(freeze.AmountAt(2));
		AssertBool(free.BuffController.HasCondition(freeze.Look)).IsTrue();
	}

	[TestCase]
	public async Task LevelOneNovaChillsAndAppliesVulnerableWithoutFreezingAndHidesZeroFreezeFromDescription()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		harness.Player.GlobalPosition = Vector3.Zero;
		var target = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(2, 0, 0), "Target");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(target);
		var frost = TestFactories.GetSpell<AreaDamageSpell>(harness, "Flash Freeze");
		AssertBool(Freeze(frost).ActsAt(1)).IsFalse();
		string[] level1Lines = Effect.DescribeAll(frost.Definition.Effects, level: 1).Select(line => line.Text).ToArray();
		AssertInt(level1Lines.Length).IsEqual(2);
		AssertBool(level1Lines.Any(line => line.Contains("0 s"))).IsFalse();
		AssertArray(Effect.DescribeAll(frost.Definition.Effects, level: 2).Select(line => line.Text)).Contains(Freeze(frost).Describe(2));

		AssertBool(frost.Cast(TestFactories.CastContext(harness.Player, TestFactories.SpellPower(1)), new RandomNumberGenerator { Seed = 4 })).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => target.HealthComponent.CurrentHealth < 50);
		AssertBool(target.BuffController.HasState(ActorState.Slowed)).IsTrue();
		AssertBool(target.BuffController.HasState(ActorState.Vulnerable)).IsTrue();
		AssertBool(target.BuffController.HasState(ActorState.Stunned)).IsFalse();
	}

	[TestCase]
	public async Task RareCrystalPowerScalesFrostFreezeDurationWithoutScalingVulnerableMark()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		harness.Player.GlobalPosition = Vector3.Zero;
		var target = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(2, 0, 0), "Target");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(target);
		var frost = TestFactories.GetSpell<AreaDamageSpell>(harness, "Flash Freeze");
		var freeze = Freeze(frost);
		float expectedFreeze = freeze.AmountAt(2) * 1.3f;

		AssertBool(frost.Cast(TestFactories.CastContext(harness.Player, new SpellPower(2, TestFactories.SpellHit, EffectScale: 1.3f)), new RandomNumberGenerator { Seed = 6 })).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => target.BuffController.HasCondition(freeze.Look));
		var applied = target.BuffController.ActiveBuffs.Single(buff => buff.Effect.Look == freeze.Look);
		AssertFloat(applied.RemainingDuration).IsEqualApprox(expectedFreeze, .1f);
		var vulnerable = target.BuffController.ActiveBuffs.Single(buff => buff.Effect is StateEffect { State: ActorState.Vulnerable });
		AssertFloat(vulnerable.RemainingDuration).IsEqualApprox(4f, .1f);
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
		var frost = TestFactories.GetSpell<AreaDamageSpell>(harness, "Flash Freeze");
		AssertBool(frost.Cast(TestFactories.CastContext(monster, TestFactories.SpellPower(2)), new RandomNumberGenerator { Seed = 5 })).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => harness.Player.HealthComponent.CurrentHealth < before);
		AssertFloat(harness.Player.HealthComponent.CurrentHealth).IsEqual(before - TestFactories.SpellAmount(frost.Definition.DamageScaleByLevel[1]));
		AssertBool(harness.Player.BuffController.HasCondition(Freeze(frost).Look)).IsTrue();
		AssertFloat(monster.HealthComponent.CurrentHealth).IsEqual(50);
	}
}