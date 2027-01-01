namespace RogueGauntlet.Tests;

using Godot;
using GdUnit4;
using System.Linq;
using System.Threading.Tasks;
using static GdUnit4.Assertions;

/// <summary>Undiscovered loot never renders its model, particles, light or x-rays, for either world-spawn hierarchy.</summary>
[TestSuite, RequireGodotRuntime]
public class LootExplorationVisibilityTest
{
	private static LootableItem Pickup()
	{
		var pickup = TestFactories.Load<PackedScene>("res://scenes/items/lootable_item.tscn").Instantiate<LootableItem>();
		pickup.Item = ItemFactory.Create(TestFactories.Load<Item>("res://scenes/items/keys/key/key_gold_treasury.tres"));
		pickup.Animate = false;
		return pickup;
	}
	private static void Reveal(Level level, GeneratedFloor floor, Vector3 point)
	{
		TestFactories.RevealTileAt(level.Discovery, floor.Map, point);
		SignalBus.EmitRoomEntered(-1);
	}
	private static void AssertPresentation(LootableItem pickup, bool revealed)
	{
		AssertBool(pickup.IsVisibleInTree()).IsEqual(revealed);
		AssertBool(pickup.Pivot.IsVisibleInTree()).IsEqual(revealed);
		var beam = pickup.GetNode<LootBeam>("LootBeam");
		AssertBool(beam.IsVisibleInTree()).IsEqual(revealed);
		AssertBool(beam.GetNode<GpuParticles3D>("Sparks").Emitting).IsEqual(revealed);
		if (!revealed)
		{
			AssertBool(pickup.FindChildren("*", "GeometryInstance3D", true, false)
				.OfType<GeometryInstance3D>().All(mesh => !mesh.IsVisibleInTree())).IsTrue();
		}
	}
	[TestCase(false), TestCase(true)]
	public async Task GeneratedAndRuntimeLootStayHiddenUntilTheirOwnTileIsExplored(bool runtimeWorld)
	{
		using var runner = TestFactories.LoadScene("res://scenes/debug/effects/world_effect_harness.tscn");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		var (level, map) = TestFactories.UngeneratedLevel();
		var pickup = Pickup(); pickup.Position = new Vector3(8, 0, 8);
		if (runtimeWorld) level.AddWorldNode(pickup);
		else map.GetNode<Node3D>("FloorContent").AddChild(pickup);
		// The pickup becomes ready before the map exists. It must fail closed.
		TestFactories.AddToSceneTree(level);
		AssertPresentation(pickup, false);
		await TestFactories.AwaitPhysicsFrames(runner, 3);
		AssertPresentation(pickup, false); // The map has not been generated yet either.
		var floor = TestFactories.StartEmptyFloor(level, map);
		await TestFactories.AwaitPhysicsFrames(runner, 3);
		AssertPresentation(pickup, false);
		var helpers = pickup.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()
			.Where(m => VisualHelper.IsHelper(m)).ToArray();
		AssertBool(helpers.Length > 0).IsTrue(); AssertBool(helpers.All(m => !m.Visible)).IsTrue();
		// Uncovering a neighboring cell must not expose this pickup or its tall particles.
		Reveal(level, floor, pickup.GlobalPosition + Vector3.Right * 4);
		await TestFactories.AwaitPhysicsFrames(runner, 2); AssertPresentation(pickup, false);
		Reveal(level, floor, pickup.GlobalPosition);
		await TestFactories.AwaitPhysicsFrames(runner, 3); AssertPresentation(pickup, true);
		AssertBool(helpers.Any(m => m.Visible)).IsEqual(GameDebug.LootXrayEnabled);
		// Moving into unexplored space must suppress even previously running particles.
		pickup.GlobalPosition += Vector3.Back * 4;
		await TestFactories.AwaitPhysicsFrames(runner, 2); AssertPresentation(pickup, false);
	}
	[TestCase]
	public async Task StandalonePreviewsRemainVisibleAndTheBeamTogglesWithItsSparks()
	{
		using var runner = TestFactories.LoadScene("res://scenes/debug/effects/world_effect_harness.tscn");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		var pickup = TestFactories.AddToSceneTree(Pickup());
		await TestFactories.AwaitPhysicsFrames(runner, 3); AssertPresentation(pickup, true);
		var beam = pickup.GetNode<LootBeam>("LootBeam");
		beam.SetActive(false);
		AssertBool(beam.GetNode<GpuParticles3D>("Sparks").Emitting).IsFalse();
		AssertBool(beam.IsVisibleInTree()).IsFalse();
		beam.SetActive(true); beam.SetActive(true); // A repeated request keeps it on.
		AssertBool(beam.GetNode<GpuParticles3D>("Sparks").Emitting).IsTrue();
		AssertBool(beam.IsVisibleInTree()).IsTrue();
	}
	/// <summary>A great find chimes once, when it can be seen and heard; a lesser one stays silent.</summary>
	[TestCase(ItemQuality.Unique, 1), TestCase(ItemQuality.Rare, 1), TestCase(ItemQuality.Magic, 0)]
	public async Task AGreatFindChimesOnceWhenItComesIntoView(ItemQuality quality, int chimes)
	{
		using var runner = TestFactories.LoadScene("res://scenes/debug/effects/world_effect_harness.tscn");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		var (level, map) = TestFactories.UngeneratedLevel();
		TestFactories.AddToSceneTree(level);
		var floor = TestFactories.StartEmptyFloor(level, map);
		var pickup = Found(quality);
		level.AddWorldNode(pickup, new Vector3(8, 0, 8));
		// Without this the harness camera may not have the item in its picture.
		runner.Scene().GetViewport().GetCamera3D().LookAtFromPosition(new Vector3(8, 10, 18), new Vector3(8, 0, 8));
		int heard = 0;
		void Count(SoundCueProfile cue, Node source, Vector3 position, float volume) { if (source == pickup) heard++; }
		SignalBus.Instance.WorldSoundEmitted += Count;
		try
		{
			await TestFactories.AwaitPhysicsFrames(runner, 3);
			AssertInt(heard).IsEqual(0);
			// Out of earshot it keeps its chime for later.
			var listener = new AudioListener3D { Position = new Vector3(8, 0, 80) };
			runner.Scene().AddChild(listener); listener.MakeCurrent();
			Reveal(level, floor, pickup.GlobalPosition);
			await TestFactories.AwaitPhysicsFrames(runner, 10);
			AssertInt(heard).OverrideFailureMessage("chimed out of earshot").IsEqual(0);
			listener.Position = pickup.GlobalPosition;
			await TestFactories.AwaitPhysicsFrames(runner, 10);
			AssertInt(heard).IsEqual(chimes);
			// A generated item whose tile is uncovered before its first frame is a find all the same.
			var first = pickup; pickup = Found(quality); heard = 0;
			level.AddWorldNode(pickup, first.GlobalPosition);
			await TestFactories.AwaitPhysicsFrames(runner, 10);
			AssertInt(heard).IsEqual(chimes);
			// What the hero puts down in explored space is no find.
			var dropped = pickup; pickup = Found(quality); heard = 0;
			pickup.IsKnownIfExplored = true;
			level.AddWorldNode(pickup, dropped.GlobalPosition);
			await TestFactories.AwaitPhysicsFrames(runner, 10);
			AssertInt(heard).IsEqual(0);
		}
		finally { SignalBus.Instance.WorldSoundEmitted -= Count; }
	}
	private static LootableItem Found(ItemQuality quality)
	{
		var pickup = Pickup();
		var item = (EquipableItem)ItemFactory.Create(TestFactories.Load<Item>("res://scenes/items/weapons/axe_royal.tres"));
		item.Quality = quality;
		pickup.Item = item; pickup.MagnetRadius = 0; pickup.CollectRadius = 0;
		return pickup;
	}
}