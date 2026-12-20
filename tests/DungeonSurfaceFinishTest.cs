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
		var kinds = TestFactories.Load<MaterialKindProfile>("res://scenes/levels/lighting/surface_finishes/material_kinds.tres");
		int large = floors.FindItemByName("floor_tile_large"), small = floors.FindItemByName("floor_tile_small");
		var authored = floors.GetItemMesh(large).SurfaceGetMaterial(0);
		var grid = new GridMap { MeshLibrary = floors };
		var world = new Node();
		world.AddChild(grid);
		var surfaces = new DungeonSurfaceFinish { GridMaps = [grid], Profiles = [stone], Kinds = kinds, Wetness = .8f };
		world.AddChild(surfaces);
		TestFactories.AddToSceneTree(world);

		// The KayKit tiles carry their faces' kinds and are drawn by the kind shader.
		var finished = grid.MeshLibrary.GetItemMesh(large).SurfaceGetMaterial(0);
		AssertObject(finished).IsInstanceOf<SurfaceFinishMaterial>();
		AssertObject(((ShaderMaterial)finished).Shader).IsSame(kinds.Shader);
		// Effects that fade a tile work on a standard material that looks like the one it was authored with.
		var source = (BaseMaterial3D)SurfaceFinishMaterial.SourceOf(finished);
		AssertObject(source.AlbedoTexture).IsSame(((BaseMaterial3D)authored).AlbedoTexture);
		AssertThat(source.AlbedoColor).IsEqual(((BaseMaterial3D)authored).AlbedoColor);
		AssertObject(WallClippedMaterial.PrivateCopy(finished)?.Copy).IsInstanceOf<BaseMaterial3D>();
		AssertObject(floors.GetItemMesh(large).SurfaceGetMaterial(0)).IsSame(authored);
		// Tiles that look alike are drawn by one material.
		AssertObject(grid.MeshLibrary.GetItemMesh(small).SurfaceGetMaterial(0)).IsSame(finished);

		// The imported matte has no polish.
		AssertFloat(((ShaderMaterial)finished).GetShaderParameter("polish").AsSingle()).IsEqualApprox(0f, .001f);
		// Studio tiles carry their kinds, so their polished squares and their bedding alike are drawn by kind.
		var checker = grid.MeshLibrary.GetItemMesh(floors.FindItemByName("floor_checker_large_A"));
		for (int surface = 0; surface < checker.GetSurfaceCount(); surface++)
			AssertObject(((ShaderMaterial)checker.SurfaceGetMaterial(surface)).Shader).IsSame(kinds.Shader);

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

	[TestCase]
	public void MeshesCarryingKindsAreFinishedByKindAndOthersAsBefore()
	{
		var atlas = TestFactories.Load<Texture2D>("res://assets/kaykit-dungeon-remastered/dungeon_texture.png");
		var template = TestFactories.Load<ShaderMaterial>("res://scenes/levels/lighting/surface_finishes/dungeon_surface.tres");
		var kinds = TestFactories.Load<MaterialKindProfile>("res://scenes/levels/lighting/surface_finishes/material_kinds.tres");
		var stone = new StandardMaterial3D { AlbedoTexture = atlas, Roughness = .85f };
		// Metal and gloss that the swatch guesswork leaves alone, on a texture of its own.
		var gilded = new StandardMaterial3D { AlbedoTexture = new GradientTexture2D(), Roughness = .2f, Metallic = .6f };
		ArrayMesh tagged = Triangle(stone, MaterialKind.Stone), untagged = Triangle(stone, null);
		ArrayMesh taggedGilded = Triangle(gilded, MaterialKind.Gold), untaggedGilded = Triangle(gilded, null);
		var library = new MeshLibrary();
		ArrayMesh[] meshes = [tagged, untagged, taggedGilded, untaggedGilded];
		for (int id = 0; id < meshes.Length; id++)
		{
			library.CreateItem(id);
			library.SetItemName(id, $"floor_{id}");
			library.SetItemMesh(id, meshes[id]);
		}
		var grid = new GridMap { MeshLibrary = library };
		var world = new Node();
		world.AddChild(grid);
		var profile = new SurfaceFinishProfile { ItemPrefixes = ["floor_"], Surface = template, Atlas = atlas };
		var surfaces = new DungeonSurfaceFinish { GridMaps = [grid], Profiles = [profile], Kinds = kinds, Wetness = .8f };
		world.AddChild(surfaces);
		TestFactories.AddToSceneTree(world);
		Material Drawn(int id) => grid.MeshLibrary.GetItemMesh(id).SurfaceGetMaterial(0);

		// Faces that carry kinds are drawn by the kind shader, whatever their texture, metal or gloss.
		AssertObject(Drawn(0)).IsInstanceOf<SurfaceFinishMaterial>();
		AssertObject(((ShaderMaterial)Drawn(0)).Shader).IsSame(kinds.Shader);
		AssertObject(((ShaderMaterial)Drawn(2)).Shader).IsSame(kinds.Shader);
		AssertObject(SurfaceFinishMaterial.SourceOf(Drawn(2))).IsSame(gilded);
		// A face of no kind keeps its source's own roughness and metal.
		var noKind = ((ShaderMaterial)Drawn(2)).GetShaderParameter("kinds").AsVector4Array()[(int)MaterialKind.None];
		AssertThat(noKind).IsEqual(new Vector4(0, .2f, .6f, 0));
		// Meshes without kinds are finished exactly as before: by the swatch shader, and metal keeps its own material.
		AssertObject(((ShaderMaterial)Drawn(1)).Shader).IsSame(template.Shader);
		AssertObject(Drawn(3)).IsSame(gilded);

		// The realm's wetness reaches both paths.
		surfaces.Wetness = .1f;
		AssertFloat(((ShaderMaterial)Drawn(0)).GetShaderParameter("wetness").AsSingle()).IsEqual(.1f);
		AssertFloat(((ShaderMaterial)Drawn(1)).GetShaderParameter("wetness").AsSingle()).IsEqual(.1f);

		// Props join by kind as tiles do, off the profile's atlas too.
		var prop = new MeshInstance3D { Name = "floor_prop", Mesh = taggedGilded };
		world.AddChild(prop);
		surfaces.Apply(prop);
		AssertObject(prop.Mesh.SurfaceGetMaterial(0)).IsSame(Drawn(2));

		// Without surface detail both paths draw plain standard materials, and get their surfaces back with it.
		var detailed = new[] { Drawn(0), Drawn(1), Drawn(2) };
		surfaces.Detailed = false;
		for (int id = 0; id < 3; id++) AssertObject(Drawn(id)).IsInstanceOf<StandardMaterial3D>();
		AssertObject(prop.Mesh.SurfaceGetMaterial(0)).IsInstanceOf<StandardMaterial3D>();
		surfaces.Detailed = true;
		for (int id = 0; id < 3; id++) AssertObject(Drawn(id)).IsSame(detailed[id]);
	}

	/// <summary>One triangle drawn with <paramref name="material"/>, carrying <paramref name="kind"/> in UV2 when given.</summary>
	private static ArrayMesh Triangle(Material material, MaterialKind? kind)
	{
		var arrays = new Godot.Collections.Array();
		arrays.Resize((int)Mesh.ArrayType.Max);
		arrays[(int)Mesh.ArrayType.Vertex] = new Vector3[] { new(0, 0, 0), new(1, 0, 0), new(0, 0, 1) };
		arrays[(int)Mesh.ArrayType.Normal] = new Vector3[] { Vector3.Up, Vector3.Up, Vector3.Up };
		arrays[(int)Mesh.ArrayType.TexUV] = new Vector2[] { new(.1f, .1f), new(.11f, .1f), new(.1f, .11f) };
		if (kind is { } carried)
		{
			var uv2 = new Vector2(MaterialKindProfile.Carrier(carried), 0);
			arrays[(int)Mesh.ArrayType.TexUV2] = new Vector2[] { uv2, uv2, uv2 };
		}
		var mesh = new ArrayMesh();
		mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
		mesh.SurfaceSetMaterial(0, material);
		return mesh;
	}
}