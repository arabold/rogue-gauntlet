namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Monster tactical variety harness tests: 4 rig-verified dodgers while Skeleton Warrior &amp; stone Gargoyle stay without
/// dodge, Crossbowman aim-lock tracking window, Zombie Walker rot_cloud death hazard, Ghoul stun, Troll 1.8 s
/// Regenerate interruption, and beast lunge warnings vs. PlagueRat untelegraphed rush.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public partial class MonsterTacticsTest
{
	private static readonly string[] DodgerScenes =
	[
		"res://scenes/enemies/orc/orc_spearman.tscn",
		"res://scenes/enemies/kobold/kobold.tscn",
		"res://scenes/enemies/cultist/cultist_zealot.tscn",
		"res://scenes/enemies/succubus/succubus.tscn",
	];

	private const string GargoyleScene = "res://scenes/enemies/gargoyle/gargoyle.tscn";
	private const string GargoyleStatueScene = "res://scenes/enemies/gargoyle/gargoyle_statue.tscn";
	private const string ZombieScene = "res://scenes/enemies/undead/zombie_walker.tscn";
	private const string GhoulScene = "res://scenes/enemies/undead/ghoul.tscn";
	private const string TrollScene = "res://scenes/enemies/troll/troll.tscn";
	private const string WerewolfScene = "res://scenes/enemies/werewolf/werewolf.tscn";

	[TestCase]
	public async Task FourDodgersEvadeWhenProvokedWhileSkeletonWarriorAndGargoyleHaveNoDodge()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;

		var warrior = TestFactories.SpawnHarnessMonster(harness, TestFactories.WarriorScene, 2.2f);
		AssertObject(warrior.DodgeComponent).IsNull();
		warrior.QueueFree();
		await TestFactories.AwaitPhysicsFrames(runner, 1);

		foreach (string nonDodger in new[] { GargoyleScene, GargoyleStatueScene })
		{
			var gargoyle = TestFactories.SpawnHarnessMonster(harness, nonDodger, 2.2f);
			AssertObject(gargoyle.DodgeComponent).IsNull();
			AssertObject(gargoyle.DefenseController).IsNull();
			gargoyle.QueueFree();
			await TestFactories.AwaitPhysicsFrames(runner, 1);
		}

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

			harness.Player.AttackController.CancelAttack();
			actor.QueueFree();
			await TestFactories.AwaitPhysicsFrames(runner, 1);
		}
	}

	[TestCase]
	public async Task CrossbowmanTracksBeforeLockingAimSoSidestepMisses()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;

		var crossbow = TestFactories.SpawnHarnessMonster(harness, TestFactories.CrossbowScene, 9.0f);
		crossbow.HealthComponent.SetHealth(400, 400);
		AssertBool(await TestFactories.StartRangedAttack(runner, crossbow, harness.Player, new AttackStats(8, 8, 0))).IsTrue();
		var activeDef = crossbow.AttackController.CurrentAttack;
		AssertFloat(activeDef.HitWindowStart - activeDef.ProjectileAimLockDuration).IsGreaterEqual(0.45f);

		float startHp = harness.Player.HealthComponent.CurrentHealth;
		await TestFactories.AwaitPhysicsSeconds(runner, activeDef.HitWindowStart - activeDef.ProjectileAimLockDuration + 0.05f);
		TestFactories.PlaceAt(harness.Player, harness.Player.Position + Vector3.Right * 4.0f);
		await TestFactories.AwaitPhysicsUntil(runner, () => !crossbow.AttackController.IsAttacking, 3);
		AssertFloat(harness.Player.HealthComponent.CurrentHealth).IsEqual(startHp);
	}

	[TestCase]
	public async Task ZombieWalkerDeathSpawnsStandaloneRotCloudAndGhoulRisingClawStunsHero()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;

		var zombie = TestFactories.SpawnHarnessMonster(harness, ZombieScene, 1.0f);
		Vector3 deathSpot = zombie.GlobalPosition;
		zombie.HealthComponent.TakeDamage(zombie.HealthComponent.MaxHealth + 100);

		await TestFactories.AwaitPhysicsFrames(runner, 3);
		var cloud = TestFactories.NearestPatch(harness, deathSpot);
		AssertObject(cloud).IsNotNull();
		AssertFloat(cloud.GlobalPosition.HorizontalDistanceTo(deathSpot)).IsLess(0.25f);

		var poisoned = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/poisoned.tres");
		await TestFactories.AwaitPhysicsUntil(runner, () => harness.Player.BuffController.HasCondition(poisoned), 2);
		AssertBool(harness.Player.BuffController.HasCondition(poisoned)).IsTrue();
		cloud.End();
		await TestFactories.AwaitPhysicsFrames(runner, 2);

		var ghoul = TestFactories.SpawnHarnessMonster(harness, GhoulScene, 1.5f);
		var risingClaw = ghoul.Definition.Behavior.Combat.Actions.OfType<MonsterAttackAction>().First(a => a.ResourceName == "Rising Claw");
		var paralyzed = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/paralyzed.tres");
		AssertBool(ghoul.AttackController.TryPrepareAttack(risingClaw.Attack, risingClaw.Style, risingClaw.Duration, out var prepared)
			&& ghoul.AttackController.StartAttack(prepared, new AttackStats(4, 4, 0), 4)).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => harness.Player.BuffController.HasCondition(paralyzed), 2);
		AssertBool(harness.Player.ActionGate.IsStatusLocked).IsTrue();
		AssertBool(harness.ExecuteCommand("attack")).IsFalse();
		await TestFactories.AwaitPhysicsUntil(runner, () => !harness.Player.ActionGate.IsStatusLocked, 2);
	}

	[TestCase]
	public async Task TrollRegenerateWindUpIsInterruptedByPoiseBreakBeforeHealing()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;

		var troll = TestFactories.SpawnHarnessMonster(harness, TrollScene, 2.2f);
		troll.HealthComponent.SetHealth(100, 200);
		var action = troll.Definition.Behavior.Combat.Actions.OfType<MonsterSpellAction>().First(a => a.ResourceName == "Regenerate");
		var ctx = TestFactories.EnemyContextFor(troll, harness.Player);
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
	public async Task RatLungeSuppressesFloorWarningWhileWerewolfPounceAndBlackAntChargeWarn()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;

		var rat = TestFactories.SpawnHarnessMonster(harness, TestFactories.RatScene, 3.0f);
		var rush = rat.Definition.Behavior.Combat.Actions.OfType<MonsterAttackAction>().First(a => a.ResourceName == "rush");
		AssertBool(rat.AttackController.TryPrepareAttack(rush.Attack, rush.Style, rush.Duration, out var ratPrepared)
			&& rat.AttackController.StartAttack(ratPrepared, new AttackStats(2, 3, 0), 1)).IsTrue();
		AssertBool(rat.AttackController.Indicator.Visible).IsFalse();
		rat.QueueFree();

		var werewolf = TestFactories.SpawnHarnessMonster(harness, WerewolfScene, 5.0f);
		var pounce = werewolf.Definition.Behavior.Combat.Actions.OfType<MonsterAttackAction>().First(a => a.ResourceName == "Pounce");
		AssertBool(werewolf.AttackController.TryPrepareAttack(pounce.Attack, pounce.Style, pounce.Duration, out var wolfPrepared)
			&& werewolf.AttackController.StartAttack(wolfPrepared, new AttackStats(15, 25, 0), 1)).IsTrue();
		AssertBool(werewolf.AttackController.Indicator.Visible).IsTrue();
		werewolf.QueueFree();

		var soldierAnt = TestFactories.Load<EnemyCombatProfile>("res://scenes/enemies/ant/soldier_ant_combat.tres");
		AssertBool(soldierAnt.Actions.Any(a => a.ResourceName == "Charge")).IsFalse();
		var ant = TestFactories.SpawnHarnessMonster(harness, "res://scenes/enemies/ant/black_ant.tscn", 3.5f);
		var charge = ant.Definition.Behavior.Combat.Actions.OfType<MonsterAttackAction>().First(a => a.ResourceName == "Charge");
		AssertBool(ant.AttackController.TryPrepareAttack(charge.Attack, charge.Style, charge.Duration, out var antPrepared)
			&& ant.AttackController.StartAttack(antPrepared, new AttackStats(13, 21, 0), 1)).IsTrue();
		AssertBool(ant.AttackController.Indicator.Visible).IsTrue();
		await TestFactories.AwaitPhysicsFrames(runner, 1);
	}
}
