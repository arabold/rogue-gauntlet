namespace RogueGauntlet.Tests;

using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Monster attacks commit halfway through their wind-up: before that a hit stops them, holds the monster in place and
/// costs it no cooldown; after it, only a poise break would.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class MonsterCommitmentTest
{
	[TestCase]
	public async Task AHitStopsAMonsterAttackOnlyBeforeItCommits()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		harness.Player.InputController.SetPhysicsProcess(false);
		var rat = TestFactories.SpawnHarnessMonster(harness, TestFactories.RatScene, 1.2f);
		rat.HurtBoxComponent.InterruptImmunity = 0; // only commitment protects the second attack
		var behavior = rat.EnemyBehaviorComponent;
		// Sturdy enough to survive both hits, each just big enough to interrupt.
		rat.HurtBoxComponent.Armor = 0;
		rat.HealthComponent.SetHealth(1000, 1000);
		float hit = rat.HurtBoxComponent.InterruptThreshold * 1000;
		await TestFactories.AwaitPhysicsUntil(runner, () => behavior.TryAttack(), 2);

		// Early in the wind-up a hit stops the bite, and the rat reels in place instead of being pushed away.
		AssertBool(rat.ActionGate.IsHyperArmored).IsFalse();
		rat.HurtBoxComponent.ResolveDamage(hit, Vector3.Forward, null, DamageSourceFlags.Player);
		AssertBool(rat.AttackController.IsAttacking).IsFalse();
		AssertBool(rat.ActionGate.IsStaggered).IsTrue();
		AssertBool(rat.MovementComponent.IsPushed).IsFalse();

		// The stopped bite cost no cooldown (1.9 s): the rat bites again as soon as it recovers.
		await TestFactories.AwaitPhysicsUntil(runner, () => behavior.TryAttack(), .8f);
		AssertBool(rat.AttackController.IsAttacking).IsTrue();

		// Once committed, the same hit only makes it flinch.
		await TestFactories.AwaitPhysicsUntil(runner, () => rat.ActionGate.IsHyperArmored, 1);
		rat.HurtBoxComponent.ResolveDamage(hit, Vector3.Forward, null, DamageSourceFlags.Player);
		AssertBool(rat.AttackController.IsAttacking).IsTrue();
		AssertBool(rat.ActionGate.IsStaggered).IsFalse();
	}

	/// <summary>
	/// No monster can be held down by mashing the attack button: against a hero who strikes without a pause, never backs off
	/// and aims every Shield Charge, at its strongest, at a swing that has committed, each still gets its attacks off. Every
	/// hit counts as big enough to interrupt, the worst case for the monster.
	/// </summary>
	[TestCase]
	public async Task MashingAttacksAndChargesNeverStallsAMonster()
	{
		const int seconds = 30;
		// They strike 8 to 13 times; if the charge recharged at once, most would never strike.
		const int leastStrikes = 5;
		string[] monsters =
		[
			TestFactories.RatScene, TestFactories.MinionScene, "res://scenes/enemies/ant/soldier_ant.tscn",
			"res://scenes/enemies/undead/zombie_walker.tscn", "res://scenes/enemies/kobold/kobold_foreman.tscn", "res://scenes/enemies/troll/troll.tscn"
		];
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var hero = harness.Player;
		hero.Stats.SetLevel(16);
		hero.ClassAction.Action = TestFactories.Load<ClassAction>("res://scenes/player/classes/actions/charge/shield_charge_action.tres");
		TestFactories.Equip(hero, TestFactories.Load<Item>("res://scenes/items/weapons/dagger.tres"), EquipmentSlot.WeaponHand);
		harness.ExecuteCommand("automation", value: 1);

		foreach (string path in monsters)
		{
			await TestFactories.AwaitPhysicsUntil(runner, () => !hero.IsPerformingAction, 3);
			TestFactories.PlaceAt(hero, Vector3.Zero);
			var monster = TestFactories.SpawnHarnessMonster(harness, path, 2.5f);
			await TestFactories.AwaitPhysicsFrames(runner, 2);
			monster.HealthComponent.SetHealth(1e7f, 1e7f);
			monster.HurtBoxComponent.InterruptThreshold = 0;
			int strikes = 0, charges = 0;
			monster.AttackController.ContactReached += (_, _) => strikes++;
			for (int frame = 0; frame < seconds * 60; frame++)
			{
				if (hero.HealthComponent.CurrentHealth < 5e5f) hero.HealthComponent.SetHealth(1e6f, 1e6f);
				var toMonster = (monster.GlobalPosition - hero.GlobalPosition).Horizontal();
				bool free = !hero.IsPerformingAction;
				hero.MovementComponent.SetInputDirection(free && toMonster.Length() > 1.6f + monster.BodyRadius ? toMonster.Normalized() : Vector3.Zero);
				if (free && toMonster.LengthSquared() > .01f) hero.MovementComponent.SnapLookAtDirection(toMonster.Normalized());
				bool chargeNow = monster.ActionGate.IsHyperArmored && toMonster.Length() < 3.5f && !hero.ActionManager.ClassActionSlot.IsOnCooldown;
				if (!chargeNow) hero.ActionManager.TryPerformPrimary();
				else if (hero.ActionManager.TryPerformClassAction()) charges++;
				await TestFactories.AwaitPhysicsFrames(runner, 1);
			}
			AssertInt(charges).OverrideFailureMessage($"The hero never charged {path.GetFile()}").IsGreater(0);
			AssertInt(strikes).OverrideFailureMessage($"{path.GetFile()} struck only {strikes} times in {seconds} s").IsGreaterEqual(leastStrikes);
		}
	}
}
