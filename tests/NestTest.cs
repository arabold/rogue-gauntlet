namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>The great nest that breeds once seen, and the egg clutches that hatch once.</summary>
[TestSuite, RequireGodotRuntime]
public class NestTest
{
	private const string Nest = "res://scenes/levels/encounters/spider_nest.tscn";
	private const string Clutch = "res://scenes/levels/encounters/egg_clutch.tscn";

	private static T Place<T>(CombatHarness harness, string path, float distance) where T : MonsterNest
	{
		var nest = TestFactories.Load<PackedScene>(path).Instantiate<T>();
		nest.Position = harness.Player.GlobalPosition + Vector3.Back * distance;
		harness.Arena.AddChild(nest);
		return nest;
	}

	/// <summary>The living monsters of the kind <paramref name="nest"/> breeds.</summary>
	private static EnemyBase[] Brood(Node root, MonsterNest nest) => [.. root.FindChildren("*", "", true, false).OfType<EnemyBase>()
		.Where(enemy => enemy.SceneFilePath == nest.MinionScene.ResourcePath && !enemy.IsDead && !enemy.IsQueuedForDeletion())];

	private static void Strike(MonsterNest nest, float damage) => nest.TakeDamage(damage, Vector3.Forward, faction: DamageSourceFlags.Player);

	/// <summary>
	/// On generated floors each den is a dead end behind an ordinary door, holds its own brood and nobody else's, wakes
	/// when the hero sees it, keeps breeding up to its cap for nothing, and pays one good piece of gear when destroyed.
	/// </summary>
	[TestCase("spider_nest", 8)]
	[TestCase("bat_crag", 18)]
	[TestCase("rat_burrow", 13)]
	[TestCase("muck_mound", 14)]
	public async Task GreatNestsBreedOnceSeenAndPayWhenDestroyed(string name, int depth)
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var cleanup = runner;
		BroodNest nest = null;
		for (ulong seed = 1; seed <= 40 && nest == null; seed++)
		{
			level.MapGenerator.RunSeed = seed;
			TestFactories.Regenerate(level, seed, (uint)depth);
			await TestFactories.AwaitPhysicsFrames(runner, 2);
			nest = level.FindChildren("*", "", true, false).OfType<BroodNest>().SingleOrDefault();
		}
		AssertObject(nest).IsNotNull();
		var room = level.Floor.Rooms[level.Floor.RoomIdAt(nest.GlobalPosition)];
		var door = level.FindChildren("*", "", true, false).OfType<Door>().Single(door => nest.GetAncestorOrNull<Room>().IsAncestorOf(door));
		AssertBool(door.Lock?.Definition == null && door.Secret?.IsSecret != true).IsTrue();
		var residents = level.MapGenerator.EnemySpawnPoints.Where(spawn => level.Floor.RoomIdAt(spawn.GlobalPosition) == room.Id).ToList();
		AssertBool(residents.All(spawn => spawn.PersistentId.StartsWith(nest.SourceId + ":"))).IsTrue();
		AssertInt(residents.Count).IsEqual(nest.InitialBrood);

		await TestFactories.AwaitPhysicsSeconds(runner, 3);
		AssertBool(nest.IsAwake).IsFalse();
		AssertInt(nest.LivingBrood).IsEqual(nest.InitialBrood);

