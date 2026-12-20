namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Slice 2 tactical variety harness tests: 5 rig-verified dodgers & Skeleton Warrior without dodge, dormant/awake
/// Gargoyle Statue, Crossbowman 0.6 s aim lock, Zombie Walker rot_cloud death hazard, Troll 1.8 s Regenerate
/// interruption, and untelegraphed Travels beast lunges.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public partial class Slice2MonsterTacticsTest
{
	private static readonly string[] DodgerScenes =
	[
		"res://scenes/enemies/orc/orc_spearman.tscn",
		"res://scenes/enemies/kobold/kobold.tscn",
		"res://scenes/enemies/cultist/cultist_zealot.tscn",
		"res://scenes/enemies/gargoyle/gargoyle.tscn",
		"res://scenes/enemies/succubus/succubus.tscn",
	];

	private const string GargoyleStatueScene = "res://scenes/enemies/gargoyle/gargoyle_statue.tscn";
	private const string CrossbowScene = "res://scenes/enemies/skeleton/skeleton_crossbow.tscn";
	private const string ZombieScene = "res://scenes/enemies/undead/zombie_walker.tscn";
	private const string TrollScene = "res://scenes/enemies/troll/troll.tscn";
	private const string RatScene = "res://scenes/enemies/rat/rat.tscn";
	private const string WerewolfScene = "res://scenes/enemies/werewolf/werewolf.tscn";

	[TestCase]
	public async Task FiveDodgersEvadeWhenProvokedWhileSkeletonWarriorHasNoDodge()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		TestFactories.MovePracticeTargetAway(harness);

		var warrior = TestFactories.SpawnHarnessMonster(harness, TestFactories.WarriorScene, 2.2f);
		AssertObject(warrior.DodgeComponent).IsNull();
		warrior.QueueFree();
		await TestFactories.AwaitPhysicsFrames(runner, 1);

		harness.Player.Stats.BaseStrength = 20;
		AssertBool(harness.ExecuteCommand("equip", "res://scenes/items/weapons/battleaxe_starter.tres")).IsTrue();

		foreach (string scenePath in DodgerScenes)
		{
			var actor = TestFactories.SpawnHarnessMonster(harness, scenePath, 2.0f);
			actor.HealthComponent.SetHealth(400, 400);
			AssertObject(actor.DodgeComponent).IsNotNull();
			AssertObject(actor.DefenseController).IsNotNull();
			actor.DefenseController.Mode = EnemyDefenseMode.Dodge;
			actor.DefenseController.ReactionDelay = 0.01f;

			bool dodged = false;
			actor.DodgeComponent.DodgeStarted += _ => dodged = true;
			harness.Attack();
			await TestFactories.AwaitPhysicsUntil(runner, () => dodged, 2);
			AssertBool(dodged).OverrideFailureMessage($"{scenePath} did not dodge.").IsTrue();

			actor.QueueFree();
			await TestFactories.AwaitPhysicsUntil(runner, () => !harness.Player.AttackController.IsAttacking, 2);
		}
	}

	[TestCase]
	public async Task GargoyleStatueDoesNotDodgeWhileDormantAndDodgesOnceAwake()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		TestFactories.MovePracticeTargetAway(harness);

		var statue = TestFactories.SpawnHarnessMonster(harness, GargoyleStatueScene, 2.2f);
		statue.AmbushComponent.WakeDelay = 5.0f;
		statue.DefenseController.Mode = EnemyDefenseMode.Dodge;
		statue.DefenseController.ReactionDelay = 0.01f;

		bool dodged = false;
		statue.DodgeComponent.DodgeStarted += _ => dodged = true;
		harness.Attack();
		await TestFactories.AwaitPhysicsUntil(runner, () => !harness.Player.AttackController.IsAttacking, 2);
		AssertBool(dodged).IsFalse();

		await TestFactories.AwaitPhysicsUntil(runner, () => !statue.AmbushComponent.IsDormant, 6);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		harness.Attack();
		await TestFactories.AwaitPhysicsUntil(runner, () => dodged, 2);
		AssertBool(dodged).IsTrue();
	}

	[TestCase]
	public async Task CrossbowmanFreezesAimForPointSixSecondsSoSidestepMisses()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		TestFactories.MovePracticeTargetAway(harness);

		var crossbow = TestFactories.SpawnHarnessMonster(harness, CrossbowScene, 9.0f);
		crossbow.HealthComponent.SetHealth(400, 400);
		AssertBool(await TestFactories.StartRangedAttack(runner, crossbow, harness.Player, new AttackStats(8, 8, 0))).IsTrue();
		var activeDef = crossbow.AttackController.CurrentAttack;
		AssertFloat(activeDef.ProjectileAimLockDuration).IsEqualApprox(0.6f, .001f);
		AssertFloat(activeDef.HitWindowStart).IsGreaterEqual(activeDef.ProjectileAimLockDuration);

		float startHp = harness.Player.HealthComponent.CurrentHealth;
		await TestFactories.AwaitPhysicsSeconds(runner, activeDef.HitWindowStart - activeDef.ProjectileAimLockDuration + 0.05f);
		TestFactories.PlaceAt(harness.Player, harness.Player.Position + Vector3.Right * 4.0f);
		await TestFactories.AwaitPhysicsUntil(runner, () => !crossbow.AttackController.IsAttacking, 3);
		AssertFloat(harness.Player.HealthComponent.CurrentHealth).IsEqual(startHp);
	}

	[TestCase]
	public async Task ZombieWalkerDeathSpawnsStandaloneRotCloudThatPoisonsHero()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		TestFactories.MovePracticeTargetAway(harness);

		var zombie = TestFactories.SpawnHarnessMonster(harness, ZombieScene, 1.0f);
		AssertFloat(zombie.DeathComponent.DeathEffectHeight).IsEqualApprox(0f, .001f);
		Vector3 deathSpot = zombie.GlobalPosition;
		zombie.HealthComponent.TakeDamage(zombie.HealthComponent.MaxHealth + 100);

		await TestFactories.AwaitPhysicsFrames(runner, 3);
		var cloud = TestFactories.NearestPatch(harness, deathSpot);
		AssertObject(cloud).IsNotNull();
		AssertFloat(cloud.GlobalPosition.HorizontalDistanceTo(deathSpot)).IsLess(0.25f);

		var poisoned = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/poisoned.tres");
		await TestFactories.AwaitPhysicsUntil(runner, () => harness.Player.BuffController.HasCondition(poisoned), 2);
		AssertBool(harness.Player.BuffController.HasCondition(poisoned)).IsTrue();
	}

	[TestCase]
	public async Task TrollRegenerateWindUpIsInterruptedByPoiseBreakBeforeHealing()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		TestFactories.MovePracticeTargetAway(harness);

		var troll = TestFactories.SpawnHarnessMonster(harness, TrollScene, 2.2f);
		troll.HealthComponent.SetHealth(100, 200);
		var action = troll.Definition.Behavior.Combat.Actions.OfType<MonsterSpellAction>().First(a => a.ResourceName == "Regenerate");
		var ctx = new EnemyContext(troll, null, null, null, troll.Definition.Behavior, _ => { }) { Target = harness.Player };
		AssertInt((int)action.TryStart(ctx, troll, out _)).IsEqual((int)ActorActionRequestResult.Success);
		AssertBool(troll.AttackController.IsAttacking).IsTrue();

		float hpBeforeBreak = troll.HealthComponent.CurrentHealth;
		AssertBool(harness.ExecuteCommand("equip", "res://scenes/items/weapons/battleaxe_starter.tres")).IsTrue();
		harness.Player.Stats.BaseStrength = 20;
		for (int i = 0; i < 4 && troll.AttackController.IsAttacking; i++)
		{
			harness.Attack();
			await TestFactories.AwaitPhysicsUntil(runner, () => !harness.Player.AttackController.IsAttacking || !troll.AttackController.IsAttacking, 2);
		}
		await TestFactories.AwaitPhysicsSeconds(runner, 0.5f);
		AssertBool(troll.BuffController.ActiveBuffs.Count > 0).IsFalse();
		AssertFloat(troll.HealthComponent.CurrentHealth).IsLessEqual(hpBeforeBreak);
	}

	[TestCase]
	public async Task BeastLungesSuppressFloorWarningWhileBlackAntChargeKeepsWarning()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		TestFactories.MovePracticeTargetAway(harness);

		var rat = TestFactories.SpawnHarnessMonster(harness, RatScene, 3.0f);
		var rush = rat.Definition.Behavior.Combat.Actions.OfType<MonsterAttackAction>().First(a => a.ResourceName == "rush");
		AssertBool(rush.Attack.Travels).IsTrue();
		AssertBool(rush.Attack.SuppressWarning).IsTrue();
		AssertBool(rat.AttackController.TryPrepareAttack(rush.Attack, rush.Style, rush.Duration, out var ratPrepared)
			&& rat.AttackController.StartAttack(ratPrepared, new AttackStats(2, 3, 0), 1)).IsTrue();
		AssertBool(rat.AttackController.Indicator.Visible).IsFalse();
		rat.QueueFree();

		var werewolf = TestFactories.SpawnHarnessMonster(harness, WerewolfScene, 5.0f);
		var pounce = werewolf.Definition.Behavior.Combat.Actions.OfType<MonsterAttackAction>().First(a => a.ResourceName == "Pounce");
		AssertBool(pounce.Attack.Travels).IsTrue();
		AssertBool(pounce.Attack.SuppressWarning).IsTrue();
		AssertBool(werewolf.AttackController.TryPrepareAttack(pounce.Attack, pounce.Style, pounce.Duration, out var wolfPrepared)
			&& werewolf.AttackController.StartAttack(wolfPrepared, new AttackStats(15, 25, 0), 1)).IsTrue();
		AssertBool(werewolf.AttackController.Indicator.Visible).IsFalse();
		werewolf.QueueFree();

		var soldierAnt = TestFactories.Load<EnemyCombatProfile>("res://scenes/enemies/ant/soldier_ant_combat.tres");
		AssertBool(soldierAnt.Actions.Any(a => a.ResourceName == "Charge")).IsFalse();
		var blackAnt = TestFactories.Load<EnemyCombatProfile>("res://scenes/enemies/ant/black_ant_combat.tres");
		var charge = blackAnt.Actions.OfType<MonsterAttackAction>().First(a => a.ResourceName == "Charge");
		AssertBool(charge.Attack.Travels).IsTrue();
		AssertBool(charge.Attack.SuppressWarning).IsFalse();
		await TestFactories.AwaitPhysicsFrames(runner, 1);
	}
}
