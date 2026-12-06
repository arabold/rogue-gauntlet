namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The rules of the one effect list on real monsters: health lands through the hurtbox past armor and Vulnerable
/// raises it, health over time heals by the tick, a burn ticks a share of the hit that lit it (harder on a held
/// monster), Slowed halves movement while it lasts, an attribute potion raises its attribute for good without healing,
/// and every entry lands at its chance on a seeded stream. Freezes
/// (<see cref="ActorFrozenStatusTest"/>), marks (<see cref="CombatPositioningTest"/>), pushes (<see cref="GustCombatTest"/>),
/// cures (<see cref="StatusConditionTest"/>) and stat changes (<see cref="ActiveBuffTest"/>) have their own suites;
/// the ward side of a burn is <see cref="MagicGuardSpellTest"/>.
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class EffectRulesTest
{
	[TestCase]
	public async Task HealthSlowAndVulnerableActOnARealMonster()
	{
		using var runner = TestFactories.LoadCombatHarness();
		await TestFactories.SettleCombatHarness(runner, 5);
		var monster = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(3, 0, 0), "Target");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(monster);
		monster.HurtBoxComponent.Armor = 10;
		monster.HealthComponent.SetHealth(30, 50);
		var target = (IBuffTarget)monster;

		AssertBool(new HealthEffect { Points = .2f, OfMaxHealth = true }.TryApply(target, default)).IsTrue();
		AssertFloat(monster.HealthComponent.CurrentHealth).IsEqualApprox(40, .001);
		// A loss passes armor; a Vulnerable target takes it half again.
		new HealthEffect { Points = -4 }.TryApply(target, default);
		AssertFloat(monster.HealthComponent.CurrentHealth).IsEqualApprox(36, .001);
		new StateEffect { State = ActorState.Vulnerable, Seconds = 5 }.TryApply(target, default);
		new HealthEffect { Points = -4 }.TryApply(target, default);
		AssertFloat(monster.HealthComponent.CurrentHealth).IsEqualApprox(30, .001);

		// Two ticks of two points heal four, then it ends; a slow halves movement meanwhile, until it ends.
		var regeneration = new HealthOverTime { Points = 2, Seconds = 2 };
		regeneration.TryApply(target, default);
		AssertBool(new StateEffect { State = ActorState.Slowed, Seconds = 1 }.TryApply(target, default)).IsTrue();
		AssertFloat(monster.MovementComponent.StatusSpeedFactor).IsEqual(.5f);
		await TestFactories.AwaitPhysicsUntil(runner, () => !monster.BuffController.HasState(ActorState.Slowed), 2);
		AssertFloat(monster.MovementComponent.StatusSpeedFactor).IsEqual(1f);
		await TestFactories.AwaitPhysicsUntil(runner, () => !monster.BuffController.HasEquivalent(regeneration), 2);
		AssertFloat(monster.HealthComponent.CurrentHealth).IsEqualApprox(34, .001);
	}

	[TestCase]
	public async Task AnAttributePotionRaisesItsAttributeForGoodWithoutHealing()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var player = harness.Player;
		var health = player.HealthComponent;
		health.TakeDamage(10);
		float vitality = player.Stats.Vitality, maxHealth = health.MaxHealth, missing = maxHealth - health.CurrentHealth;

		TestFactories.Load<ConsumableItem>("res://scenes/items/potions/potion_vitality_large.tres").PerformAction(player);
		AssertFloat(player.Stats.Vitality).IsGreater(vitality);
		// Vitality raised the maximum; current health rose with it, so the damage taken stays.
		AssertFloat(health.MaxHealth).IsGreater(maxHealth);
		AssertFloat(health.MaxHealth - health.CurrentHealth).IsEqualApprox(missing, .001);
	}

	[TestCase]
	public async Task ABurnTicksByTheHitThatLitItAndHarderOnAHeldMonster()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var free = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(2, 0, 0), "Free");
		var held = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(-2, 0, 0), "Held");
		await TestFactories.AwaitPhysicsFrames(runner, 2); TestFactories.PrepareCombatMonster(free); TestFactories.PrepareCombatMonster(held);
		var burn = new HealthOverTime { HitShare = .25f, Element = DamageElement.Fire, Ticks = 2, Seconds = 1,
			Look = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/burning.tres") };
		held.BuffController.ApplyBuff(new StateEffect { State = ActorState.Stunned, Seconds = 8 });
		foreach (var monster in new[] { free, held })
		{
			monster.BuffController.ApplyBuff(burn, new EffectContext(0, 8, harness.Player, DamageSourceFlags.Player));
			monster.BuffController.ApplyBuff(burn, new EffectContext(0, 4, harness.Player, DamageSourceFlags.Player));
		}
		await TestFactories.AwaitPhysicsUntil(runner, () => !free.Burning && !held.Burning);
		float burned = burn.LossPerSecond(8);
		AssertFloat(free.HealthComponent.CurrentHealth).IsEqualApprox(50 - burned, .01);
		AssertFloat(held.HealthComponent.CurrentHealth).IsEqualApprox(50 - burned * StateEffect.VulnerableDamageScale, .01);
	}

	[TestCase]
	public void AnEntryLandsAtItsChanceAndASeedReplaysIt()
	{
		var controller = TestFactories.AddToSceneTree(new BuffController());
		// No look, so every landing stacks and counts.
		var venom = new StateEffect { State = ActorState.Slowed, Seconds = 60, Chance = .35f };
		int Landings(ulong seed)
		{
			controller.ClearBuffs();
			var random = new RandomNumberGenerator { Seed = seed };
			for (int roll = 0; roll < 400; roll++) venom.TryApply(controller.Target, new EffectContext(Random: random));
			return controller.ActiveBuffs.Count;
		}

		int landed = Landings(7);
		AssertInt(landed).IsBetween(110, 170);
		AssertInt(Landings(7)).IsEqual(landed);
		AssertString(Effect.DescribeAll([venom]).Single()).EndsWith("(35% chance)");
	}
}