		var hero = level.GetTree().GetNodesInGroup("player").OfType<Player>().Single();
		hero.HurtBoxComponent.Invulnerable = true;
		TestFactories.PlaceAt(hero, level.Floor.FindFreePositionNear(nest.GlobalPosition + nest.GlobalBasis.Z * 4));
		await TestFactories.AwaitPhysicsUntil(runner, () => nest.IsAwake, 2);
		// The first group pours out together, and groups keep coming while a whole one still fits.
		await TestFactories.AwaitPhysicsUntil(runner, () => nest.LivingBrood > nest.InitialBrood, 5);
		await TestFactories.AwaitPhysicsSeconds(runner, .5f);
		AssertInt(nest.LivingBrood - nest.InitialBrood).IsBetween(nest.GroupMin, nest.GroupMax);
		// They fly out of the nest, out of reach, and are ordinary monsters once they have landed.
		var born = level.FindChildren("*", owned: false).OfType<EnemyBase>().Where(crawler => crawler.IsOffstage).ToArray();
		AssertInt(born.Length).IsGreater(0);
		await TestFactories.AwaitPhysicsUntil(runner, () => born.All(crawler => !crawler.IsOffstage), 3);
		foreach (var crawler in born)
		{
			var model = crawler.GetNode<Node3D>("Pivot/Model");
			AssertBool(model.IsVisibleInTree()).IsTrue();
			AssertFloat(model.Scale.X).IsGreater(.5f);
			AssertFloat(model.GlobalPosition.HorizontalDistanceTo(crawler.GlobalPosition)).IsLess(.5f);
		}
		// Breeding as fast as it can swell fills its cap sooner.
		nest.SpawnInterval = nest.SwellTime + .1f;
		await TestFactories.AwaitPhysicsUntil(runner, () => nest.LivingBrood > nest.MaximumAlive - nest.GroupMin, 30);
		await TestFactories.AwaitPhysicsSeconds(runner, nest.SpawnInterval * 2);
		AssertInt(nest.LivingBrood).IsBetween(nest.MaximumAlive - nest.GroupMin + 1, nest.MaximumAlive);

		// Those it bred for the hero pay nothing; those that were there first do.
		var crawlers = Brood(level, nest).Where(crawler => crawler.GlobalPosition.HorizontalDistanceTo(nest.GlobalPosition) < 30);
		int xp = hero.Stats.Xp;
		foreach (var bred in crawlers.Where(crawler => !crawler.HasMeta("persistent_id"))) bred.HealthComponent.TakeDamage(1000);
		AssertInt(hero.Stats.Xp).IsEqual(xp);

