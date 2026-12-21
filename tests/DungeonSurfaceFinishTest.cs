namespace RogueGauntlet.Tests;

using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>Finishes vary shared surfaces without changing source geometry, collision or deliberate metal/gloss.</summary>
[TestSuite, RequireGodotRuntime]
public class DungeonSurfaceFinishTest
{
	[TestCase]
	public void FinishesKeepSharedMeshesAndAuthoredSpecialMaterialsIntact()
	{
		var sourceMaterial = new StandardMaterial3D { Roughness = .85f };
		var metal = new StandardMaterial3D { Metallic = .8f, Roughness = .3f };
		var glass = new StandardMaterial3D { Roughness = .1f };
		var source = new BoxMesh { Material = sourceMaterial };
		var library = new MeshLibrary();
		string[] names = ["floor_planks", "floor_stone", "floor_metal", "floor_glass", "unmatched"];
		for (int id = 0; id < names.Length; id++)
		{
			library.CreateItem(id);
			library.SetItemName(id, names[id]);
			library.SetItemMesh(id, id switch { 2 => new BoxMesh { Material = metal }, 3 => new BoxMesh { Material = glass }, _ => source });
		}
		var transform = new Transform3D(Basis.Identity, new Vector3(1, .2f, 3));
		var shape = new BoxShape3D();
		library.SetItemMeshTransform(0, transform);
		library.SetItemShapes(0, new Godot.Collections.Array { shape, Transform3D.Identity });
		var grid = new GridMap { MeshLibrary = library };
		var world = new Node();
		world.AddChild(grid);
		var finish = new DungeonSurfaceFinish
		{
			GridMaps = [grid],
			Profiles = [
				new SurfaceFinishProfile { ItemPrefixes = ["floor_planks"], Roughness = .64f },
				new SurfaceFinishProfile { ItemPrefixes = ["floor_"], Roughness = .92f }
			]
		};
		world.AddChild(finish);
		TestFactories.AddToSceneTree(world);

		AssertObject(grid.MeshLibrary).IsNotSame(library);
		AssertFloat(((BaseMaterial3D)grid.MeshLibrary.GetItemMesh(0).SurfaceGetMaterial(0)).Roughness).IsEqual(.64f);
		AssertFloat(((BaseMaterial3D)grid.MeshLibrary.GetItemMesh(1).SurfaceGetMaterial(0)).Roughness).IsEqual(.92f);
		AssertFloat(sourceMaterial.Roughness).IsEqual(.85f);
		AssertObject(library.GetItemMesh(0)).IsSame(source);
		AssertThat(grid.MeshLibrary.GetItemMesh(0).GetAabb()).IsEqual(source.GetAabb());
		AssertThat(grid.MeshLibrary.GetItemMeshTransform(0)).IsEqual(transform);
		AssertObject(grid.MeshLibrary.GetItemShapes(0)[0].AsGodotObject()).IsSame(shape);
		AssertObject(grid.MeshLibrary.GetItemMesh(2).SurfaceGetMaterial(0)).IsSame(metal);
		AssertObject(grid.MeshLibrary.GetItemMesh(3).SurfaceGetMaterial(0)).IsSame(glass);
		AssertObject(grid.MeshLibrary.GetItemMesh(4)).IsSame(source);

		// Runtime MeshInstance3D props and staged GridMaps receive the same cached finishes via Apply(Node).
		var propHost = new Node3D();
		var propMesh = new MeshInstance3D { Mesh = source };
		var stagedGrid = new GridMap { MeshLibrary = library };
		propHost.AddChild(propMesh);
		propHost.AddChild(stagedGrid);
		world.AddChild(propHost);
		finish.Apply(propHost);

		AssertObject(propMesh.Mesh).IsNotSame(source);
		AssertFloat(((BaseMaterial3D)propMesh.Mesh.SurfaceGetMaterial(0)).Roughness).IsEqual(.64f);
		AssertObject(stagedGrid.MeshLibrary).IsSame(grid.MeshLibrary);
		AssertFloat(sourceMaterial.Roughness).IsEqual(.85f);
	}

	[TestCase]
	public void ShippedTilesAreDrawnByTheSurfaceShaderAndRememberTheirAuthoredMaterial()
	{
		var floors = TestFactories.Load<MeshLibrary>("res://scenes/levels/dungeon/FloorMeshLibrary.tres");
		var stone = TestFactories.Load<SurfaceFinishProfile>("res://scenes/levels/lighting/surface_finishes/stone.tres");
		int large = floors.FindItemByName("floor_tile_large"), small = floors.FindItemByName("floor_tile_small");
		var authored = floors.GetItemMesh(large).SurfaceGetMaterial(0);
		var grid = new GridMap { MeshLibrary = floors };
		var world = new Node();
		world.AddChild(grid);
		var surfaces = new DungeonSurfaceFinish { GridMaps = [grid], Profiles = [stone], Wetness = .8f };
		world.AddChild(surfaces);
		TestFactories.AddToSceneTree(world);

		var finished = grid.MeshLibrary.GetItemMesh(large).SurfaceGetMaterial(0);
		AssertObject(finished).IsInstanceOf<SurfaceFinishMaterial>();
		// Effects that fade a tile work on a standard material that looks like the one it was authored with.
		var source = (BaseMaterial3D)SurfaceFinishMaterial.SourceOf(finished);
		AssertObject(source.AlbedoTexture).IsSame(((BaseMaterial3D)authored).AlbedoTexture);
		AssertThat(source.AlbedoColor).IsEqual(((BaseMaterial3D)authored).AlbedoColor);
		AssertObject(WallClippedMaterial.PrivateCopy(finished)?.Copy).IsInstanceOf<BaseMaterial3D>();
		AssertObject(floors.GetItemMesh(large).SurfaceGetMaterial(0)).IsSame(authored);
		// Tiles that look alike are drawn by one material.
		AssertObject(grid.MeshLibrary.GetItemMesh(small).SurfaceGetMaterial(0)).IsSame(finished);

		// Squares authored glossy keep their polish; the imported matte, such as their own bedding, has none.
		var checker = grid.MeshLibrary.GetItemMesh(floors.FindItemByName("floor_checker_large_A"));
		AssertObject(checker.SurfaceGetMaterial(0)).IsSame(finished);
		AssertFloat(((ShaderMaterial)finished).GetShaderParameter("polish").AsSingle()).IsEqualApprox(0f, .001f);
		AssertFloat(((ShaderMaterial)checker.SurfaceGetMaterial(1)).GetShaderParameter("polish").AsSingle()).IsGreater(.2f);

		// The realm's wetness reaches tiles already drawn.
		AssertFloat(((ShaderMaterial)finished).GetShaderParameter("wetness").AsSingle()).IsEqual(.8f);
		surfaces.Wetness = 0f;
		AssertFloat(((ShaderMaterial)finished).GetShaderParameter("wetness").AsSingle()).IsEqual(0f);

		// Without surface detail the same tiles draw as plain standard materials, and get their surface back with it.
		surfaces.Detailed = false;
		var plain = grid.MeshLibrary.GetItemMesh(large).SurfaceGetMaterial(0);
		AssertObject(plain).IsInstanceOf<BaseMaterial3D>();
		AssertObject(((BaseMaterial3D)plain).AlbedoTexture).IsSame(((BaseMaterial3D)authored).AlbedoTexture);
		AssertObject(plain).IsNotSame(authored);
		surfaces.Detailed = true;
		AssertObject(grid.MeshLibrary.GetItemMesh(large).SurfaceGetMaterial(0)).IsSame(finished);
	}
}