namespace RogueGauntlet.Tests;

using Godot;
using GdUnit4;
using System.Linq;
using System.Threading.Tasks;
using static GdUnit4.Assertions;

[TestSuite, RequireGodotRuntime]
public partial class VampireOverlordTest
{
	private const string Scene = "res://scenes/enemies/vampire_overlord/vampire_overlord.tscn";

	[TestCase]
	public async Task CastsInBothFormsAndRefillsOnlyAtTheFirstHalfHealthThreshold()
	{
		var (runner, harness, boss) = await TestFactories.StageHarnessMonster(Scene, 8, ai: false);
		using var arena = runner;
		var transformation = boss.GetNode<TransformationComponent>("TransformationComponent");
		float max = boss.HealthComponent.MaxHealth;
		AssertBool(boss.DefinitionValid && transformation.InitialModel.Visible && !transformation.TransformedModel.Visible).IsTrue();
		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		AssertString(boss.EnemyBehaviorComponent.RunningAction?.Action.Label).IsEqual("Call Bats");
		await TestFactories.AwaitPhysicsUntil(runner, () => !boss.AttackController.IsAttacking, 3);
		foreach (var summon in harness.Arena.GetChildren().OfType<EnemyBase>().Where(e => e != boss).ToArray())
			summon.QueueFree();
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		await CastLifeDrain(runner, harness, boss, transformation.InitialModel);

		boss.HealthComponent.TakeDamage(max * .49f);
		AssertBool(transformation.IsTransforming).IsFalse();
		boss.HealthComponent.TakeDamage(max * .02f);
		AssertBool(transformation.IsTransforming && transformation.InitialModel.Visible).IsTrue();
		AssertBool(boss.HurtBoxComponent.Invulnerable).IsTrue();
		AssertBool(harness.ExecuteCommand("monster_attack")).IsFalse();

		await TestFactories.AwaitPhysicsUntil(runner, () => transformation.HasTransformed);
		AssertBool(transformation.TransformedModel.Visible && !transformation.InitialModel.Visible).IsTrue();
		AssertFloat(boss.HealthComponent.CurrentHealth).IsEqual(max);
		// The new form appears with its wings folded and has them open, its feet on the floor, once it can act.
		var wings = (Skeleton3D)transformation.TransformedModel.FindChildren("*", nameof(Skeleton3D), owned: false)[0];
		int left = wings.FindBone("wing_leading.l"), right = wings.FindBone("wing_leading.r");
		float span = 0;
		wings.SkeletonUpdated += () => span = wings.GetBoneGlobalPose(left).Origin.DistanceTo(wings.GetBoneGlobalPose(right).Origin);
		await TestFactories.AwaitPhysicsUntil(runner, () => span > 0, 1);
		float folded = span;
		await TestFactories.AwaitPhysicsUntil(runner, () => !transformation.IsTransforming);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertFloat(span).IsGreater(folded * 2);
		AssertFloat(transformation.TransformedModel.Position.Y).IsEqual(0);
		AssertThat(transformation.TransformedModel.Scale).IsEqual(Vector3.One);
		AssertBool(boss.HurtBoxComponent.Invulnerable).IsFalse();

		// At long range the winged form should still animate and release Life Drain.
		boss.GlobalPosition = harness.Player.GlobalPosition + Vector3.Forward * 8f;
		boss.ResetPhysicsInterpolation();
		await TestFactories.AwaitPhysicsUntil(runner, () => boss.EnemyBehaviorComponent.CanRequestAction(MonsterActionFilter.AttacksAndSpells), 3);
		await CastLifeDrain(runner, harness, boss, transformation.TransformedModel);
		boss.HealthComponent.TakeDamage(max * .65f);
		AssertBool(transformation.IsTransforming).IsFalse();
		AssertInt(boss.HealthPhases.CurrentPhase).IsEqual(1);
		AssertFloat(boss.HealthComponent.CurrentHealth).IsLess(max * .5f);
	}