		// Its hoard bursts out with it, and only then does the floor remember it as gone.
		Strike(nest, 1000);
		AssertBool(level.Run.IsCleared(nest.SourceId)).IsFalse();
		await TestFactories.AwaitPhysicsUntil(runner, () => level.Run.IsCleared(nest.SourceId), 3);
		var drops = level.FindChildren("*", "", true, false).OfType<LootableItem>()
			.Where(item => item.Item is EquipableItem { Quality: >= ItemQuality.Magic } && item.GlobalPosition.HorizontalDistanceTo(nest.GlobalPosition) < 6).ToList();
		AssertInt(drops.Count).IsEqual(1);
		int left = nest.LivingBrood;
		await TestFactories.AwaitPhysicsSeconds(runner, nest.SpawnInterval * 2);
		AssertInt(nest.LivingBrood).IsLessEqual(left);
	}

	/// <summary>A great nest always pays: one uncursed piece of gear, magic or better, at every depth a den stands on.</summary>
	[TestCase]
	public void TheHoardIsAlwaysOneGoodPieceOfGear()
	{
		var hoard = TestFactories.Load<LootDropProfile>("res://scenes/items/loot/drops/nest_hoard.tres");
		foreach (uint depth in new uint[] { 3, 4, 8, 9, 13, 14 })
			for (ulong seed = 0; seed < 100; seed++)
			{
				using var rng = new RandomNumberGenerator { Seed = seed };
				var drop = LootTableComponent.GenerateOutcome(hoard, TestFactories.DeepPlace(depth), rng, "nest");
				AssertBool(drop.Count == 1 && drop[0].Item is EquipableItem { Quality: >= ItemQuality.Magic, IsCursed: false }).IsTrue();
			}
	}

	/// <summary>A small nest gives the hero a moment, then its brood flies out, out of reach until landed, as it falls apart.</summary>
	[TestCase]
	public async Task SmallNestsHatchOnceAndFallApart()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var cleanup = runner;
		foreach (string name in new[] { "bone_nest", "bat_roost", "slime_vat" })
		{
			var nest = Place<DestructibleNest>(harness, $"res://scenes/levels/encounters/{name}.tscn", 4);
			int brood = nest.BroodSize();
			using var sounds = new CueLog();
			await TestFactories.AwaitPhysicsSeconds(runner, nest.SwellTime * .8f);
			AssertBool(nest.HasHatched).IsFalse();
			await TestFactories.AwaitPhysicsUntil(runner, () => nest.HasHatched, 2);
			var born = Brood(harness.Arena, nest);
			AssertInt(born.Length).IsEqual(brood);
			AssertBool(born.All(minion => minion.IsOffstage)).IsTrue();
			// Heard stirring once, then bursting open; only a nest that is killed has throes.
			AssertArray(new[] { nest.StirCue, nest.ReleaseCue, nest.DyingCue }.Select(cue => sounds.Count(cue, nest))).ContainsExactly(1, 1, 0);
			// Its name goes with it.
			await TestFactories.AwaitPhysicsFrames(runner, 3);
			AssertBool(nest.GetNode<Node3D>("Nameplate").Visible).IsFalse();
			await TestFactories.AwaitPhysicsUntil(runner, () => born.All(minion => !minion.IsOffstage), 3);
			foreach (var minion in born)
			{
				var model = minion.GetNode<Node3D>("Pivot/Model");
				AssertBool(model.IsVisibleInTree() && model.Scale.X > .5f).IsTrue();
				AssertFloat(model.Position.Horizontal().Length()).IsLess(.5f);
				minion.QueueFree();
			}
			nest.QueueFree();
			await TestFactories.AwaitPhysicsFrames(runner, 2);
		}
	}

	[TestCase]
	public async Task AClutchHatchesOnceWhenTheHeroComesClose()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var cleanup = runner;
		var clutch = Place<EggClutch>(harness, Clutch, 6);
		await TestFactories.AwaitPhysicsSeconds(runner, 1);
		AssertBool(clutch.IsConcealed && Brood(harness.Arena, clutch).Length == 0).IsTrue();
		TestFactories.PlaceAt(harness.Player, clutch.GlobalPosition + Vector3.Forward * 2);
		await TestFactories.AwaitPhysicsUntil(runner, () => clutch.HasHatched, 1);
		AssertInt(Brood(harness.Arena, clutch).Length).IsBetween(clutch.BroodMin, clutch.BroodMax);
		// The empty shells are scenery.
		AssertBool(clutch.IsInGroup("enemy")).IsFalse();
	}

	[TestCase]
	public async Task AStrongBlowCrushesAClutchAndAWeakOneBurstsIt()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var cleanup = runner;
		var crushed = Place<EggClutch>(harness, Clutch, 8);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		Strike(crushed, crushed.HealthComponent.MaxHealth);
		await TestFactories.AwaitPhysicsFrames(runner, 3);
		AssertBool(crushed.HasHatched).IsTrue();
		AssertInt(Brood(harness.Arena, crushed).Length).IsEqual(0);

		var burst = Place<EggClutch>(harness, Clutch, 10);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		Strike(burst, burst.HealthComponent.MaxHealth / 2);
		await TestFactories.AwaitPhysicsFrames(runner, 3);
		AssertInt(Brood(harness.Arena, burst).Length).IsBetween(burst.BroodMin, burst.BroodMax);
	}

	/// <summary>Aim-assist and seeking spells leave a clutch alone, yet the mouse can pick it and a blast hits it. A nest is
	/// aimed at only when no monster is.</summary>
	[TestCase]
	public async Task AutomaticAimSkipsClutchesAndPrefersMonstersToTheNest()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var cleanup = runner;
		TestFactories.MovePracticeTargetAway(harness);
		var clutch = Place<EggClutch>(harness, Clutch, 5);
		var nest = Place<BroodNest>(harness, Nest, 8);
		nest.SetPhysicsProcess(false);
		var monster = TestFactories.SpawnHarnessMonster(harness, TestFactories.MinionScene, 11);
		monster.Position = harness.Player.GlobalPosition + new Vector3(3, 0, 11);
		await TestFactories.AwaitPhysicsFrames(runner, 3);

		var origin = harness.Player.GlobalPosition;
		var world = harness.Player.GetWorld3D();
		Node3D[] all = [clutch, nest, monster];
		var picked = AreaSpellTargets.NearestEligible(all, world, origin, 5);
		AssertBool(picked.SequenceEqual([monster, nest])).IsTrue();
		AssertBool(AttackController.IsTargetable(clutch)).IsFalse();
		AssertBool(harness.Player.PointerController.IsPickableEnemy(clutch)).IsTrue();
		AssertBool(harness.Player.PointerController.IsPickableEnemy(nest)).IsTrue();
	}
}
