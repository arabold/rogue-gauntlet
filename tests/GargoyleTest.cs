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
	public async Task GargoylesSpawnAlongsideBothLateGatekeepers()
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var cleanup = runner;
		// Exercise the placed enemies, since the gatekeeper replaces a pack after the budget draw.
		(ulong Seed, uint Depth, string Scene)[] floors = [(10, 23, "res://scenes/enemies/gargoyle/gargoyle.tscn"), (7, 25, Statue)];
		foreach (var (seed, depth, scene) in floors)
		{
			TestFactories.Regenerate(level, seed, depth);
			await TestFactories.AwaitPhysicsFrames(runner, 2);
			var enemies = level.FindChildren("*", "", true, false).OfType<EnemyBase>().ToArray();
			AssertBool(enemies.Any(enemy => enemy.GetMeta("persistent_id", "").AsString() == level.Encounters.GatekeeperId)).IsTrue();
			AssertBool(enemies.Any(enemy => enemy.SceneFilePath == scene)).IsTrue();
			if (scene == Statue) AssertInt(enemies.Count(enemy => enemy.SceneFilePath == Statue && enemy.IsConcealed)).IsEqual(2);
		}
	}

	[TestCase]
	public async Task ApproachingOneGuardWakesTheWholeFormation()
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var cleanup = runner;
		// A Cathedral doorway and a Sanctum aisle in the shipped floor generator.
		(ulong Seed, uint Depth, int Count)[] floors = [(13, 22, 2), (1, 24, 4)];
		foreach (var (seed, depth, count) in floors)
		{
			TestFactories.Regenerate(level, seed, depth);
			await TestFactories.AwaitPhysicsFrames(runner, 2);
			var guards = level.FindChildren("*", "", true, false).OfType<EnemyBase>()
				.Where(enemy => enemy.SceneFilePath == Statue).ToArray();
			AssertInt(guards.Length).IsEqual(count);
			AssertBool(guards.All(guard => guard.IsConcealed)).IsTrue();
			var hero = level.GetTree().GetNodesInGroup("player").OfType<Player>().Single();
			var first = guards[0].GlobalPosition;
			hero.GlobalPosition = first.MoveToward(guards[1].GlobalPosition, 1.5f);
			hero.ResetPhysicsInterpolation();
			AssertBool(guards.Any(guard => guard.GlobalPosition.HorizontalDistanceTo(hero.GlobalPosition) > 5.5f)).IsTrue();
			await TestFactories.AwaitPhysicsUntil(runner, () => guards.All(guard => !guard.IsConcealed), 1);
		}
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