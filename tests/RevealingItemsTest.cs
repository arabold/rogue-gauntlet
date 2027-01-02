namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>The scroll and potions that show the hero what the fog hides, read and drunk on a real floor.</summary>
[TestSuite, RequireGodotRuntime]
public class RevealingItemsTest
{
	private const string MagicMapping = "res://scenes/items/scrolls/scroll_magic_mapping.tres";
	private const string MindVision = "res://scenes/items/potions/potion_mind_vision_small.tres";
	private const string StoneSkin = "res://scenes/items/potions/potion_stone_skin_small.tres";

	/// <summary>
	/// Magic mapping maps the floor without lifting its fog; Mind Vision shows a monster beyond the explored rooms until
	/// it wears off; Stone Skin resists every element but arcane.
	/// </summary>
	[TestCase]
	public async Task MappingLeavesTheFogMindVisionShowsHiddenMonstersUntilItEndsAndStoneSkinResistsTheElements()
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var scope = runner;
		TestFactories.Regenerate(level, 42, 3);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		var player = (Player)level.GetTree().GetFirstNodeInGroup("player");
		var monsters = level.FindChildren("*", "", true, false).OfType<EnemyBase>().ToList();
		foreach (var monster in monsters) monster.EnemyBehaviorComponent.AIEnabled = false;
		var discovery = level.Discovery;

		int revealed = discovery.RevealedTiles.Count;
		TestFactories.Load<Scroll>(MagicMapping).PerformAction(player);
		AssertBool(discovery.IsMapped).IsTrue();
		AssertInt(discovery.RevealedTiles.Count).IsEqual(revealed);

		var unseen = monsters.First(monster => !monster.IsHiddenFromHero && monster.Xray != null
			&& !discovery.IsRevealedAt(monster.GlobalPosition));
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertBool(unseen.Xray.IsShown).IsFalse();
		// The potion's own effect, briefly: a full dose runs most of a minute.
		var sense = (StateEffect)TestFactories.Load<ConsumableItem>(MindVision).Effects.Single().Duplicate();
		sense.Seconds = 1;
		player.BuffController.ApplyBuff(sense);
		await TestFactories.AwaitPhysicsUntil(runner, () => unseen.Xray.IsShown, 1);
		await TestFactories.AwaitPhysicsUntil(runner, () => !unseen.Xray.IsShown, 2);

