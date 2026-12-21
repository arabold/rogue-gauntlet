namespace RogueGauntlet.Tests;

using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The environment is finished by the material kinds baked into its meshes: a tagged surface draws by kind, an untagged
/// one stays as authored, and sources, geometry and collision are never touched.
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class DungeonSurfaceFinishTest
{
	private const string KindsPath = "res://scenes/levels/lighting/surface_finishes/material_kinds.tres";

	/// <summary>A world of its own, so what enters it later is finished on the way in.</summary>
	private partial class World : Node, ILitWorld
	{
		public WorldLighting Lighting => null;
	}

	[TestCase]
	public void TaggedSurfacesDrawByKindAndEverythingElseStaysAsAuthored()
	{
		var kinds = TestFactories.Load<MaterialKindProfile>(KindsPath);
		var stone = new StandardMaterial3D { AlbedoTexture = new GradientTexture2D(), Roughness = .85f };
		var gilded = new StandardMaterial3D { AlbedoTexture = new GradientTexture2D(), Roughness = .2f, Metallic = .6f };
		var glass = new StandardMaterial3D { Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
		ArrayMesh tagged = Triangle(stone, MaterialKind.Stone), untagged = Triangle(stone, null);
		ArrayMesh taggedGilded = Triangle(gilded, MaterialKind.Gold), taggedGlass = Triangle(glass, MaterialKind.Glass);
		var library = new MeshLibrary();
		ArrayMesh[] meshes = [tagged, untagged, taggedGilded, taggedGlass];
		for (int id = 0; id < meshes.Length; id++)
		{
			library.CreateItem(id);
			library.SetItemName(id, $"any_name_{id}");
			library.SetItemMesh(id, meshes[id]);
		}
		var transform = new Transform3D(Basis.Identity, new Vector3(1, .2f, 3));
		var shape = new BoxShape3D();
		library.SetItemMeshTransform(0, transform);
		library.SetItemShapes(0, new Godot.Collections.Array { shape, Transform3D.Identity });
		var grid = new GridMap { MeshLibrary = library };
		var world = new World();
		world.AddChild(grid);
		var surfaces = new DungeonSurfaceFinish { GridMaps = [grid], Kinds = kinds, Wetness = .8f };
		world.AddChild(surfaces);
		TestFactories.AddToSceneTree(world);
		Material Drawn(int id) => grid.MeshLibrary.GetItemMesh(id).SurfaceGetMaterial(0);

		// A surface carrying kinds is drawn by kind, whatever the item is called and whatever its texture, metal or gloss.
		AssertObject(grid.MeshLibrary).IsNotSame(library);
		AssertObject(Drawn(0)).IsInstanceOf<SurfaceFinishMaterial>();
		AssertObject(((ShaderMaterial)Drawn(0)).Shader).IsSame(kinds.Surface.Shader);
		AssertObject(SurfaceFinishMaterial.SourceOf(Drawn(2))).IsSame(gilded);
		// A face of no kind keeps its source's own roughness and metal.
		var noKind = ((ShaderMaterial)Drawn(2)).GetShaderParameter("kinds").AsVector4Array()[(int)MaterialKind.None];
		AssertThat(noKind).IsEqual(new Vector4(0, .2f, .6f, 0));
		// Untagged meshes, and materials the surface shader cannot draw, stay exactly as authored.
		AssertObject(grid.MeshLibrary.GetItemMesh(1)).IsSame(untagged);
		AssertObject(Drawn(3)).IsSame(glass);
		// Sources, geometry and collision are untouched.
		AssertObject(tagged.SurfaceGetMaterial(0)).IsSame(stone);
		AssertObject(library.GetItemMesh(0)).IsSame(tagged);
		AssertThat(grid.MeshLibrary.GetItemMesh(0).GetAabb()).IsEqual(tagged.GetAabb());
		AssertThat(grid.MeshLibrary.GetItemMeshTransform(0)).IsEqual(transform);
		AssertObject(grid.MeshLibrary.GetItemShapes(0)[0].AsGodotObject()).IsSame(shape);

		// Props entering the world share the tiles' finishes; actors keep theirs, except a prop they carry (a mimic's
		// chest), and so does an item lying in the world, which is a prop only to the pointer.
		var room = new Node3D();
		var prop = new MeshInstance3D { Mesh = taggedGilded };
		var plainProp = new MeshInstance3D { Mesh = untagged };
		var lateProp = new MeshInstance3D();
		var actor = new CharacterBody3D();
		var actorMesh = new MeshInstance3D { Mesh = tagged };
		var disguise = new Node3D();
		disguise.AddToGroup("prop");
		var disguiseMesh = new MeshInstance3D { Mesh = tagged };
		var skeleton = new Skeleton3D();
		var skinned = new MeshInstance3D { Mesh = tagged };
		var item = new CharacterBody3D();
		item.AddToGroup("prop");
		var itemMesh = new MeshInstance3D { Mesh = tagged };
		room.AddChild(prop);
		room.AddChild(plainProp);
		room.AddChild(lateProp);
		room.AddChild(actor);
		actor.AddChild(actorMesh);
		actor.AddChild(disguise);
		disguise.AddChild(disguiseMesh);
		room.AddChild(skeleton);
		skeleton.AddChild(skinned);
		room.AddChild(item);
		item.AddChild(itemMesh);
		world.AddChild(room);
		AssertObject(prop.Mesh.SurfaceGetMaterial(0)).IsSame(Drawn(2));
		AssertObject(plainProp.Mesh).IsSame(untagged);
		AssertObject(actorMesh.Mesh).IsSame(tagged);
		AssertObject(skinned.Mesh).IsSame(tagged);
		AssertObject(itemMesh.Mesh).IsSame(tagged);
		AssertObject(disguiseMesh.Mesh.SurfaceGetMaterial(0)).IsSame(Drawn(0));
		// A mesh given to a node already in the world waits for the generator's pass over the floor, which changes
		// nothing else.
		lateProp.Mesh = tagged;
		surfaces.Apply(room);
		AssertObject(lateProp.Mesh.SurfaceGetMaterial(0)).IsSame(Drawn(0));
		AssertObject(actorMesh.Mesh).IsSame(tagged);
		AssertObject(itemMesh.Mesh).IsSame(tagged);

		// The realm's wetness reaches surfaces already drawn.
		surfaces.Wetness = .1f;
		AssertFloat(((ShaderMaterial)Drawn(0)).GetShaderParameter("wetness").AsSingle()).IsEqual(.1f);

		// Without surface detail every finished surface draws plain, and gets its surface back with it.
		var detailed = new[] { Drawn(0), Drawn(2) };
		surfaces.Detailed = false;
		AssertObject(Drawn(0)).IsInstanceOf<StandardMaterial3D>();
		AssertObject(Drawn(2)).IsInstanceOf<StandardMaterial3D>();
		AssertObject(prop.Mesh.SurfaceGetMaterial(0)).IsInstanceOf<StandardMaterial3D>();
		AssertObject(Drawn(3)).IsSame(glass);
		surfaces.Detailed = true;
		AssertObject(Drawn(0)).IsSame(detailed[0]);
		AssertObject(Drawn(2)).IsSame(detailed[1]);
	}

	[TestCase]
	public void ShippedTilesDrawByKindInTheirOwnColors()
	{
		var floors = TestFactories.Load<MeshLibrary>("res://scenes/levels/dungeon/FloorMeshLibrary.tres");
		var walls = TestFactories.Load<MeshLibrary>("res://scenes/levels/dungeon/WallsMeshLibrary.tres");
		var kinds = TestFactories.Load<MaterialKindProfile>(KindsPath);
		int large = floors.FindItemByName("floor_tile_large"), small = floors.FindItemByName("floor_tile_small");
		var authored = (BaseMaterial3D)floors.GetItemMesh(large).SurfaceGetMaterial(0);
		GridMap floorGrid = new() { MeshLibrary = floors }, wallGrid = new() { MeshLibrary = walls };
		var world = new Node();
		world.AddChild(floorGrid);
		world.AddChild(wallGrid);
		world.AddChild(new DungeonSurfaceFinish { GridMaps = [floorGrid, wallGrid], Kinds = kinds });
		TestFactories.AddToSceneTree(world);

		var finished = floorGrid.MeshLibrary.GetItemMesh(large).SurfaceGetMaterial(0);
		AssertObject(finished).IsInstanceOf<SurfaceFinishMaterial>();
		// Effects that fade a tile work on a standard material that looks like the one it was authored with.
		var source = (BaseMaterial3D)SurfaceFinishMaterial.SourceOf(finished);
		AssertObject(source.AlbedoTexture).IsSame(authored.AlbedoTexture);
		AssertObject(WallClippedMaterial.PrivateCopy(finished)?.Copy).IsInstanceOf<BaseMaterial3D>();
		AssertObject(floors.GetItemMesh(large).SurfaceGetMaterial(0)).IsSame(authored);
		// Tiles that look alike are drawn by one material.
		AssertObject(floorGrid.MeshLibrary.GetItemMesh(small).SurfaceGetMaterial(0)).IsSame(finished);

		// Every tile keeps its own colors: alike-looking materials on different textures (the crypt walls' bones on the
		// skeleton sheet) are never merged into one.
		foreach (var (sourceLibrary, grid) in new[] { (floors, floorGrid), (walls, wallGrid) })
		{
			foreach (int id in sourceLibrary.GetItemList())
			{
				Mesh authoredMesh = sourceLibrary.GetItemMesh(id), drawn = grid.MeshLibrary.GetItemMesh(id);
				for (int surface = 0; surface < authoredMesh.GetSurfaceCount(); surface++)
				{
					if (drawn.SurfaceGetMaterial(surface) is not SurfaceFinishMaterial tile) continue;
					var own = (BaseMaterial3D)authoredMesh.SurfaceGetMaterial(surface);
					AssertObject(tile.GetShaderParameter("albedo_texture").AsGodotObject())
						.OverrideFailureMessage($"{sourceLibrary.GetItemName(id)} surface {surface} draws another texture")
						.IsSame(own.AlbedoTexture);
				}
			}
		}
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
			var uv2 = new Vector2((int)carried / 255f, 0);
			arrays[(int)Mesh.ArrayType.TexUV2] = new Vector2[] { uv2, uv2, uv2 };
		}
		var mesh = new ArrayMesh();
		mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
		mesh.SurfaceSetMaterial(0, material);
		return mesh;
	}
}