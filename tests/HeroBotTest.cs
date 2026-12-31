namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>The balance model's hero bot plays the real hero through its input.</summary>
[TestSuite]
public class HeroBotTest
{
	[TestCase]
	[RequireGodotRuntime]
	public async Task WalksUpToAMonsterAndKillsIt()
	{
		var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 4);
		TestFactories.MovePracticeTargetAway(harness);
		var monster = TestFactories.SpawnHarnessMonster(harness, TestFactories.MinionScene, 8);
		harness.Player.InputComponent.DeviceEnabled = false;
		var skill = new HeroBotSkill(.5f, .1f, 1, 1, .08f, .2f, .1f, .5f);
		harness.Arena.AddChild(new HeroBot(harness.Player, skill, () => monster.IsDead ? null : monster, harness.Arena.Bounds, 1));

		await TestFactories.AwaitPhysicsUntil(runner, () => monster.IsDead, 30);

		AssertThat(monster.IsDead).IsTrue();
	}

	/// <summary>The bot trades blows it hardly feels, dodges ones that hurt, and gets behind an armored monster.</summary>
	[TestCase(100000, 0, false, false)]
	[TestCase(60, 0, true, false)]
	[TestCase(100000, 200, true, true)]
	[RequireGodotRuntime]
	public async Task DodgesOnlyWhatIsWorthIt(int heroHealth, int armor, bool dodges, bool flanks)
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 4);
		TestFactories.MovePracticeTargetAway(harness);
		Player hero = harness.Player;
		var monster = TestFactories.SpawnHarnessMonster(harness, TestFactories.MinionScene, 3);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		harness.Monsters.AIEnabled = true;
		monster.HealthComponent.SetHealth(100000, 100000);
		monster.HurtBoxComponent.Armor = armor;
		hero.Stats.BaseMaxHealth = heroHealth;
		hero.InputComponent.DeviceEnabled = false;
		var skill = new HeroBotSkill(.2f, 0, 1, 1, .08f, 0, .1f, .1f);
		harness.Arena.AddChild(new HeroBot(hero, skill, () => monster, harness.Arena.Bounds, 1));
		bool dodged = false, behind = false;
		int attacks = 0;
		monster.AttackController.AttackFinished += (_, _) => attacks++;

		await TestFactories.AwaitPhysicsUntil(runner, () =>
		{
			hero.HealthComponent.SetHealth(hero.Stats.MaxHealth, hero.Stats.MaxHealth);
			dodged |= hero.DodgeComponent.RecoveryRemaining > 0;
			behind |= dodged && monster.MovementComponent.LookAtDirection.Dot(hero.GlobalPosition - monster.GlobalPosition) < 0;
			return attacks >= 4 || (dodged && behind == flanks);
		}, 60);

		if (!dodges) AssertThat(attacks).IsGreaterEqual(4);
		AssertThat(dodged).IsEqual(dodges);
		if (flanks) AssertThat(behind).IsTrue();
	}

	/// <summary>Played as a class, the bot shoots a pack from a distance and spends a special bolt and the class move on it.</summary>
	[TestCase]
	[RequireGodotRuntime]
	public async Task PlaysARogueWithBoltsAndSmoke()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 4);
		TestFactories.MovePracticeTargetAway(harness);
		Player hero = harness.Player;
		hero.ClassAction.Action = TestFactories.Load<ClassAction>("res://scenes/player/classes/actions/smoke/smoke_bomb_action.tres");
		TestFactories.Equip(hero, TestFactories.Load<Item>("res://scenes/items/weapons/crossbow.tres"), EquipmentSlot.WeaponHand);
		AssertThat(hero.InventoryController.PickupItem(ItemFactory.Create(TestFactories.Load<Item>("res://scenes/items/bolts/bolt_triple.tres")), 5)).IsTrue();
		Vector3 start = hero.GlobalPosition;
		EnemyBase[] pack = [.. new[] { 2, 3 }.Select(metres => TestFactories.SpawnCombatMonster(runner.Scene(), start + Vector3.Forward * metres, $"Pack{metres}"))];
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		foreach (EnemyBase monster in pack) monster.HealthComponent.SetHealth(300, 300);
		hero.InputComponent.DeviceEnabled = false;
		int bolts = hero.Inventory.LoadedBolts.Quantity;
		bool smoked = false;
		var skill = new HeroBotSkill(.5f, .1f, 1, 1, .08f, .2f, .1f, .5f);
		harness.Arena.AddChild(new HeroBot(hero, skill, () => pack.FirstOrDefault(AttackController.IsLivingTarget), harness.Arena.Bounds, 1)
		{ PlaysClass = true, UsesClassMove = true });

		await TestFactories.AwaitPhysicsUntil(runner, () =>
		{
			hero.HealthComponent.SetHealth(hero.Stats.MaxHealth, hero.Stats.MaxHealth);
			smoked |= hero.ClassAction.RechargeRemaining > 0;
			return !pack.Any(AttackController.IsLivingTarget);
		}, 60);

		AssertThat(pack.Any(AttackController.IsLivingTarget)).IsFalse();
		AssertThat(smoked).OverrideFailureMessage("The bot never used the class move").IsTrue();
		AssertThat(hero.Inventory.LoadedBolts.Quantity).OverrideFailureMessage("The bot never fired a special bolt").IsLess(bolts);
	}
}
