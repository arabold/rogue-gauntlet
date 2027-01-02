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

	/// <summary>
	/// One sweep over the gargoyles' floors: each starts disguised, alone or in a formation, and approaching one guard wakes
	/// its whole formation, both in a room and on the open ground that island floors mostly consist of.
	/// </summary>
	[TestCase]
	public async Task EveryGargoyleStartsAsAStatueAndFormationsWakeTogether()
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var cleanup = runner;
		int lone = 0;
		bool wokeInRoom = false, wokeOutside = false;
		// Most pairs flank an entrance from inside its room, so floors are drawn until one waits out in a corridor too.
		for (ulong seed = 1; seed <= 12 && !(lone > 0 && wokeInRoom && wokeOutside); seed++)
		foreach (uint depth in new uint[] { 22, 23, 24, 25 })
		{
			TestFactories.Regenerate(level, seed, depth);
			await TestFactories.AwaitPhysicsFrames(runner, 2);
			var hero = level.GetTree().GetNodesInGroup("player").OfType<Player>().Single();
			var gargoyles = level.FindChildren("*", "", true, false).OfType<EnemyBase>()
				.Where(enemy => enemy.Definition.Id == "gargoyle").ToArray();
			AssertBool(gargoyles.All(gargoyle => gargoyle.IsConcealed))
				.OverrideFailureMessage($"seed {seed} depth {depth}: a gargoyle is not disguised").IsTrue();
			AssertBool(gargoyles.Any(IsLitAsMonster)).OverrideFailureMessage($"seed {seed} depth {depth}: the monster light gives a gargoyle away").IsFalse();
			foreach (var pack in gargoyles.GroupBy(TestFactories.PackOf))
			{
				EnemyBase[] guards = [.. pack];
				if (guards.Length == 1)
				{
					lone++;
					continue;
				}
				bool inRoom = level.Floor.RoomIdAt(guards[0].GlobalPosition) >= 0;
				if (inRoom ? wokeInRoom : wokeOutside) continue;
				TestFactories.PlaceAt(hero, guards[0].GlobalPosition.MoveToward(guards[1].GlobalPosition, 1.5f));
				// The hero wakes one guard; another stands out of its own wake radius.
				AssertBool(guards.Any(guard => guard.GlobalPosition.HorizontalDistanceTo(hero.GlobalPosition) > guard.AmbushComponent.WakeRadius)).IsTrue();
				await TestFactories.AwaitPhysicsUntil(runner, () => guards.All(guard => !guard.IsConcealed), 1);
				AssertBool(guards.All(IsLitAsMonster)).OverrideFailureMessage("a woken gargoyle stays as dark as a statue").IsTrue();
				if (inRoom) wokeInRoom = true;
				else wokeOutside = true;
			}
		}
		AssertInt(lone).IsGreater(0);
		AssertBool(wokeInRoom).IsTrue();
		AssertBool(wokeOutside).IsTrue();
	}

	private static bool IsLitAsMonster(EnemyBase enemy) =>
		enemy.Pivot.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()
			.Any(mesh => (mesh.Layers & VisualHelper.MonsterLightRenderLayer) != 0);

	/// <summary>
	/// A pair stands either side of open floor and watches an open approach. A floor once lined two up along a narrow
	/// corridor, facing its wall.
	/// </summary>
	[TestCase]
	public async Task PairedSentriesWatchAnOpenApproach()
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var cleanup = runner;
		int pairs = 0;
		// Which packs a floor draws shifts with every change to the catalog, so look through floors until some have pairs.
		for (ulong seed = 1; seed <= 12 && pairs < 3; seed++)
		{
			TestFactories.Regenerate(level, seed, 24);
			await TestFactories.AwaitPhysicsFrames(runner, 2);
			var map = level.Floor.Map;
			foreach (var pair in level.MapGenerator.EnemySpawnPoints.Where(spawn => spawn.Scenes[0].ResourcePath == Statue)
				.GroupBy(TestFactories.PackOf).Select(pack => pack.ToArray()).Where(pack => pack.Length == 2))
			{
				pairs++;
				string where = $"seed {seed}, {pair[0].PersistentId}";
				Vector3 middle = (pair[0].GlobalPosition + pair[1].GlobalPosition) / 2;
				// Each looks at the approach's middle, so their headings add up to its direction.
				Vector3 approach = -(pair[0].GlobalBasis.Z + pair[1].GlobalBasis.Z).Normalized() * Room.TileSize;
				AssertBool(map.HasWorldSight(pair[0].GlobalPosition, pair[1].GlobalPosition)).OverrideFailureMessage($"{where}: a wall between them").IsTrue();
				AssertBool(pair.All(sentry => map.HasWorldSight(sentry.GlobalPosition, middle + approach)))
					.OverrideFailureMessage($"{where}: a wall blocks its view").IsTrue();
			}
		}
		AssertInt(pairs).IsGreater(0);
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

	[TestCase]
	public async Task ItsShedStoneOutlastsAGargoyleKilledAsItWakes()
	{
		var (runner, harness, guard) = await TestFactories.StageHarnessMonster(Statue, 5);
		using var cleanup = runner;
		await TestFactories.AwaitPhysicsUntil(runner, () => guard.AmbushComponent.IsAwake, 1);
		guard.HealthComponent.TakeDamage(guard.HealthComponent.MaxHealth * 2);
		await TestFactories.AwaitPhysicsUntil(runner, () => !GodotObject.IsInstanceValid(guard), 4);
		AssertInt(Rubble()).IsGreater(0);
		await TestFactories.AwaitPhysicsUntil(runner, () => Rubble() == 0, 4);

		int Rubble() => harness.GetTree().Root.FindChildren("*", "", true, false).OfType<DebrisBurst>().Count(burst => burst.IsProcessing());
	}
}