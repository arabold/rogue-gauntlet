namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite, RequireGodotRuntime]
public class GargoyleTest
{
	private const string Statue = "res://scenes/enemies/gargoyle/gargoyle_statue.tscn";

	[TestCase]
	public async Task ApproachingOneGuardWakesTheWholeFormation()
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var cleanup = runner;
		// The first Cathedral floor with a formation, whichever seed the encounter prices put one on.
		EnemyBase[] guards = [];
		for (ulong seed = 1; guards.Length < 2 && seed <= 40; seed++)
		{
			TestFactories.Regenerate(level, seed, 22);
			await TestFactories.AwaitPhysicsFrames(runner, 2);
			guards = [.. level.FindChildren("*", "", true, false).OfType<EnemyBase>().Where(enemy => enemy.SceneFilePath == Statue)];
		}
		AssertInt(guards.Length).IsGreaterEqual(2);
		AssertBool(guards.All(guard => guard.IsConcealed)).IsTrue();
		var hero = level.GetTree().GetNodesInGroup("player").OfType<Player>().Single();
		hero.GlobalPosition = guards[0].GlobalPosition.MoveToward(guards[1].GlobalPosition, 1.5f);
		hero.ResetPhysicsInterpolation();
		AssertBool(guards.Any(guard => guard.GlobalPosition.HorizontalDistanceTo(hero.GlobalPosition) > 5.5f)).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => guards.All(guard => !guard.IsConcealed), 1);
	}

	[TestCase]
	public async Task AStatueWaitsUntilApproachedThenPursuesAndHits()
	{
		var (runner, harness, guard) = await TestFactories.StageHarnessMonster(Statue, 8);
		using var cleanup = runner;
		await TestFactories.AwaitPhysicsSeconds(runner, .5f);
		AssertBool(guard.IsConcealed).IsTrue();
		AssertBool(guard.AmbushComponent.Model.Visible).IsFalse();
		var hero = harness.Player;
		hero.GlobalPosition = guard.GlobalPosition + Vector3.Back * 5;
		hero.ResetPhysicsInterpolation();
		float health = hero.HealthComponent.CurrentHealth;
		await TestFactories.AwaitPhysicsUntil(runner, () => guard.AmbushComponent.IsAwake, 1);
		AssertBool(guard.AmbushComponent.Model.Visible).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => hero.HealthComponent.CurrentHealth < health, 5);
	}
}