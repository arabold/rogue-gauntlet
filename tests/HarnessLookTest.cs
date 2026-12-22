namespace RogueGauntlet.Tests;

using Godot;
using GdUnit4;
using System.Linq;
using System.Threading.Tasks;
using static GdUnit4.Assertions;

/// <summary>Harnesses and the menu's backdrop show the ground, walls and air a generated floor has.</summary>
[TestSuite, RequireGodotRuntime]
public class HarnessLookTest
{
	[TestCase("res://scenes/debug/effects/world_effect_harness.tscn")]
	[TestCase("res://scenes/debug/effects/actor_item_effect_preview.tscn")]
	[TestCase("res://scenes/debug/effects/runes/scroll_rune_study.tscn")]
	public async Task WorkbenchesStandOnTheGamesFinishedStone(string scene)
	{
		using var runner = TestFactories.LoadScene(scene);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertFinished(runner.Scene().FindChildren("*", nameof(GridMap), true, false).OfType<SampleFloor>().Single());
	}

	[TestCase]
	public async Task ItemsOnAWorkbenchKeepTheirOwnMaterials()
	{
		using var runner = TestFactories.LoadScene("res://scenes/debug/effects/actor_item_effect_preview.tscn");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		var preview = (ActorItemEffectPreview)runner.Scene();
		preview.SelectSubject("Sword");
		var meshes = Meshes(preview.Stage).Where(mesh => mesh.Mesh != null).ToArray();
		AssertArray(meshes).IsNotEmpty();
		AssertBool(meshes.Any(mesh => mesh.GetActiveMaterial(0) is SurfaceFinishMaterial)).IsFalse();
	}

	[TestCase]
	public async Task TheArenaLooksLikeAFloorAtItsDepth()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var arena = (await TestFactories.SettleCombatHarness(runner)).Arena;
		AssertFinished(arena.Stage.Floor);
		var walls = Meshes(arena.Stage).ToArray();
		AssertArray(walls).IsNotEmpty();
		AssertBool(walls.All(wall => wall.GetActiveMaterial(0) is SurfaceFinishMaterial)).IsTrue();
		AssertInt(arena.Atmosphere.GetChildCount()).IsEqual(arena.Place.Realm.Atmosphere.Effects.Length);

		// A deeper arena takes its own realm's light and damp.
		var mines = arena.Atlas.Realms.Single(realm => realm.Id == "mines");
		arena.Depth = arena.Atlas.FirstDepthOf(mines);
		arena.Dress();
		AssertFloat(arena.Lighting.FillScale).IsEqual(mines.FillScale);
		AssertFloat(arena.SurfaceFinish.Wetness).IsEqual(mines.Wetness);
	}

	[TestCase]
	public async Task TheMenusRoomIsFinishedStoneAndItsHeroIsNot()
	{
		using var runner = TestFactories.LoadScene("res://scenes/menu/stage/menu_stage.tscn");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		var stage = (MenuStage)runner.Scene();
		stage.ShowHero(TestFactories.Load<CharacterClass>("res://scenes/player/classes/class_barbarian.tres"));
		var room = stage.GetChildren().OfType<Room>().Single();
		var floor = room.FindChildren("*", nameof(GridMap), true, false).OfType<GridMap>().First(grid => grid.GetUsedCells().Count > 0);
		AssertObject(floor.MeshLibrary.GetItemMesh(floor.GetCellItem(floor.GetUsedCells()[0])).SurfaceGetMaterial(0))
			.IsInstanceOf<SurfaceFinishMaterial>();
		var hero = Meshes(stage.Hero).Where(mesh => mesh.Mesh?.GetSurfaceCount() > 0).ToArray();
		AssertArray(hero).IsNotEmpty();
		AssertBool(hero.Any(mesh => mesh.GetActiveMaterial(0) is SurfaceFinishMaterial)).IsFalse();
	}

	private static MeshInstance3D[] Meshes(Node root) =>
		[.. root.FindChildren("*", nameof(MeshInstance3D), true, false).OfType<MeshInstance3D>()];

	private static void AssertFinished(SampleFloor floor)
	{
		var tile = floor.MeshLibrary.GetItemMesh(floor.MeshLibrary.FindItemByName(floor.Tile));
		AssertObject(tile.SurfaceGetMaterial(0)).IsInstanceOf<SurfaceFinishMaterial>();
	}
}