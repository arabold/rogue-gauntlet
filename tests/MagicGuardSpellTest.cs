namespace RogueGauntlet.Tests;

using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The damage pool and reflection rules every guard shares. Guard definitions differ only in element, capacity and
/// reflection, so Ember Ward, the one ward in play, stands for all of them.
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class MagicGuardSpellTest
{
	/// <summary>Each attacker takes its share of the reflection, carrying the ward's effect: Ember Ward's burn.</summary>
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
		var guard = TestFactories.GetSpell<MagicGuardSpell>(harness, "Ember Ward").Definition;
		float hit = TestFactories.SpellAmount(guard.CapacityScaleByLevel[0]) / 4;
		AssertBool(TestFactories.CastSpell(harness, "Ember Ward", 1)).IsTrue();
		float health = harness.Player.HealthComponent.CurrentHealth;
		Hit(harness.Player, first, hit); Hit(harness.Player, second, hit);
		AssertFloat(harness.Player.HealthComponent.CurrentHealth).IsEqual(health);
		var burning = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/burning.tres");
		foreach (var attacker in new[] { first, second })
		{
			AssertFloat(attacker.HealthComponent.CurrentHealth).IsLess(50);
			AssertBool(attacker.BuffController.HasCondition(burning)).IsTrue();
		}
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

	/// <summary>A new cast replaces a drained ward at full capacity, and cancelling ends it.</summary>
	[TestCase]
	public async Task ARecastRefillsTheWardAndCancelEndsIt()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var attacker = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(2, 0, 0), "Attacker");
		await TestFactories.AwaitPhysicsFrames(runner, 2); TestFactories.PrepareCombatMonster(attacker);
		attacker.HealthComponent.SetHealth(500, 500);
		harness.Player.HurtBoxComponent.Armor = 0;
		var ward = TestFactories.GetSpell<MagicGuardSpell>(harness, "Ember Ward");
		float drain = TestFactories.SpellAmount(ward.Definition.CapacityScaleByLevel[0]) - 1;
		AssertBool(TestFactories.CastSpell(harness, "Ember Ward", 1)).IsTrue();
		float health = harness.Player.HealthComponent.CurrentHealth;
		Hit(harness.Player, attacker, drain);
		AssertBool(TestFactories.CastSpell(harness, "Ember Ward", 1)).IsTrue();
		Hit(harness.Player, attacker, drain);
		AssertFloat(harness.Player.HealthComponent.CurrentHealth).IsEqual(health);
		ward.Cancel();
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
		AssertBool(TestFactories.CastSpell(harness, "Ember Ward", 1)).IsTrue();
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
