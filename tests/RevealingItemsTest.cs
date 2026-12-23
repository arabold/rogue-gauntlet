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
}