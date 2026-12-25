namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>Petrifying Gaze and living snake summons through the combat harness.</summary>
[TestSuite, RequireGodotRuntime]
public partial class MedusaTest
{
	private const string MedusaScene = "res://scenes/enemies/medusa/medusa.tscn";
	private const string SummonedSnakeScene = "res://scenes/enemies/snake/snake_summoned.tscn";

	[TestCase]
	public async Task GazeHoldsTheHeroWhileSummonedSnakesCanBite()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var hero = harness.Player;
		var medusa = TestFactories.SpawnHarnessMonster(harness, MedusaScene, 3.5f);
		var poisoned = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/poisoned.tres");
		var petrified = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/petrified.tres");
		var goo = new StateEffect
		{
			State = ActorState.Stunned, Seconds = 1.6f,
			Look = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/goo_bound.tres"),
		};
		hero.HurtBoxComponent.Armor = 0;
		hero.MovementComponent.SetLookAtDirection(Vector3.Forward);
		medusa.MovementComponent.SetLookAtDirection(Vector3.Back);
		await TestFactories.AwaitPhysicsFrames(runner);

		var snakes = await CallSnakes(runner, harness, medusa);
		float health = hero.HealthComponent.CurrentHealth;
		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => hero.BuffController.HasCondition(petrified), 1.3f);
		double heldAt = FrameClock.Seconds;
		AssertFloat(hero.HealthComponent.CurrentHealth).IsEqual(health);
		AssertBool(harness.ExecuteCommand("attack")).IsFalse();
		AssertBool(harness.ExecuteCommand("dodge", direction: Vector3.Back)).IsFalse();
		hero.MovementComponent.SetLookAtDirection(Vector3.Right);
		hero.MovementComponent.SetInputDirection(Vector3.Right);

		// The gaze alone never poisons. A summoned snake can apply venom on its first bite.
		AssertBool(hero.BuffController.HasCondition(poisoned)).IsFalse();
		var serpent = snakes[0];
		TestFactories.PlaceAt(serpent, hero.GlobalPosition + Vector3.Left);
		serpent.MovementComponent.SetLookAtDirection(Vector3.Right);
		serpent.EnemyBehaviorComponent.SetTarget(hero);
		serpent.EnemyBehaviorComponent.SetBehavior(EnemyBehaviorState.Chasing);
		serpent.EnemyBehaviorComponent.AIEnabled = true;
		await TestFactories.AwaitPhysicsUntil(runner, () => hero.HealthComponent.CurrentHealth < health, 1.5f);
		AssertBool(hero.BuffController.HasCondition(petrified)).IsTrue();
		// Held, the hero never turns; a bite's push may still move it, as it moves any held actor.
		AssertBool((-hero.GlobalBasis.Z).IsEqualApprox(Vector3.Forward)).IsTrue();

		// A later soft hold must outlive petrify without leaving the pose paused permanently.
		await TestFactories.AwaitPhysicsUntil(runner, () => FrameClock.Seconds - heldAt >= 80 / 60.0);
		hero.BuffController.ApplyBuff(goo);
		await TestFactories.AwaitPhysicsUntil(runner, () => !hero.BuffController.HasCondition(petrified));
		AssertFloat((float)(FrameClock.Seconds - heldAt)).IsEqualApprox(2, 0.05f);
		AssertBool(hero.ActionGate.IsStatusLocked).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => !hero.ActionGate.IsStatusLocked);
		AssertBool(hero.FrozenStatus.Animation.ProcessMode != Node.ProcessModeEnum.Disabled).IsTrue();

		medusa.HealthComponent.TakeDamage(medusa.HealthComponent.MaxHealth);
		await TestFactories.AwaitPhysicsUntil(runner, () => Snakes(harness).Length == 0);
	}

	[TestCase]
	public async Task TurningDuringTheWarningAndCoverEachBreakEyeContact()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var hero = harness.Player;
		var medusa = TestFactories.SpawnHarnessMonster(harness, MedusaScene, 4);
		var poisoned = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/poisoned.tres");
		var petrified = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/petrified.tres");
		hero.MovementComponent.SetLookAtDirection(Vector3.Forward);
		medusa.MovementComponent.SetLookAtDirection(Vector3.Back);
		await TestFactories.AwaitPhysicsFrames(runner);
		await CallSnakes(runner, harness, medusa);

		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => medusa.AttackController.Indicator.Visible);
		var cue = medusa.AttackController.Cue;
		AssertBool(cue.IsVisibleInTree()).IsTrue();
		AssertBool(cue.Texture.ResourcePath.EndsWith("/gaze.svg")).IsTrue();
		medusa.Invisible = true;
		AssertBool(cue.IsVisibleInTree()).IsFalse();
		medusa.Invisibility.SetInvisible(false, immediate: true);
		AssertBool(cue.IsVisibleInTree()).IsTrue();
		hero.MovementComponent.SetLookAtDirection(Vector3.Back);
		await TestFactories.AwaitPhysicsUntil(runner, () => !medusa.AttackController.IsAttacking);
		AssertBool(hero.BuffController.HasCondition(petrified)).IsFalse();
		AssertBool(cue.IsVisibleInTree()).IsFalse();

		hero.MovementComponent.SetLookAtDirection(Vector3.Forward);
		await TestFactories.AwaitPhysicsUntil(runner, () => harness.ExecuteCommand("monster_attack"), 8);
		await TestFactories.AwaitPhysicsUntil(runner, () => medusa.AttackController.Indicator.Visible);
		var wall = new StaticBody3D { CollisionLayer = WorldSight.Structure, CollisionMask = 0 };
		wall.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(3, 4, .35f) } });
		harness.Arena.AddWorldNode(wall, (hero.GlobalPosition + medusa.GlobalPosition) / 2 + Vector3.Up * 2);
		await TestFactories.AwaitPhysicsUntil(runner, () => !medusa.AttackController.IsAttacking);
		AssertBool(hero.BuffController.HasCondition(petrified)).IsFalse();
		AssertInt(Snakes(harness).Length).IsEqual(2);
		wall.QueueFree();
		await TestFactories.AwaitPhysicsSeconds(runner, .25f);
		// Cover cost her only the time of that gaze.
		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		medusa.AttackController.CancelAttack();

		var snakes = Snakes(harness);
		int xp = hero.Stats.Xp;
		snakes[0].DeathComponent.Xp = 20;
		snakes[0].HealthComponent.TakeDamage(snakes[0].HealthComponent.MaxHealth);
		AssertInt(hero.Stats.Xp).IsEqual(xp);
		await TestFactories.AwaitPhysicsUntil(runner, () => harness.ExecuteCommand("monster_attack"), 1);
		await TestFactories.AwaitPhysicsUntil(runner, () => Snakes(harness).Count(snake => !snake.IsDead) == 2, 1.2f);
	}

	private static async Task<EnemyBase[]> CallSnakes(ISceneRunner runner, CombatHarness harness, EnemyBase medusa)
	{
		AssertBool(medusa.DefinitionValid).IsTrue();
		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => Snakes(harness).Length == 2, 1.2f);
		var snakes = Snakes(harness);
		foreach (var snake in snakes)
		{
			AssertBool(snake.DefinitionValid).IsTrue();
			var toHero = (harness.Player.GlobalPosition - snake.GlobalPosition).Horizontal().Normalized();
			AssertFloat((-snake.GlobalBasis.Z).Dot(toHero)).IsGreater(.99f);
			AssertBool(snake.EnemyBehaviorComponent.TryAttack()).IsFalse();
			snake.EnemyBehaviorComponent.AIEnabled = false;
		}
		await TestFactories.AwaitPhysicsUntil(runner, () => medusa.EnemyBehaviorComponent.CurrentAction == EnemyAction.None);
		return snakes;
	}

	private static EnemyBase[] Snakes(CombatHarness harness) => harness.Arena.GetChildren().OfType<EnemyBase>()
		.Where(enemy => enemy.SceneFilePath == SummonedSnakeScene && !enemy.IsQueuedForDeletion()).ToArray();
}