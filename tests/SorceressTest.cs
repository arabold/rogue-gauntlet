namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The Evil Sorceress, the vampire's court caster: she keeps her distance behind ice lances and freezes a hero who closes
/// in with a frost nova. She raises whoever of her court falls for as long as she lives.
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class SorceressTest
{
	private const string SorceressScene = "res://scenes/enemies/sorceress/evil_sorceress.tscn";

	[TestCase]
	public async Task HerIceLanceAndNovaBothFreezeTheHero()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var hero = harness.Player;
		var sorceress = TestFactories.SpawnHarnessMonster(harness, SorceressScene, 7);
		var hits = TestFactories.FaceOff(harness, sorceress);
		await TestFactories.AwaitPhysicsFrames(runner);

		// At range she sends an ice lance.
		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => hits.Count > 0, 4);
		await TestFactories.AwaitPhysicsUntil(runner, () => !sorceress.AttackController.IsAttacking, 3);
		AssertBool(hero.Frozen).IsTrue();
		AssertBool(hero.BuffController.HasCondition(TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/frozen.tres"))).IsTrue();
		AssertBool(hero.ActionGate.IsStatusLocked).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => !hero.Frozen, 2);
		AssertBool(hero.ActionGate.IsStatusLocked).IsFalse();

		// A hero beside her is caught in her nova and frozen.
		int before = hits.Count;
		TestFactories.PlaceAt(sorceress, hero.GlobalPosition + Vector3.Forward * 1.6f);
		await TestFactories.AwaitPhysicsFrames(runner);
		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => hero.Frozen, 3);
		AssertInt(hits.Count).IsGreater(before);
	}

	private const string CryptMinion = "res://scenes/enemies/skeleton/crypt_minion.tscn";
	private const string CryptWarrior = "res://scenes/enemies/skeleton/crypt_warrior.tscn";

	[TestCase]
	public async Task SheRaisesHerCourtAgainAndAgainUntilSheDies()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		harness.Player.HurtBoxComponent.Invulnerable = true;
		var minionScene = TestFactories.Load<PackedScene>(CryptMinion);
		var guard = Spawn(harness, TestFactories.Load<PackedScene>(CryptWarrior), new(3, 0, -7));
		var minion = Spawn(harness, minionScene, new(-2, 0, -6));
		var sorceress = Spawn(harness, TestFactories.Load<PackedScene>(SorceressScene), new(0, 0, -8));
		await TestFactories.AwaitPhysicsFrames(runner);
		sorceress.EnemyBehaviorComponent.SetTarget(harness.Player);
		sorceress.EnemyBehaviorComponent.AIEnabled = true;

		// The fallen minion gets up from its body at half health, as often as it falls, and pays nothing more.
		for (int life = 0; life < 2; life++)
		{
			Vector3 fell = minion.GlobalPosition;
			Kill(minion);
			await TestFactories.AwaitPhysicsUntil(runner, () => Risen(harness) is { } up && !IsDown(up), 6);
			minion = Risen(harness);
			AssertFloat(minion.GlobalPosition.HorizontalDistanceTo(fell)).IsLess(.3f);
			AssertFloat(minion.HealthComponent.Fraction).IsEqualApprox(.5f, .001f);
			AssertBool(minion.DeathComponent.RewardsEnabled).IsFalse();
		}

		// Her death takes the risen with her and lets a waiting body go; one that never fell fights on.
		var waiting = Spawn(harness, minionScene, new(-3, 0, -8));
		await TestFactories.AwaitPhysicsFrames(runner);
		Kill(waiting);
		Kill(sorceress);
		AssertBool(minion.IsDead).IsTrue();
		AssertBool(guard.IsDead).IsFalse();
		await TestFactories.AwaitPhysicsUntil(runner, () => !GodotObject.IsInstanceValid(waiting) && !GodotObject.IsInstanceValid(minion), 6);
		AssertObject(Risen(harness)).IsNull();
		AssertBool(guard.IsDead).IsFalse();
	}

	[TestCase]
	public async Task AFlinchBreaksTheRaiseAndSheTriesAgain()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		harness.Player.HurtBoxComponent.Invulnerable = true;
		var minionScene = TestFactories.Load<PackedScene>(CryptMinion);
		var minion = Spawn(harness, minionScene, new(-2, 0, -6));
		var held = Spawn(harness, minionScene, new(2, 0, -6));
		var sorceress = Spawn(harness, TestFactories.Load<PackedScene>(SorceressScene), new(0, 0, -8));
		await TestFactories.AwaitPhysicsFrames(runner);
		// A body the hero's curse already claimed is not hers.
		held.DeathComponent.HoldBody();
		Kill(held);
		Kill(minion);
		sorceress.EnemyBehaviorComponent.SetTarget(harness.Player);
		sorceress.EnemyBehaviorComponent.AIEnabled = true;
		await TestFactories.AwaitPhysicsUntil(runner, () => sorceress.AttackController.IsAttacking, 3);
		await TestFactories.AwaitPhysicsSeconds(runner, .8f);
		AssertBool(sorceress.AttackController.IsAttacking).IsTrue();
		sorceress.TakeDamage(20, Vector3.Forward, harness.Player, DamageSourceFlags.Player);
		await TestFactories.AwaitPhysicsFrames(runner);
		AssertBool(sorceress.AttackController.IsAttacking).IsFalse();
		await TestFactories.AwaitPhysicsSeconds(runner, .8f);
		AssertObject(Risen(harness)).IsNull();

		await TestFactories.AwaitPhysicsUntil(runner, () => Risen(harness) != null, 5);
		AssertBool(GodotObject.IsInstanceValid(held) && held.IsDead).IsTrue();
	}

	[TestCase]
	public async Task PossessedSheRaisesNobodyAndRemovedSheTakesTheRisenAlong()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		harness.Player.HurtBoxComponent.Invulnerable = true;
		var minion = Spawn(harness, TestFactories.Load<PackedScene>(CryptMinion), new(-2, 0, -6));
		var sorceress = Spawn(harness, TestFactories.Load<PackedScene>(SorceressScene), new(0, 0, -8));
		await TestFactories.AwaitPhysicsFrames(runner);
		Kill(minion);
		// On the hero's side she fights the court's warrior instead.
		var foe = Spawn(harness, TestFactories.Load<PackedScene>(CryptWarrior), new(3, 0, -7));
		foe.HurtBoxComponent.Invulnerable = true;
		sorceress.Possessed = true;
		await TestFactories.AwaitPhysicsFrames(runner);
		sorceress.EnemyBehaviorComponent.SetTarget(foe);
		sorceress.EnemyBehaviorComponent.AIEnabled = true;
		await TestFactories.AwaitPhysicsUntil(runner, () => sorceress.AttackController.IsAttacking, 4);
		await TestFactories.AwaitPhysicsSeconds(runner, 4);
		AssertObject(Risen(harness)).IsNull();

		sorceress.Possessed = false;
		await TestFactories.AwaitPhysicsFrames(runner);
		sorceress.EnemyBehaviorComponent.SetTarget(harness.Player);
		await TestFactories.AwaitPhysicsUntil(runner, () => Risen(harness) != null, 6);
		harness.Monsters.Clear();
		await TestFactories.AwaitPhysicsFrames(runner);
		AssertObject(Risen(harness)).IsNull();
	}

	private static EnemyBase Spawn(CombatHarness harness, PackedScene scene, Vector3 offset)
	{
		// The harness's own spawn command clears the monsters before it.
		var monster = (EnemyBase)harness.Monsters.Spawn(scene);
		TestFactories.PlaceAt(monster, harness.Player.GlobalPosition + offset);
		return monster;
	}

	private static void Kill(EnemyBase monster) => monster.HealthComponent.TakeDamage(monster.HealthComponent.MaxHealth);

	private static EnemyBase Risen(CombatHarness harness) => harness.GetTree().GetNodesInGroup("enemy").OfType<EnemyBase>()
		.SingleOrDefault(monster => monster.DeathComponent.IsEcho && !monster.IsDead && !monster.IsQueuedForDeletion());

	private static bool IsDown(EnemyBase monster) => monster.GetChildren().OfType<ReviveComponent>().Single().IsDowned;
}