		TestFactories.Load<ConsumableItem>(StoneSkin).PerformAction(player);
		foreach (var element in new[] { DamageElement.Fire, DamageElement.Earth, DamageElement.Air, DamageElement.Water })
			AssertFloat(player.Stats.Resistance(element)).IsGreater(0);
		AssertFloat(player.Stats.Resistance(DamageElement.Arcane)).IsEqual(0);
	}

	private const string Forgetfulness = "res://scenes/items/potions/potion_forgetfulness_small.tres";

	/// <summary>
	/// Forgetfulness loses the map and every room the hero leaves, puts a message where the map was, and gives back a map
	/// that holds only where the hero stands; magic mapping ends it.
	/// </summary>
	[TestCase]
	public async Task ForgetfulnessClosesTheFogBehindTheHeroAndReturnsAnEmptyMap()
	{
		using var runner = TestFactories.LoadScene("res://scenes/main/main.tscn");
		await TestFactories.AwaitPhysicsFrames(runner, 5);
		var level = runner.Scene().GetNode<Level>("Level");
		foreach (var monster in level.FindChildren("*", "", true, false).OfType<EnemyBase>()) monster.EnemyBehaviorComponent.AIEnabled = false;
		var player = (Player)level.GetTree().GetFirstNodeInGroup("player");
		player.HurtBoxComponent.Invulnerable = true;
		var overlay = runner.Scene().GetNode<FloorMapOverlay>("FloorMapOverlay");
		var discovery = level.Discovery;
		var floor = level.Floor;
		Vector3 home = player.GlobalPosition;
		// Somewhere walkable no sight from home reaches, even through an open door.
		var away = floor.Rooms.Where(room => room.Id != floor.RoomIdAt(floor.Map.WorldToTile(home)))
			.Select(room => (Vector3)floor.Map.TileToWorld(room.ConnectorTiles[0]))
			.MaxBy(point => point.DistanceTo(home));
		discovery.RevealAll();
		discovery.Map();
		int whole = discovery.MapTiles.Count;
		await TestFactories.AwaitPhysicsSeconds(runner, .5f);
		// Torch flames and chest silhouettes stop looking for the fog once revealed, so they have to hear of forgotten ground.
		var flames = level.FindChildren("*", "", true, false).OfType<ExplorationGateComponent>()
			.Where(gate => gate.Target.Visible && gate.GlobalPosition.DistanceTo(away) < 8).ToList();
		var outlines = level.FindChildren("*", "", true, false).OfType<OcclusionXrayComponent>()
			.Where(xray => xray.Category == XrayCategory.Loot && xray.IsShown).ToList();
		AssertBool(flames.Count > 0 && outlines.Count > 0).IsTrue();

		var forget = (StateEffect)TestFactories.Load<ConsumableItem>(Forgetfulness).Effects.Single().Duplicate();
		forget.Seconds = 3;
		player.BuffController.ApplyBuff(forget);
		overlay.ToggleFromHud();
		AssertBool(overlay.Forgotten.Visible && !overlay.Map.Visible).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => !discovery.IsRevealedAt(away), 1);
		AssertBool(discovery.IsMapped).IsFalse();
		AssertBool(discovery.IsRevealedAt(home)).IsTrue();
		AssertBool(flames.Any(gate => gate.Target.Visible && !discovery.IsRevealedAt(gate.GlobalPosition))).IsFalse();
		AssertBool(outlines.Any(xray => xray.IsShown && !discovery.IsRevealedAt(((Node3D)xray.GetParent()).GlobalPosition))).IsFalse();

		// A doorway still belongs to the room the hero stands in.
		var room = floor.Rooms[floor.RoomIdAt(home)];
		player.GlobalPosition = (Vector3)floor.Map.TileToWorld(room.ConnectorTiles[0]) with { Y = home.Y };
		await TestFactories.AwaitPhysicsSeconds(runner, .3f);
		AssertBool(room.Tiles.All(discovery.RevealedTiles.Contains)).IsTrue();

		player.GlobalPosition = away with { Y = home.Y };
		await TestFactories.AwaitPhysicsUntil(runner, () => discovery.IsRevealedAt(away), 1);
		await TestFactories.AwaitPhysicsUntil(runner, () => !discovery.IsRevealedAt(home), 1);

		// The map comes back without the home room, and remembers again from here on.
		await TestFactories.AwaitPhysicsUntil(runner, () => overlay.Map.Visible, 3);
		AssertBool(overlay.Forgotten.Visible).IsFalse();
		AssertBool(discovery.MapTiles.Count < whole / 2 && !discovery.IsMappedAt(home)).IsTrue();
		player.GlobalPosition = home;
		await TestFactories.AwaitPhysicsUntil(runner, () => discovery.IsRevealedAt(home), 1);
		await TestFactories.AwaitPhysicsSeconds(runner, .3f);
		AssertBool(discovery.IsRevealedAt(away)).IsTrue();

		TestFactories.Load<ConsumableItem>(Forgetfulness).PerformAction(player);
		await TestFactories.AwaitPhysicsUntil(runner, () => !discovery.IsRevealedAt(away), 1);
		TestFactories.Load<Scroll>(MagicMapping).PerformAction(player);
		await TestFactories.AwaitPhysicsSeconds(runner, .3f);
		AssertBool(discovery.HeroIsForgetful).IsFalse();
		AssertInt(discovery.MapTiles.Count).IsGreater(whole / 2);

		// It travels with the hero: the next floor is forgotten too, whatever was explored there before.
		TestFactories.Load<ConsumableItem>(Forgetfulness).PerformAction(player);
		var traveler = PlayerSaveCodec.Capture(player, false);
		TestFactories.Regenerate(level, 43, 2);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		PlayerSaveCodec.Apply(level.GetTree().GetNodesInGroup("player").OfType<Player>().Single(level.IsAncestorOf), traveler);
		level.Discovery.RevealAll();
		int next = level.Discovery.RevealedTiles.Count;
		await TestFactories.AwaitPhysicsUntil(runner, () => level.Discovery.RevealedTiles.Count < next / 2, 1);
	}
}