namespace RogueGauntlet.Tests;

using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>Monsters close the gap to a hero who breaks away, on foot and in the vampire's case through the air.</summary>
[TestSuite, RequireGodotRuntime]
public class MonsterPursuitTest
{
	private const string Vampire = "res://scenes/enemies/vampire_overlord/vampire_overlord.tscn";
	private const string Orc = "res://scenes/enemies/orc/orc_warrior.tscn";

	/// <summary>A hero who keeps a pillar between them, running as fast as a hero runs, is still caught and attacked.</summary>
	[TestCase(Orc)]
	[TestCase("res://scenes/enemies/werewolf/werewolf.tscn")]
	[TestCase(Vampire)]
	public async Task CirclingAPillarNoLongerShakesAPursuer(string scene)
	{
		var (runner, harness, monster) = await Stage(scene, new Vector3(0, 0, 2.9f), new Vector3(3, 3, 3), CollisionOutlines.WallLayer);
		using var scope = runner;
		var hero = harness.Player;
		bool pursued = false, attacked = false;
		for (int frame = 0; frame < 60 * 20 && !attacked; frame++)
		{
			float angle = Mathf.Atan2(hero.GlobalPosition.X, hero.GlobalPosition.Z);
			float away = Mathf.Atan2(-monster.GlobalPosition.X, -monster.GlobalPosition.Z);
			float step = 6f / 2.9f / 60;
			angle += Mathf.Clamp(Mathf.AngleDifference(angle, away), -step, step);
			hero.GlobalPosition = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle)) * 2.9f;
			await TestFactories.AwaitPhysicsFrames(runner, 1);
			pursued |= monster.EnemyBehaviorComponent.RunningAction is MonsterPursuitRun;
			attacked |= monster.EnemyBehaviorComponent.RunningAction is MonsterTimedRun { Action.IsOffensive: true };
		}
		AssertBool(pursued).OverrideFailureMessage("It never dashed after the hero.").IsTrue();
		AssertBool(attacked).OverrideFailureMessage("It never got to attack the hero.").IsTrue();
	}

	/// <summary>The vampire crosses a low wall the hero would run around, cannot be stopped by hits, and comes down on open floor.</summary>
	[TestCase]
	public async Task TheVampireFliesOverALowBarrierAndLandsOnOpenFloor()
	{
		var (runner, harness, vampire) = await Stage(Vampire, new Vector3(0, 0, 6), new Vector3(24, .9f, 1.5f), CollisionOutlines.PropsLayer);
		using var scope = runner;
		var brain = vampire.EnemyBehaviorComponent;
		vampire.MovementEffects.ScreenVisibility = null; // Headless, nothing is on screen.
		float mask = vampire.CollisionMask, gravity = vampire.MovementComponent.Gravity, floor = vampire.GlobalPosition.Y;
		await TestFactories.AwaitPhysicsUntil(runner, () => brain.RunningAction is MonsterPursuitRun, 8);
		await TestFactories.AwaitPhysicsUntil(runner, () => Mathf.Abs(vampire.GlobalPosition.Z) < .8f, 3);
		AssertBool(vampire.IsFlying).IsTrue();
		AssertBool(vampire.MovementEffects.Streak.Emitting).OverrideFailureMessage("The flight leaves no smear.").IsTrue();
		AssertBool(vampire.ActionGate.TryStagger(1)).IsFalse();
		await TestFactories.AwaitPhysicsUntil(runner, () => brain.RunningAction is not MonsterPursuitRun, 4);
		await TestFactories.AwaitPhysicsFrames(runner, 30);
		AssertBool(!vampire.IsFlying && brain.Navigation.CanLandAt(vampire.GlobalPosition)).IsTrue();
		AssertFloat(vampire.GlobalPosition.Y).IsEqualApprox(floor, .1f);
		AssertFloat(vampire.CollisionMask).IsEqual(mask);
		AssertFloat(vampire.MovementComponent.Gravity).IsEqual(gravity);
		AssertFloat(vampire.GlobalPosition.HorizontalDistanceTo(harness.Player.GlobalPosition)).IsLess(6);
	}

	/// <summary>A hero behind an obstacle with no way round it on foot is no safer from a monster that flies.</summary>
	[TestCase]
	public async Task TheVampireFliesToAHeroItCannotReachOnFoot()
	{
		var (runner, harness, vampire) = await Stage(Vampire, new Vector3(0, 0, 6), new Vector3(40, .9f, 1.5f), CollisionOutlines.PropsLayer);
		using var scope = runner;
		await TestFactories.AwaitPhysicsUntil(runner, () => vampire.IsFlying, 8);
		await TestFactories.AwaitPhysicsUntil(runner, () => !vampire.IsFlying && vampire.GlobalPosition.Z > 0, 6);
		AssertBool(vampire.EnemyBehaviorComponent.Navigation.CanLandAt(vampire.GlobalPosition)).IsTrue();
	}

	/// <summary>Slipping behind something for a moment does not give a dash its whole length again.</summary>
	[TestCase]
	public async Task AMomentOutOfSightDoesNotRenewADash()
	{
		var (runner, harness, orc) = await Stage(Orc, new Vector3(0, 0, -4), new Vector3(.1f, .1f, .1f), CollisionOutlines.PropsLayer);
		using var scope = runner;
		var brain = orc.EnemyBehaviorComponent;
		await TestFactories.AwaitPhysicsUntil(runner, () =>
		{
			harness.Player.GlobalPosition = orc.GlobalPosition + Vector3.Back * 8;
			return brain.RunningAction is MonsterPursuitRun;
		}, 4);
		float limit = ((MonsterPursuitAction)brain.RunningAction.Action).MaximumDistance;
		var screen = TestFactories.Box(Vector3.Down * 20, new Vector3(3, 6, .2f), CollisionOutlines.WallLayer);
		harness.Arena.AddChild(screen);
		float seen = 0;
		var last = orc.GlobalPosition;
		for (int frame = 0; frame < 60 * 4 && brain.RunningAction is MonsterPursuitRun; frame++)
		{
			// The hero stays out of reach, behind a screen for a sixth of every half second.
			bool hidden = frame % 30 >= 25;
			harness.Player.GlobalPosition = orc.GlobalPosition + Vector3.Back * 8;
			screen.GlobalPosition = hidden ? orc.GlobalPosition + Vector3.Back * 4 : Vector3.Down * 20;
			await TestFactories.AwaitPhysicsFrames(runner, 1);
			if (!hidden) seen += orc.GlobalPosition.HorizontalDistanceTo(last);
			last = orc.GlobalPosition;
		}
		AssertFloat(seen).IsBetween(limit - 1.5f, limit + 1.5f);
	}

	/// <summary>A flight without a distance limit follows a hero who keeps running for as long as it gains on them.</summary>
	[TestCase]
	public async Task TheVampireKeepsFlyingWhileItGainsOnTheHero()
	{
		var (runner, harness, vampire) = await Stage(Vampire, new Vector3(0, 0, 6), new Vector3(24, .9f, 1.5f), CollisionOutlines.PropsLayer);
		using var scope = runner;
		var brain = vampire.EnemyBehaviorComponent;
		await TestFactories.AwaitPhysicsUntil(runner, () => vampire.IsFlying, 8);
		int frames = 0;
		for (; frames < 60 * 6 && brain.RunningAction is MonsterPursuitRun; frames++)
		{
			// Round the arena's edge, a little nearer every frame but never in reach of an attack.
			const float Radius = 18;
			var at = vampire.GlobalPosition.Horizontal();
			float gap = 14 - frames / 60f * .3f, inner = Mathf.Max(at.Length(), 4.1f);
			float lead = Mathf.Acos(Mathf.Clamp((inner * inner + Radius * Radius - gap * gap) / (2 * inner * Radius), -1, 1));
			harness.Player.GlobalPosition = at.Normalized().Rotated(Vector3.Up, lead) * Radius;
			await TestFactories.AwaitPhysicsFrames(runner, 1);
		}
		AssertInt(frames).IsGreater(60 * 5);
	}

	/// <summary>A flight that loses its hero over an obstacle comes down only where the vampire's whole body fits.</summary>
	[TestCase]
	public async Task AFlightThatEndsOverAnObstacleTouchesDownBesideIt()
	{
		var (runner, harness, vampire) = await Stage(Vampire, new Vector3(0, 0, 6), new Vector3(24, .9f, 1.5f), CollisionOutlines.PropsLayer);
		using var scope = runner;
		await TestFactories.AwaitPhysicsUntil(runner, () => vampire.IsFlying && Mathf.Abs(vampire.GlobalPosition.Z) < .3f, 10);
		harness.Player.Invisible = true;
		await TestFactories.AwaitPhysicsUntil(runner, () => !vampire.IsFlying, 4);
		AssertBool(vampire.EnemyBehaviorComponent.Navigation.CanLandAt(vampire.GlobalPosition)).IsTrue();
	}

	/// <summary>Reaching half health over an obstacle starts the transformation on open floor, not inside the obstacle.</summary>
	[TestCase]
	public async Task ATransformationInMidFlightSetsTheVampireDownBesideTheObstacle()
	{
		var (runner, _, vampire) = await Stage(Vampire, new Vector3(0, 0, 6), new Vector3(24, .9f, 1.5f), CollisionOutlines.PropsLayer);
		using var scope = runner;
		await TestFactories.AwaitPhysicsUntil(runner, () => vampire.IsFlying && Mathf.Abs(vampire.GlobalPosition.Z) < .5f, 10);
		vampire.HealthComponent.TakeDamage(vampire.HealthComponent.MaxHealth * .6f);
		await TestFactories.AwaitPhysicsFrames(runner, 40);
		AssertBool(!vampire.IsFlying && vampire.EnemyBehaviorComponent.Navigation.CanLandAt(vampire.GlobalPosition)).IsTrue();
		AssertFloat(vampire.GlobalPosition.Y).IsLess(.2f);
	}

	/// <summary>A monster across a box in the middle of the arena from an invulnerable hero, chasing.</summary>
	private static async Task<(ISceneRunner, CombatHarness, EnemyBase)> Stage(string scene, Vector3 heroSpot, Vector3 box, uint layer)
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		var hero = harness.Player;
		hero.HurtBoxComponent.Invulnerable = true;
		hero.MovementComponent.SetPhysicsProcess(false);
		hero.GlobalPosition = heroSpot;
		harness.Arena.AddChild(TestFactories.Box(Vector3.Up * box.Y / 2, box, layer));
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		harness.Arena.RebuildNavigation();
		var monster = TestFactories.SpawnHarnessMonster(harness, scene, 12);
		await TestFactories.AwaitPhysicsFrames(runner, 5);
		var brain = monster.EnemyBehaviorComponent;
		brain.SetAction(EnemyAction.None);
		harness.ExecuteCommand("automation", value: 1);
		brain.SetTarget(hero);
		brain.SetBehavior(EnemyBehaviorState.Chasing);
		return (runner, harness, monster);
	}

	/// <summary>A hero just out of a fighter's normal reach is not safe: it lunges in and lands the blow.</summary>
	[TestCase("orc/orc_warrior", 4.4f)]
	[TestCase("cultist/cultist_zealot", 4.3f)]
	[TestCase("kobold/kobold", 4.1f)]
	[TestCase("skeleton/skeleton_warrior", 4.4f)]
	[TestCase("gargoyle/gargoyle", 3.4f)]
	[TestCase("undead/ghoul", 3.6f)]
	public async Task ALungeReachesAHeroBeyondNormalReach(string scene, float distance)
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var monster = TestFactories.SpawnHarnessMonster(harness, $"res://scenes/enemies/{scene}.tscn", distance);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		float health = harness.Player.HealthComponent.CurrentHealth;
		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		AssertBool(monster.EnemyBehaviorComponent.RunningAction.Action is MonsterAttackAction { IsRush: true }).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => harness.Player.HealthComponent.CurrentHealth < health, 2);
	}
}