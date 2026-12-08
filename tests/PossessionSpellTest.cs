namespace RogueGauntlet.Tests;

using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Possession converts non-boss enemies onto the player's side with a violet surface appearance, ignores bosses,
/// prevents friendly fire from the player, makes monsters fight each other, and reverts cleanly when its seconds run out,
/// whatever becomes of the focus that cast it. A boss refuses it as loss of control, yet Life Drain, the other arcane
/// spell, still drains it.
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class PossessionSpellTest
{
	[TestCase]
	public async Task PossessionAppliesVioletSkinIgnoresPlayerDamageAndExcludesBosses()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;

		var ally = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(2.5f, 0, 0), "Ally");
		var second = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(4.5f, 0, 0), "Second");
		var boss = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(1.5f, 0, 0), "Boss",
			"res://scenes/enemies/vampire_overlord/vampire_overlord.tscn");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(ally);
		TestFactories.PrepareCombatMonster(second);
		TestFactories.PrepareCombatMonster(boss);

		var spell = TestFactories.GetSpell<PossessionSpell>(harness, "Possession");

		// Level 1 possesses 1 non-boss enemy, skipping the closer boss.
		AssertBool(TestFactories.CastSpell(harness, spell.DisplayName, 1)).IsTrue();
		await TestFactories.AwaitPhysicsFrames(runner, 3);
		AssertBool(boss.IsPossessed).IsFalse();
		AssertBool(ally.IsPossessed).IsTrue();
		AssertBool(second.IsPossessed).IsFalse();

		// Violet surface appearance is active on the possessed enemy.
		var appearances = ally.GetNode<SurfaceAppearanceController>("SurfaceAppearanceController");
		AssertBool(appearances.CanApply).IsTrue();
		AssertInt(ally.WorldEffects.ActiveInstanceCount).IsGreater(0);

		// Player contact is filtered on the possessed ally while hostile damage from another enemy still lands.
		var playerContact = new DamageContext
		{
			OwnerNode = harness.Player,
			SourceNode = harness.Player,
			Faction = DamageSourceFlags.Player,
			Amount = 10,
			IncomingDirection = Vector3.Right,
			DeliveryKind = DamageDeliveryKind.DirectMelee
		};
		AssertObject(ally.ResolveDamage(in playerContact).Outcome).IsEqual(DamageOutcome.Filtered);

		var enemyContact = new DamageContext
		{
			OwnerNode = second,
			SourceNode = second,
			Faction = DamageSourceFlags.Enemy,
			Amount = 10,
			IncomingDirection = Vector3.Left,
			DeliveryKind = DamageDeliveryKind.AreaImpact
		};
		AssertObject(ally.ResolveDamage(in enemyContact).Outcome).IsEqual(DamageOutcome.Damaged);
		AssertFloat(ally.HealthComponent.CurrentHealth).IsEqual(40);

		// Level 3 possesses up to 3 enemies, capturing the second enemy too.
		AssertBool(TestFactories.CastSpell(harness, spell.DisplayName, 3)).IsTrue();
		await TestFactories.AwaitPhysicsFrames(runner, 3);
		AssertBool(second.IsPossessed).IsTrue();
		AssertBool(boss.IsPossessed).IsFalse();

		// The state belongs to the monsters: cancelling the focus leaves it, and it runs out on its own (5 s, then 6 s),
		// which restores the hero's damage on them.
		spell.Cancel();
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertBool(ally.IsPossessed).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => !ally.IsPossessed && !second.IsPossessed, 8.0f);
		AssertObject(ally.ResolveDamage(in playerContact).Outcome).IsEqual(DamageOutcome.Damaged);

		// The other arcane spell takes no control, so the boss that shrugged off possession is drained like any monster.
		var drain = TestFactories.GetSpell<LifeDrainSpell>(harness, "Life Drain");
		float bossHealth = boss.HealthComponent.CurrentHealth;
		AssertBool(TestFactories.CastSpell(harness, drain.DisplayName, 1)).IsTrue();
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertFloat(boss.HealthComponent.CurrentHealth).IsLess(bossHealth);
		drain.Cancel();
	}

	[TestCase]
	public async Task PossessedEnemyTargetsAndAttacksHostileMonsters()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;

		var ally = TestFactories.SpawnCombatMonster(harness.Arena, new Vector3(2.2f, 0, 0), "Ally");
		var foe = TestFactories.SpawnCombatMonster(harness.Arena, new Vector3(3.6f, 0, 0), "Foe");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(ally);
		TestFactories.PrepareCombatMonster(foe);
		ally.MovementComponent.SetPhysicsProcess(true);
		ally.EnemyBehaviorComponent.AIEnabled = true;

		var spell = TestFactories.GetSpell<PossessionSpell>(harness, "Possession");
		AssertBool(TestFactories.CastSpell(harness, spell.DisplayName, 1)).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => ally.IsPossessed);

		// Possessed AI spots the nearby non-possessed foe and damages it.
		await TestFactories.AwaitPhysicsUntil(runner, () => ally.EnemyBehaviorComponent.Target == foe, 4.0f);
		await TestFactories.AwaitPhysicsUntil(runner, () => foe.HealthComponent.CurrentHealth < 50, 4.0f);
		AssertFloat(harness.Player.HealthComponent.CurrentHealth).IsEqual(harness.Player.HealthComponent.MaxHealth);
		spell.Cancel();
	}
}