	/// <summary>The visible form's casting hand moves during wind-up, then Life Drain damages the hero.</summary>
	private static async Task CastLifeDrain(ISceneRunner runner, CombatHarness harness, EnemyBase boss, Node3D model)
	{
		var skeleton = (Skeleton3D)model.FindChildren("*", nameof(Skeleton3D), owned: false)[0];
		int hand = skeleton.FindBone("hand.r");
		Vector3 ready = skeleton.GetBoneGlobalPose(hand).Origin;
		float heroHealth = harness.Player.HealthComponent.CurrentHealth;

		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		AssertString(boss.EnemyBehaviorComponent.RunningAction?.Action.Label).IsEqual("Life Drain");
		await TestFactories.AwaitPhysicsUntil(runner, () => skeleton.GetBoneGlobalPose(hand).Origin.DistanceTo(ready) > .3f, 1);
		AssertFloat(harness.Player.HealthComponent.CurrentHealth).IsEqual(heroHealth);
		await TestFactories.AwaitPhysicsUntil(runner, () => harness.Player.HealthComponent.CurrentHealth < heroHealth, 3);
	}

	[TestCase]
	public async Task WingedSwoopDealsAContactBiteAndBacksAway()
	{
		var (runner, harness, boss) = await TestFactories.StageHarnessMonster(Scene, 5, ai: false);
		using var arena = runner;
		var transformation = boss.GetNode<TransformationComponent>("TransformationComponent");
		boss.HealthComponent.TakeDamage(boss.HealthComponent.MaxHealth * .55f);
		await TestFactories.AwaitPhysicsUntil(runner, () => transformation.HasTransformed && !transformation.IsTransforming);

		Vector3 start = boss.GlobalPosition;
		Vector3 towardHero = (harness.Player.GlobalPosition - start).Normalized();
		float heroHealth = harness.Player.HealthComponent.CurrentHealth;
		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => harness.Player.HealthComponent.CurrentHealth < heroHealth, 2);
		AssertInt(boss.AttackController.ContactCount).IsEqual(1);
		await TestFactories.AwaitPhysicsUntil(runner, () => boss.DashComponent.IsDashing, 2);
		Vector3 turnaround = boss.GlobalPosition;
		AssertFloat((turnaround - start).Dot(towardHero)).IsGreater(2.5f);
		await TestFactories.AwaitPhysicsUntil(runner, () => !boss.DashComponent.IsDashing, 2);
		AssertFloat((turnaround - boss.GlobalPosition).Dot(towardHero)).IsGreater(3.5f);
		AssertFloat((-boss.GlobalBasis.Z).Dot(towardHero)).IsGreater(.9f);
	}

	[TestCase]
	public async Task LethalDamageTriggersTheFirstRevealButKillsTheWingedForm()
	{
		var (runner, _, boss) = await TestFactories.StageHarnessMonster(Scene, 6, ai: false);
		using var arena = runner;
		var transformation = boss.GetNode<TransformationComponent>("TransformationComponent");
		float health = boss.HealthComponent.MaxHealth;
		boss.HealthComponent.TakeDamage(health * 2);
		AssertBool(!boss.IsDead && transformation.IsTransforming).IsTrue();
		boss.HealthComponent.TakeDamage(health * 2);
		AssertBool(!boss.IsDead && transformation.IsTransforming).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => transformation.HasTransformed && !transformation.IsTransforming);
		AssertFloat(boss.HealthComponent.CurrentHealth).IsEqual(health);
		boss.DeathComponent.Disintegration.RemainSeconds = 0;
		boss.HealthComponent.TakeDamage(health * 2);
		AssertBool(boss.HealthComponent.IsDead && !transformation.IsTransforming).IsTrue();
		// Whichever form he dies in, he crumbles and is gone.
		await TestFactories.AwaitPhysicsUntil(runner, () => !GodotObject.IsInstanceValid(boss), 10);
	}
}