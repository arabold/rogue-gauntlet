namespace RogueGauntlet.Tests;

using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The damage pool and reflection rules every guard shares. Guard definitions differ only in element, capacity and
/// reflection, so one guard stands for all of them.
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class MagicGuardSpellTest
{
	/// <summary>Each attacker takes its share of the reflection, carrying the ward's effect: a Stone Ward's stagger.</summary>
	[TestCase]
	public async Task GuardsAbsorbAndReflectToEveryAttacker()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var first = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(2, 0, 0), "First");
		var second = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(-2, 0, 0), "Second");
		await TestFactories.AwaitPhysicsFrames(runner, 2); TestFactories.PrepareCombatMonster(first); TestFactories.PrepareCombatMonster(second);
		harness.Player.HurtBoxComponent.Armor = 0;
		// Two hits that together fill half the guard.
		var guard = TestFactories.GetSpell<MagicGuardSpell>(harness, "Stone Ward").Definition;
		float hit = TestFactories.SpellAmount(guard.CapacityScaleByLevel[0]) / 4;
		AssertBool(TestFactories.CastSpell(harness, "Stone Ward", 1)).IsTrue();
		float health = harness.Player.HealthComponent.CurrentHealth;
		Hit(harness.Player, first, hit); Hit(harness.Player, second, hit);
		AssertFloat(harness.Player.HealthComponent.CurrentHealth).IsEqual(health);
		AssertBool(first.HealthComponent.CurrentHealth < 50).IsTrue();
		AssertBool(second.HealthComponent.CurrentHealth < 50).IsTrue();
		float stagger = guard.PayloadAt(1).Carry(default).PoiseDamage;
		AssertFloat(stagger).IsGreater(0);
		foreach (var attacker in new[] { first, second })
			AssertFloat(attacker.HurtBoxComponent.Poise.Current).IsEqual(attacker.HurtBoxComponent.Poise.Maximum - stagger);
	}

	[TestCase]
	public async Task DepletionReflectsTheAbsorbedPortionThenPassesOverflowToHealth()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var attacker = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(2, 0, 0), "Attacker");
		await TestFactories.AwaitPhysicsFrames(runner, 2); TestFactories.PrepareCombatMonster(attacker);
		harness.Player.HurtBoxComponent.Armor = 0;
		var guard = TestFactories.GetSpell<MagicGuardSpell>(harness, "Ember Ward").Definition;
		float capacity = TestFactories.SpellAmount(guard.CapacityScaleByLevel[0]);
		AssertBool(TestFactories.CastSpell(harness, "Ember Ward", 1)).IsTrue();
		float health = harness.Player.HealthComponent.CurrentHealth;
		Hit(harness.Player, attacker, capacity + 5);
		AssertFloat(harness.Player.HealthComponent.CurrentHealth).IsEqual(health - 5);
		AssertFloat(attacker.HealthComponent.CurrentHealth).IsEqual(50 - capacity * guard.ReflectionByLevel[0]);
		Hit(harness.Player, attacker, 4);
		AssertFloat(attacker.HealthComponent.CurrentHealth).IsEqual(50 - capacity * guard.ReflectionByLevel[0]);
	}

	[TestCase]
	public async Task LethalOverflowStillReflectsTheAbsorbedDamage()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var attacker = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(2, 0, 0), "Attacker");
		await TestFactories.AwaitPhysicsFrames(runner, 2); TestFactories.PrepareCombatMonster(attacker);
		harness.Player.HurtBoxComponent.Armor = 0;
		harness.Player.HealthComponent.SetHealth(4, 100);
		var guard = TestFactories.GetSpell<MagicGuardSpell>(harness, "Ember Ward").Definition;
		AssertBool(TestFactories.CastSpell(harness, "Ember Ward", 1)).IsTrue();
		Hit(harness.Player, attacker, TestFactories.SpellAmount(guard.CapacityScaleByLevel[0]) + 100);
		AssertBool(harness.Player.HealthComponent.IsDead).IsTrue();
		AssertFloat(attacker.HealthComponent.CurrentHealth).IsEqual(50 - TestFactories.SpellAmount(guard.CapacityScaleByLevel[0]) * guard.ReflectionByLevel[0]);
	}

	[TestCase]
	public async Task NewGuardReplacesOldAndCancelRemovesOnlyItsOwnGuard()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var attacker = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(2, 0, 0), "Attacker");
		await TestFactories.AwaitPhysicsFrames(runner, 2); TestFactories.PrepareCombatMonster(attacker);
		harness.Player.HurtBoxComponent.Armor = 0;
		AssertBool(TestFactories.CastSpell(harness, "Ember Ward", 1)).IsTrue();
		AssertBool(TestFactories.CastSpell(harness, "Stone Ward", 1)).IsTrue();
		TestFactories.GetSpell<MagicGuardSpell>(harness, "Ember Ward").Cancel();
		float health = harness.Player.HealthComponent.CurrentHealth;
		Hit(harness.Player, attacker, 4);
		AssertFloat(harness.Player.HealthComponent.CurrentHealth).IsEqual(health);
		TestFactories.GetSpell<MagicGuardSpell>(harness, "Stone Ward").Cancel();
		Hit(harness.Player, attacker, 4);
		AssertFloat(harness.Player.HealthComponent.CurrentHealth).IsEqual(health - 4);
	}

	/// <summary>A burn lands like a hit, so a ward soaks its ticks; a tick answers no blow, so it reflects nothing.</summary>
	[TestCase]
	public async Task AWardSoaksABurnWithoutReflectingIt()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var attacker = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(2, 0, 0), "Attacker");
		await TestFactories.AwaitPhysicsFrames(runner, 2); TestFactories.PrepareCombatMonster(attacker);
		AssertBool(TestFactories.CastSpell(harness, "Frost Ward", 1)).IsTrue();
		float health = harness.Player.HealthComponent.CurrentHealth;
		var burn = new HealthOverTime { HitShare = .25f, Element = DamageElement.Fire, Ticks = 2,
			Look = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/burning.tres") };
		harness.Player.BuffController.ApplyBuff(burn, new EffectContext(1, 8, attacker, DamageSourceFlags.Enemy));
		AssertBool(harness.Player.Burning).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => !harness.Player.Burning);
		AssertFloat(harness.Player.HealthComponent.CurrentHealth).IsEqual(health);
		AssertFloat(attacker.HealthComponent.CurrentHealth).IsEqual(50);
	}

	private static void Hit(Player player, EnemyBase attacker, float damage)
	{
		var contact = new DamageContext { OwnerNode = attacker, SourceNode = attacker, Faction = DamageSourceFlags.Enemy,
			Amount = damage, IncomingDirection = Vector3.Left, DeliveryKind = DamageDeliveryKind.DirectMelee };
		player.ResolveDamage(in contact);
	}
}
