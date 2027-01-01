namespace RogueGauntlet.Tests;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The sewer tentacle lies hidden in its pool, given away only by faint bubbles, until the hero comes to the bank; then
/// it erupts straight into a slam like a trap, aimed where the hero is heading, and keeps striking while the hero stays in
/// reach, over a railing too. After a while it dives to another spot of its water, badly hurt to a far one, and once the
/// hero leaves it dives and follows along the bank, never leaving the water.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class SewerTentacleTest
{
	private const string Tentacle = "res://scenes/enemies/tentacle/sewer_tentacle.tscn";

	[TestCase]
	public async Task TentacleWaitsHiddenThenStrikesTheHeroAtTheBankAndKeepsStrikingFromItsPool()
	{
		var (runner, harness, tentacle) = await TestFactories.StageHarnessMonster(Tentacle, 7);
		using var _ = runner;
		var player = harness.Player;
		Vector3 root = tentacle.GlobalPosition;
		float health = player.HealthComponent.CurrentHealth;

		// Out of reach it stays submerged and out of sight, however long the hero lingers.
		await TestFactories.AwaitPhysicsSeconds(runner, 1.5f);
		AssertBool(tentacle.AmbushComponent.IsDormant).IsTrue();
		AssertBool(tentacle.IsConcealed).IsTrue();
		AssertBool(tentacle.AmbushComponent.Tell.Visible).IsTrue();
		AssertFloat(player.HealthComponent.CurrentHealth).IsEqual(health);

		// The hero steps up to the bank: it erupts into a slam at once, the bubbles gone, leaving only a moment to react.
		StandAt(player, root, 2.4f);
		await TestFactories.AwaitPhysicsUntil(runner, () => tentacle.AmbushComponent.IsAwake, 1);
		ulong woke = Engine.GetPhysicsFrames();
		AssertBool(tentacle.AmbushComponent.Tell.Visible).IsFalse();
		await TestFactories.AwaitPhysicsUntil(runner, () => player.HealthComponent.CurrentHealth < health, 2);
		float reaction = (Engine.GetPhysicsFrames() - woke) / (float)Engine.PhysicsTicksPerSecond;
		AssertFloat(reaction).OverrideFailureMessage($"struck {reaction:0.00} s after waking").IsBetween(0.25f, 0.7f);

		// It stays up and strikes the hero again at the bank, never leaving its pool.
		StandAt(player, root, 2.4f);
		float hurt = player.HealthComponent.CurrentHealth;
		await TestFactories.AwaitPhysicsUntil(runner, () => player.HealthComponent.CurrentHealth < hurt, 5);
		AssertBool(tentacle.AmbushComponent.IsDormant).IsFalse();
		AssertFloat(tentacle.GlobalPosition.DistanceTo(root)).IsLess(0.05f);
	}

	/// <summary>It strikes where the hero is heading: running on along the bank is no way out, turning back is.</summary>
	[TestCase(true)]
	[TestCase(false)]
	public async Task TentacleStrikesAheadOfARunningHero(bool runsOn)
	{
		var (runner, harness, tentacle) = await TestFactories.StageHarnessMonster(Tentacle, 7);
		using var _ = runner;
		var player = harness.Player;
		Vector3 root = tentacle.GlobalPosition;
		TestFactories.PlaceAt(player, root + new Vector3(-5, 0, 3.1f));
		await TestFactories.AwaitPhysicsFrames(runner, 5);
		float health = player.HealthComponent.CurrentHealth;
		// Only its first strike counts: the later ones find the hero again wherever they went.
		int awake = 0;
		while (player.HealthComponent.CurrentHealth >= health && awake < 30 && player.GlobalPosition.X < root.X + 5)
		{
			if (runsOn || awake == 0) player.MovementComponent.SetInputDirection(Vector3.Right);
			else player.MovementComponent.SetInputDirection(Vector3.Left);
			await TestFactories.AwaitPhysicsFrames(runner, 1);
			if (tentacle.AmbushComponent.IsAwake) awake++;
		}
		AssertBool(player.HealthComponent.CurrentHealth < health)
			.OverrideFailureMessage($"at {player.GlobalPosition - root}, {awake} frames after it woke, at {player.Velocity.Length()} m/s").IsEqual(runsOn);
	}

	/// <summary>The low railing along a bank protects neither side: the tentacle wakes and strikes over it, and so does the hero.</summary>
	[TestCase]
	public async Task TentacleAndHeroStrikeEachOtherOverARailing()
	{
		var (runner, harness, tentacle) = await TestFactories.StageHarnessMonster(Tentacle, 7);
		using var _ = runner;
		var player = harness.Player;
		Vector3 root = tentacle.GlobalPosition;
		Vector3 bank = BankDirection(player, root);
		var railing = TestFactories.Box(root + bank * 1.2f + Vector3.Up * .555f, new Vector3(4, 1.11f, .5f), CollisionOutlines.PropsLayer);
		runner.Scene().AddChild(railing);
		StandAt(player, root, 2.2f);
		float health = player.HealthComponent.CurrentHealth;
		// Any other prop of that height, such as a crate, stands between them.
		await TestFactories.AwaitPhysicsSeconds(runner, 1.5f);
		AssertBool(tentacle.AmbushComponent.IsDormant).IsTrue();
		railing.CollisionLayer |= CollisionOutlines.RailingLayer;
		await TestFactories.AwaitPhysicsUntil(runner, () => player.HealthComponent.CurrentHealth < health, 3);

		tentacle.EnemyBehaviorComponent.AIEnabled = false;
		float unhurt = tentacle.HealthComponent.CurrentHealth;
		StandAt(player, root, 2.0f);
		player.MovementComponent.SetLookAtDirection(-bank);
		await TestFactories.AwaitPhysicsUntil(runner, () =>
		{
			if (!player.AttackController.IsAttacking) player.AttackController.PerformMeleeAttack();
			return tentacle.HealthComponent.CurrentHealth < unhurt;
		}, 5);
	}

	/// <summary>
	/// After a while in the open it sinks out of sight, unseen until its bubbles show at another spot of its water, and
	/// erupts there at a hero who stands in reach.
	/// </summary>
	[TestCase]
	public async Task TentacleDivesAndStrikesAgainFromAnotherSpot()
	{
		var (runner, harness, tentacle) = await TestFactories.StageHarnessMonster(Tentacle, 7);
		using var _ = runner;
		var player = harness.Player;
		player.HealthComponent.SetHealth(1000, 1000);
		var ambush = tentacle.AmbushComponent;
		Vector3 root = tentacle.GlobalPosition;
		Vector3 bank = BankDirection(player, root);
		var home = new Transform3D(Basis.LookingAt(bank, Vector3.Up), root);
		ambush.LurkSites = [home.TranslatedLocal(Vector3.Left * 1.1f), home, home.TranslatedLocal(Vector3.Right * 1.1f)];
		StandAt(player, root, 2.2f);
		await TestFactories.AwaitPhysicsUntil(runner, () => ambush.State == AmbushState.Hunting, 2);

		await TestFactories.AwaitPhysicsUntil(runner, () => ambush.IsDormant, 20);
		AssertBool(tentacle.IsHiddenFromHero).IsTrue();
		AssertBool(ambush.Tell.Visible).IsFalse();
		AssertObject(tentacle.EnemyBehaviorComponent.Target).IsNull();

		// Its bubbles give it away before it strikes. Its blows had pushed the hero from the bank, who steps up again.
		StandAt(player, root, 2.2f);
		await TestFactories.AwaitPhysicsUntil(runner, () => ambush.Tell.Visible, 2);
		Vector3 moved = tentacle.GlobalPosition - root;
		AssertFloat(moved.Length()).IsGreater(.9f);
		AssertFloat(moved.Dot(bank)).IsEqualApprox(0, .05f);
		AssertBool(ambush.IsDormant).IsTrue();
		float health = player.HealthComponent.CurrentHealth;
		await TestFactories.AwaitPhysicsUntil(runner, () => player.HealthComponent.CurrentHealth < health, 5);
		AssertBool(tentacle.IsConcealed).IsFalse();
	}

	/// <summary>Badly hurt, it breaks off at once and hides far from the hero, then ambushes them again when they come near.</summary>
	[TestCase]
	public async Task BadlyHurtTentacleFleesAndAmbushesAgain()
	{
		var (runner, harness, tentacle) = await TestFactories.StageHarnessMonster(Tentacle, 7);
		using var _ = runner;
		var player = harness.Player;
		player.HealthComponent.SetHealth(1000, 1000);
		var ambush = tentacle.AmbushComponent;
		Vector3 root = tentacle.GlobalPosition;
		var home = new Transform3D(Basis.LookingAt(BankDirection(player, root), Vector3.Up), root);
		ambush.LurkSites = [.. new[] { 0, 1.1f, 6, 7, 8 }.Select(along => home.TranslatedLocal(Vector3.Right * along))];
		StandAt(player, root, 2.2f);
		await TestFactories.AwaitPhysicsUntil(runner, () => ambush.State == AmbushState.Hunting, 2);
		tentacle.HealthComponent.SetHealth(tentacle.HealthComponent.MaxHealth * .3f, tentacle.HealthComponent.MaxHealth);

		// Sooner than an unhurt one would dive, whose fight in the open lasts at least four seconds.
		await TestFactories.AwaitPhysicsUntil(runner, () => ambush.IsDormant, 3.5f);
		await TestFactories.AwaitPhysicsUntil(runner, () => ambush.Tell.Visible, 4);
		AssertFloat(tentacle.GlobalPosition.HorizontalDistanceTo(root)).IsGreater(5);
		await TestFactories.AwaitPhysicsSeconds(runner, 3);
		AssertBool(ambush.IsDormant).IsTrue();

		float health = player.HealthComponent.CurrentHealth;
		StandAt(player, tentacle.GlobalPosition, 2.2f);
		await TestFactories.AwaitPhysicsUntil(runner, () => player.HealthComponent.CurrentHealth < health, 3);
		AssertBool(tentacle.IsConcealed).IsFalse();
	}

	/// <summary>Time spent in a paused menu does not bring its next dive closer.</summary>
	[TestCase]
	public async Task TentacleCountsOnlyPlayedTimeInTheOpen()
	{
		var (runner, harness, tentacle) = await TestFactories.StageHarnessMonster(Tentacle, 7);
		using var _ = runner;
		var ambush = tentacle.AmbushComponent;
		StandAt(harness.Player, tentacle.GlobalPosition, 2.4f);
		await TestFactories.AwaitPhysicsUntil(runner, () => ambush.State == AmbushState.Hunting && ambush.HuntingSeconds > .2f, 2);
		var tree = tentacle.GetTree();
		tree.Paused = true;
		await TestFactories.AwaitPhysicsFrames(runner, 300);
		tree.Paused = false;
		AssertFloat(ambush.HuntingSeconds).IsLess(1);
	}

	/// <summary>Killed on its unseen way, it stays where its loot dropped instead of turning up at the other spot.</summary>
	[TestCase]
	public async Task TentacleKilledWhileDivingStaysWhereItDied()
	{
		var (runner, harness, tentacle) = await TestFactories.StageHarnessMonster(Tentacle, 7);
		using var _ = runner;
		var ambush = tentacle.AmbushComponent;
		Vector3 root = tentacle.GlobalPosition;
		StandAt(harness.Player, root, 2.4f);
		await TestFactories.AwaitPhysicsUntil(runner, () => ambush.State == AmbushState.Hunting, 2);
		ambush.Hide(new Transform3D(Basis.Identity, root + Vector3.Right * 6), .5f, 1);
		tentacle.HealthComponent.TakeDamage(tentacle.HealthComponent.MaxHealth * 10);
		AssertBool(tentacle.IsDead).IsTrue();
		for (int frame = 0; frame < 60 && GodotObject.IsInstanceValid(tentacle); frame++)
		{
			AssertFloat(tentacle.GlobalPosition.HorizontalDistanceTo(root)).IsLess(.1f);
			AssertBool(ambush.Tell.Visible).IsFalse();
			await TestFactories.AwaitPhysicsFrames(runner, 1);
		}
	}

	/// <summary>Two in the same water, as in the Gelatinous Cube's basin, never come up in the same spot.</summary>
	[TestCase]
	public async Task TentaclesSharingAPoolComeUpApart()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var _ = runner;
		var monsters = TestFactories.Tool<MonsterTool>(harness.Arena);
		monsters.Count = 2;
		monsters.AIEnabled = true;
		monsters.Spawn(TestFactories.Load<PackedScene>(Tentacle), 7);
		EnemyBase[] pair = [.. monsters.SpawnedMonsters];
		var (first, second) = (pair[0], pair[1]);
		Vector3 middle = new(0, first.GlobalPosition.Y, -5);
		TestFactories.PlaceAt(first, middle + Vector3.Left * 2.5f);
		TestFactories.PlaceAt(second, middle + Vector3.Right * 2.5f);
		// The only other spot for either lies between them.
		first.AmbushComponent.LurkSites = second.AmbushComponent.LurkSites = [new Transform3D(Basis.LookingAt(Vector3.Back, Vector3.Up), middle)];
		harness.Player.HealthComponent.SetHealth(5000, 5000);
		TestFactories.PlaceAt(harness.Player, middle + Vector3.Back * 2.2f);
		await TestFactories.AwaitPhysicsUntil(runner, () => !first.AmbushComponent.IsDormant && !second.AmbushComponent.IsDormant, 3);
		// Badly hurt, both flee at once, and the one free spot has room for only one of them.
		foreach (var tentacle in pair) tentacle.HealthComponent.SetHealth(tentacle.HealthComponent.MaxHealth * .1f, tentacle.HealthComponent.MaxHealth);
		bool moved = false;
		for (int frame = 0; frame < 600; frame++)
		{
			await TestFactories.AwaitPhysicsFrames(runner, 1);
			AssertFloat(first.GlobalPosition.HorizontalDistanceTo(second.GlobalPosition)).IsGreater(1.9f);
			moved |= pair.Any(tentacle => tentacle.GlobalPosition.HorizontalDistanceTo(middle) < .1f);
		}
		AssertBool(moved).IsTrue();
	}

	/// <summary>One on a long way still lies where it sank, so another does not come up there before it is gone.</summary>
	[TestCase]
	public async Task TentacleDoesNotDiveToWhereAnotherIsStillLeaving()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var _ = runner;
		var monsters = TestFactories.Tool<MonsterTool>(harness.Arena);
		monsters.Count = 2;
		monsters.AIEnabled = true;
		monsters.Spawn(TestFactories.Load<PackedScene>(Tentacle), 7);
		EnemyBase[] pair = [.. monsters.SpawnedMonsters];
		var (leaving, fleeing) = (pair[0], pair[1]);
		Vector3 middle = new(0, leaving.GlobalPosition.Y, -5);
		TestFactories.PlaceAt(leaving, middle + Vector3.Left * 2.5f);
		TestFactories.PlaceAt(fleeing, middle + Vector3.Right * 2.5f);
		harness.Player.HealthComponent.SetHealth(5000, 5000);
		TestFactories.PlaceAt(harness.Player, middle + Vector3.Back * 2.2f);
		await TestFactories.AwaitPhysicsUntil(runner, () => !leaving.AmbushComponent.IsDormant && !fleeing.AmbushComponent.IsDormant, 3);

		leaving.AmbushComponent.Hide(new Transform3D(Basis.Identity, middle + Vector3.Left * 12), 8, 1, holdsSite: true);
		fleeing.AmbushComponent.LurkSites = [leaving.GlobalTransform];
		bool hid = false;
		fleeing.AmbushComponent.Hid += () => hid = true;
		fleeing.HealthComponent.SetHealth(fleeing.HealthComponent.MaxHealth * .1f, fleeing.HealthComponent.MaxHealth);
		for (int frame = 0; frame < 600 && leaving.AmbushComponent.IsTravelling; frame++)
		{
			AssertFloat(leaving.GlobalPosition.HorizontalDistanceTo(fleeing.GlobalPosition)).IsGreater(1.9f);
			await TestFactories.AwaitPhysicsFrames(runner, 1);
		}
		AssertBool(leaving.AmbushComponent.IsTravelling).IsFalse();
		AssertBool(hid).IsTrue();
	}

	/// <summary>On a real sewer floor it follows the hero along the bank under water, strikes there, then dives again.</summary>
	[TestCase]
	public async Task TentacleFollowsTheHeroThroughItsPool()
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var _ = runner;
		for (ulong seed = 1; seed <= 40; seed++)
		{
			TestFactories.Regenerate(level, seed, 13);
			var floor = level.Floor;
			await TestFactories.AwaitPhysicsFrames(runner, 2);
			var tentacle = level.FindChildren("*", "", true, false).OfType<EnemyBase>().FirstOrDefault(enemy => enemy.SceneFilePath == Tentacle);
			if (tentacle == null) continue;
			bool InWater() => floor.IsWater(floor.Map.WorldToTile(tentacle.GlobalPosition));
			Vector3 home = tentacle.GlobalPosition;
			await TestFactories.AwaitPhysicsFrames(runner, 2);
			// It may come up only where it can swim, not in another basin of the same room.
			var joined = JoinedWater(floor, floor.Map.WorldToTile(home));
			AssertArray(tentacle.AmbushComponent.LurkSites.ToArray()).IsNotEmpty();
			AssertBool(tentacle.AmbushComponent.LurkSites.All(site => joined.Contains(floor.Map.WorldToTile(site.Origin)))).OverrideFailureMessage($"seed {seed}: a dive leads out of its water").IsTrue();
			// A bank spot it can only reach by swimming.
			var bank = Enumerable.Range(0, 72).Select(i => home + Vector3.Forward.Rotated(Vector3.Up, i * Mathf.Tau / 24) * (6 + i / 24 * 1.5f))
				.Where(spot => floor.IsReachable(spot) && Enumerable.Range(0, 8).Any(a =>
					floor.IsWater(floor.Map.WorldToTile(spot + Vector3.Forward.Rotated(Vector3.Up, a * Mathf.Tau / 8) * 1.5f))))
				.Cast<Vector3?>().FirstOrDefault();
			if (bank is not { } goal) continue;
			foreach (var other in level.FindChildren("*", "", true, false).OfType<EnemyBase>().Where(enemy => enemy != tentacle)) other.QueueFree();
			var hero = level.GetTree().GetNodesInGroup("player").OfType<Player>().Single();
			hero.HurtBoxComponent.Invulnerable = true;
			TestFactories.PlaceAt(hero, goal);
			for (int frame = 0; frame < 300 && !tentacle.AmbushComponent.IsAwake; frame++)
			{
				await TestFactories.AwaitPhysicsFrames(runner, 1);
				AssertBool(InWater()).OverrideFailureMessage($"seed {seed}: left the water at {tentacle.GlobalPosition}").IsTrue();
			}
			if (!tentacle.AmbushComponent.IsAwake) continue; // Another pool's bank, which its water does not reach.
			AssertFloat(tentacle.GlobalPosition.HorizontalDistanceTo(home)).IsGreater(1.5f);
			TestFactories.PlaceAt(hero, floor.Arrival.LandingPosition);
			await TestFactories.AwaitPhysicsUntil(runner, () => tentacle.IsConcealed && tentacle.AmbushComponent.Tell.Visible, 5);

			// Badly hurt it gets away from the hero and stays there, instead of following them again.
			TestFactories.PlaceAt(hero, goal);
			await TestFactories.AwaitPhysicsUntil(runner, () => tentacle.AmbushComponent.State == AmbushState.Hunting, 8);
			tentacle.HealthComponent.SetHealth(tentacle.HealthComponent.MaxHealth * .3f, tentacle.HealthComponent.MaxHealth);
			await TestFactories.AwaitPhysicsUntil(runner, () => tentacle.IsConcealed && tentacle.AmbushComponent.Tell.Visible, 8);
			// Arriving in a narrow channel, its rim nudges the body aside once.
			await TestFactories.AwaitPhysicsFrames(runner, 10);
			Vector3 refuge = tentacle.GlobalPosition;
			AssertBool(InWater()).IsTrue();
			AssertFloat(refuge.HorizontalDistanceTo(hero.GlobalPosition)).IsGreater(tentacle.AmbushComponent.WakeRadius);
			await TestFactories.AwaitPhysicsSeconds(runner, 2);
			AssertFloat(tentacle.GlobalPosition.HorizontalDistanceTo(refuge)).IsLess(.05f);
			return;
		}
		AssertBool(false).OverrideFailureMessage("no sewer floor had a tentacle that could follow the hero").IsTrue();
	}

	/// <summary>The combat arena's pools play like a floor's: the tentacle spawns in the water, follows there and strikes at the bank.</summary>
	[TestCase("Pool")]
	[TestCase("Railed pool")]
	public async Task TentacleHuntsFromTheArenasPool(string arrangement)
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var _ = runner;
		var (arena, player) = (harness.Arena, harness.Player);
		var level = TestFactories.Tool<LevelTool>(arena);
		int Arrangement(string name) => System.Array.FindIndex(arena.Stage.Arrangements, entry => entry.DisplayName == name);
		bool InWater(Node3D actor) => arena.Floor.IsWater(arena.Floor.Map.WorldToTile(actor.GlobalPosition));

		// A hero the water would enclose steps out of it.
		TestFactories.PlaceAt(player, new Vector3(0, 0, -9));
		level.SetWalls(Arrangement(arrangement));
		AssertBool(InWater(player)).IsFalse();

		TestFactories.PlaceAt(player, new Vector3(-4, 0, -2));
		AssertBool(harness.ExecuteCommand("spawn", Tentacle)).IsTrue();
		var tentacle = harness.Monster;
		harness.ExecuteCommand("automation", value: 1);
		await TestFactories.AwaitPhysicsFrames(runner, 4);
		AssertBool(InWater(tentacle)).IsTrue();
		AssertArray(tentacle.AmbushComponent.LurkSites.ToArray()).IsNotEmpty();

		// Along the bank, past where it could reach from where it spawned.
		Vector3 home = tentacle.GlobalPosition;
		float health = player.HealthComponent.CurrentHealth;
		TestFactories.PlaceAt(player, new Vector3(4, 0, -4.9f));
		await TestFactories.AwaitPhysicsUntil(runner, () => player.HealthComponent.CurrentHealth < health, 5);
		AssertFloat(tentacle.GlobalPosition.HorizontalDistanceTo(home)).IsGreater(1.5f);
		AssertBool(InWater(tentacle)).IsTrue();

		level.SetWalls(Arrangement("Open"));
		AssertObject(arena.Floor).IsNull();
		AssertBool(arena.NavigationFor(NavigationLayer.Ground).IsTraversable(new Vector3(0, 0, -10), .5f)).IsTrue();
	}

	/// <summary>A crate between it and a close hero does not leave it stuck under water: it swims on to where it can strike.</summary>
	[TestCase]
	public async Task TentacleSwimsPastACrateThatHidesTheHero()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var _ = runner;
		var (arena, player) = (harness.Arena, harness.Player);
		TestFactories.Tool<LevelTool>(arena).SetWalls(System.Array.FindIndex(arena.Stage.Arrangements, entry => entry.DisplayName == "Pool"));
		TestFactories.PlaceAt(player, new Vector3(-4, 0, -2));
		harness.ExecuteCommand("spawn", Tentacle);
		var ambush = harness.Monster.AmbushComponent;
		Vector3 home = harness.Monster.GlobalPosition;
		arena.AddChild(TestFactories.Box(home + new Vector3(1.2f, 1, 1.2f), new Vector3(.8f, 2, 1), CollisionOutlines.PropsLayer));
		TestFactories.PlaceAt(player, home + new Vector3(2.6f, 0, 2.3f));
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertFloat(player.GlobalPosition.HorizontalDistanceTo(home)).IsLess(ambush.WakeRadius);
		harness.ExecuteCommand("automation", value: 1);
		await TestFactories.AwaitPhysicsUntil(runner, () => ambush.IsAwake, 3);
	}

	/// <summary>Beside a lake the debug menu puts a tentacle in its water, with banks to dive to.</summary>
	[TestCase]
	public async Task TentacleSpawnedBesideALakeEndsUpInItsWater()
	{
		using var runner = TestFactories.LoadScene("res://scenes/main/main.tscn");
		await TestFactories.AwaitPhysicsFrames(runner, 5);
		var level = runner.Scene().GetNode<Level>("Level");
		TestFactories.Regenerate(level, 4107, 17, TestFactories.Load<FloorProfile>("res://scenes/levels/generators/floor_profiles/underground_lake.tres"));
		TestFactories.RemoveFloorMonsters(level);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		var floor = level.Floor;
		var hero = level.GetTree().GetNodesInGroup("player").OfType<Player>().Single();
		TestFactories.PlaceAt(hero, floor.ShoreSites([])[0].TranslatedLocal(Vector3.Forward * 2).Origin);
		var tentacle = (EnemyBase)TestFactories.Tool<MonsterTool>(runner.Scene()).Spawn(TestFactories.Load<PackedScene>(Tentacle), 3);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertBool(floor.IsWater(floor.Map.WorldToTile(tentacle.GlobalPosition))).IsTrue();
		AssertInt(tentacle.AmbushComponent.LurkSites.Count).IsGreater(1);
	}

	private static HashSet<Vector2I> JoinedWater(GeneratedFloor floor, Vector2I from)
	{
		var joined = new HashSet<Vector2I> { from };
		var open = new Queue<Vector2I>(joined);
		while (open.TryDequeue(out var tile))
			foreach (var next in MapData.CardinalOffsets.Select(offset => tile + offset))
				if (floor.IsWater(next) && joined.Add(next)) open.Enqueue(next);
		return joined;
	}

	private static Vector3 BankDirection(Player player, Vector3 root) => (player.GlobalPosition - root).Horizontal().Normalized();

	/// <summary>Puts the hero <paramref name="distance"/> from the tentacle's root, on the side they stand.</summary>
	private static void StandAt(Player player, Vector3 root, float distance) =>
		TestFactories.PlaceAt(player, root + BankDirection(player, root) * distance);
}
