namespace RogueGauntlet.Tests;

using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Gust's forced displacement on real actors. Which actors a cast reaches is the shared area rule
/// (<see cref="AreaDamageSpellTest"/>); which contacts may push is the hurtbox's (<see cref="PoiseTest"/>).
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class GustCombatTest
{
	/// <summary>In the open, Gust hurls a monster its full push, farther with each level.</summary>
	[TestCase]
	public async Task GustHurlsAMonsterBackFartherWithLevel()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await SettleAtOrigin(runner);
		var target = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(2, 0, 0), "PushDistance");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		target.HealthComponent.SetHealth(1000, 1000); target.HurtBoxComponent.Armor = 0;
		var definition = Gust(harness).Definition;
		async Task<float> Hurl(int level, ulong seed)
		{
			target.MovementComponent.ResetTransientMotion(); target.GlobalPosition = new Vector3(2, 0, 0);
			await TestFactories.AwaitPhysicsFrames(runner, 2);
			float start = target.GlobalPosition.X, health = target.HealthComponent.CurrentHealth;
			AssertBool(Gust(harness).Cast(TestFactories.CastContext(harness.Player, TestFactories.SpellPower(level)), new RandomNumberGenerator { Seed = seed })).IsTrue();
			await TestFactories.AwaitPhysicsUntil(runner, () => target.HealthComponent.CurrentHealth < health);
			await TestFactories.AwaitPhysicsUntil(runner, () => !target.MovementComponent.IsPushed);
			return target.GlobalPosition.X - start;
		}
		float first = await Hurl(1, 11), third = await Hurl(3, 12);
		float push1 = definition.PayloadAt(1).Carry(default).ForcedPush, push3 = definition.PayloadAt(3).Carry(default).ForcedPush;
		AssertFloat(first).IsBetween(push1 - .4f, push1 + .2f);
		AssertFloat(third).IsBetween(push3 - .4f, push3 + .2f);
		AssertFloat(third).IsGreater(first + .5);
	}

	[TestCase]
	public async Task AWallStopsForcedDisplacement()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await SettleAtOrigin(runner);
		var root = runner.Scene(); var target = TestFactories.SpawnCombatMonster(root, new Vector3(1.5f, 0, 0), "WallTarget");
		var wall = new StaticBody3D { Position = new Vector3(2.7f, 1, 0), CollisionLayer = 1 };
		wall.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(.2f, 2, 4) } }); root.AddChild(wall);
		await TestFactories.AwaitPhysicsFrames(runner, 2); TestFactories.PrepareCombatMonster(target);
		AssertBool(Gust(harness).Cast(TestFactories.CastContext(harness.Player, TestFactories.SpellPower(3)), new RandomNumberGenerator { Seed = 7 })).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => target.HealthComponent.CurrentHealth < 50);
		target.MovementComponent.SetPhysicsProcess(true);
		await TestFactories.AwaitPhysicsUntil(runner, () => !target.MovementComponent.IsPushed);
		AssertFloat(target.GlobalPosition.X).IsGreater(1.6);
		AssertFloat(target.GlobalPosition.X).IsLess(2.35);
	}

	[TestCase]
	public async Task ACenteredTargetIsPushedAlongTheCastersFacing()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await SettleAtOrigin(runner);
		var target = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(1, 0, 0), "Centered");
		await TestFactories.AwaitPhysicsFrames(runner, 2); TestFactories.PrepareCombatMonster(target);
		target.GlobalPosition = harness.Player.GlobalPosition;
		Vector3 facing = -harness.Player.GlobalBasis.Z; facing.Y = 0; facing = facing.Normalized();
		AssertBool(Gust(harness).Cast(TestFactories.CastContext(harness.Player, TestFactories.SpellPower(1)), new RandomNumberGenerator { Seed = 6 })).IsTrue();
		target.MovementComponent._PhysicsProcess(1.0 / 60);
		AssertFloat(target.MovementComponent.Velocity.Dot(facing)).IsGreater(.9);
	}

	[TestCase]
	public async Task FrozenActorCanBeForcedOutwardWhileStillUnableToAct()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await SettleAtOrigin(runner);
		var monster = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(2, 0, 0), "Frozen");
		await TestFactories.AwaitPhysicsFrames(runner, 2); TestFactories.PrepareCombatMonster(monster);
		monster.Frozen = true; var before = monster.GlobalPosition;
		AssertBool(Gust(harness).Cast(TestFactories.CastContext(harness.Player, TestFactories.SpellPower(1)), new RandomNumberGenerator { Seed = 3 })).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => monster.HealthComponent.CurrentHealth < 50);
		monster.MovementComponent.SetPhysicsProcess(true);
		await TestFactories.AwaitPhysicsUntil(runner, () => monster.GlobalPosition.X > before.X + .05);
		AssertBool(monster.Frozen).IsTrue(); AssertBool(monster.ActionGate.IsStatusLocked).IsTrue();
	}

	private static AreaDamageSpell Gust(CombatHarness harness) => TestFactories.GetSpell<AreaDamageSpell>(harness, "Gust");

	private static async Task<CombatHarness> SettleAtOrigin(ISceneRunner runner)
	{
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		harness.Player.InputController.SetPhysicsProcess(false);
		harness.Player.MovementComponent.SetPhysicsProcess(false);
		harness.Player.GlobalPosition = Vector3.Zero;
		return harness;
	}
}
