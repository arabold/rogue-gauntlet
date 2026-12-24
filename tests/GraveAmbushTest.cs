namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>Zombies lie buried beside graves until the hero comes close, then dig themselves out and hunt.</summary>
[TestSuite, RequireGodotRuntime]
public class GraveAmbushTest
{
	private const string Buried = "res://scenes/enemies/undead/zombie_walker_buried.tscn";

	/// <summary>
	/// On generated graveyards every buried zombie lies still under open floor; the hero coming close to one
	/// brings its whole pack out at once.
	/// </summary>
	[TestCase]
	public async Task BuriedZombiesRiseTogetherBesideTheirGraves()
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var cleanup = runner;
		int graveyards = 0, crypts = 0;
		for (ulong seed = 1; seed <= 60 && (graveyards < 2 || crypts < 1); seed++)
		{
			TestFactories.Regenerate(level, seed, seed % 2 == 0 ? 3u : 4u);
			await TestFactories.AwaitPhysicsFrames(runner, 2);
			var zombies = level.FindChildren("*", "", true, false).OfType<EnemyBase>().Where(enemy => enemy.SceneFilePath == Buried).ToArray();
			if (zombies.Length == 0) continue;
			bool crypt = level.Floor.Rooms[level.Floor.RoomIdAt(zombies[0].GlobalPosition)].TypeId == "crypt";
			if (crypt ? crypts >= 1 : graveyards >= 2) continue;
			if (crypt) crypts++; else graveyards++;

			var hero = level.GetTree().GetNodesInGroup("player").OfType<Player>().Single();
			hero.HurtBoxComponent.Invulnerable = true;
			foreach (var pack in zombies.GroupBy(PackOf))
			{
				string at = $"seed {seed}: {pack.Key}";
				foreach (var zombie in pack)
				{
					AssertBool(zombie.IsConcealed).OverrideFailureMessage($"{at} woke on its own").IsTrue();
					AssertBool(level.Floor.IsReachable(zombie.GlobalPosition)).OverrideFailureMessage($"{at} lies under something solid").IsTrue();
				}
				TestFactories.PlaceAt(hero, ((Node3D)pack.Last()).ToGlobal(Vector3.Forward * 2f));
				await TestFactories.AwaitPhysicsUntil(runner, () => pack.All(zombie => zombie.AmbushComponent.IsAwake), 1);
				foreach (var zombie in pack) zombie.QueueFree();
			}
		}
		AssertInt(graveyards).IsEqual(2);
		AssertInt(crypts).IsEqual(1);
	}

	[TestCase]
	public async Task ABuriedZombieCannotBeHitUntilTheHeroComesClose()
	{
		var (runner, harness, zombie) = await TestFactories.StageHarnessMonster(Buried, 6);
		using var cleanup = runner;
		var body = harness.Player.CollisionMask & zombie.CollisionLayer;
		AssertInt((int)body).IsEqual(0);
		AssertInt((int)zombie.HurtBoxComponent.CollisionLayer).IsEqual(0);
		await TestFactories.AwaitPhysicsSeconds(runner, 1);
		AssertBool(zombie.IsConcealed).IsTrue();
		TestFactories.PlaceAt(harness.Player, zombie.GlobalPosition + Vector3.Back * 2);
		float health = harness.Player.HealthComponent.CurrentHealth;
		await TestFactories.AwaitPhysicsUntil(runner, () => zombie.AmbushComponent.IsAwake, 1);
		AssertBool(zombie.HurtBoxComponent.CollisionLayer != 0 && zombie.AmbushComponent.Model.Visible).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => harness.Player.HealthComponent.CurrentHealth < health, 6);
	}

	private static string PackOf(EnemyBase zombie)
	{
		string id = zombie.GetMeta("persistent_id").AsString();
		return id[..id.LastIndexOf(':')];
	}
}