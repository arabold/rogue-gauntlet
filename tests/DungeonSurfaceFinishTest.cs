namespace RogueGauntlet.Tests;

using Godot;
using GdUnit4;
using System.Collections.Generic;
using System.Linq;
using static GdUnit4.Assertions;

/// <summary>
/// The environment is finished by the material kinds baked into its meshes: a tagged surface draws by kind, an untagged
/// one stays as authored, nothing is copied, and the tiles are as authored again once no finished world is left.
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
		Material Drawn(int id) => library.GetItemMesh(id).SurfaceGetMaterial(0);

		// A surface carrying kinds is drawn by kind, whatever the item is called and whatever its texture, metal or
		// gloss, where it is: the library and its meshes are the ones authored.
		AssertObject(grid.MeshLibrary).IsSame(library);
		AssertObject(library.GetItemMesh(0)).IsSame(tagged);
		AssertObject(Drawn(0)).IsInstanceOf<SurfaceFinishMaterial>();
		AssertObject(((ShaderMaterial)Drawn(0)).Shader).IsSame(kinds.Surface.Shader);
		AssertObject(SurfaceFinishMaterial.SourceOf(Drawn(2))).IsSame(gilded);
		// A face of no kind keeps its source's own roughness and metal.
		var noKind = ((ShaderMaterial)Drawn(2)).GetShaderParameter("kinds").AsVector4Array()[(int)MaterialKind.None];
		AssertThat(noKind).IsEqual(new Vector4(0, .2f, .6f, 0));
		// Untagged meshes, and materials the surface shader cannot draw, stay exactly as authored.
		AssertObject(Drawn(1)).IsSame(stone);
		AssertObject(Drawn(3)).IsSame(glass);
		// Tile placement and collision are untouched.
		AssertThat(library.GetItemMeshTransform(0)).IsEqual(transform);
		AssertObject(library.GetItemShapes(0)[0].AsGodotObject()).IsSame(shape);

		// Props entering the world share the tiles' finishes, each on its own node, so their meshes stay as authored
		// for whatever else draws them: actors keep theirs, except a prop they carry (a mimic's chest), and so does
		// an item lying in the world, which is a prop only to the pointer.
		ArrayMesh gildedProp = Triangle(gilded, MaterialKind.Gold), stoneProp = Triangle(stone, MaterialKind.Stone);
		var room = new Node3D();
		var prop = new MeshInstance3D { Mesh = gildedProp };
		var plainProp = new MeshInstance3D { Mesh = Triangle(stone, null) };
		var lateProp = new MeshInstance3D();
		var actor = new CharacterBody3D();
		var actorMesh = new MeshInstance3D { Mesh = stoneProp };
		var disguise = new Node3D();
		disguise.AddToGroup("prop");
		var disguiseMesh = new MeshInstance3D { Mesh = stoneProp };
		var skeleton = new Skeleton3D();
		var skinned = new MeshInstance3D { Mesh = stoneProp };
		var item = new CharacterBody3D();
		item.AddToGroup("prop");
		var itemMesh = new MeshInstance3D { Mesh = stoneProp };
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
		AssertObject(prop.GetActiveMaterial(0)).IsSame(Drawn(2));
		AssertObject(gildedProp.SurfaceGetMaterial(0)).IsSame(gilded);
		AssertObject(plainProp.GetActiveMaterial(0)).IsSame(stone);
		AssertObject(actorMesh.GetActiveMaterial(0)).IsSame(stone);
		AssertObject(skinned.GetActiveMaterial(0)).IsSame(stone);
		AssertObject(itemMesh.GetActiveMaterial(0)).IsSame(stone);
		AssertObject(disguiseMesh.GetActiveMaterial(0)).IsSame(Drawn(0));
		// A mesh given to a node already in the world waits for the generator's pass over the floor, which changes
		// nothing else.
		lateProp.Mesh = stoneProp;
		surfaces.Apply(room);
		AssertObject(lateProp.GetActiveMaterial(0)).IsSame(Drawn(0));
		AssertObject(actorMesh.GetActiveMaterial(0)).IsSame(stone);
		AssertObject(itemMesh.GetActiveMaterial(0)).IsSame(stone);

		// The realm's wetness reaches surfaces already drawn.
		surfaces.Wetness = .1f;
		AssertFloat(((ShaderMaterial)Drawn(0)).GetShaderParameter("wetness").AsSingle()).IsEqual(.1f);

		// Without surface detail every finished surface draws plain, tiles and props alike, and gets its surface and
		// its wetness back with it.
		surfaces.Detailed = false;
		AssertObject(((ShaderMaterial)Drawn(0)).Shader).IsSame(kinds.PlainSurface);
		AssertObject(((ShaderMaterial)prop.GetActiveMaterial(0)).Shader).IsSame(kinds.PlainSurface);
		AssertObject(Drawn(3)).IsSame(glass);
		surfaces.Detailed = true;
		AssertObject(((ShaderMaterial)Drawn(0)).Shader).IsSame(kinds.Surface.Shader);
		AssertFloat(((ShaderMaterial)Drawn(0)).GetShaderParameter("wetness").AsSingle()).IsEqual(.1f);

		// A second world drawing the same tiles shares their finish, and the tiles are as authored again once the
		// last finished world has left.
		var other = new World();
		other.AddChild(new DungeonSurfaceFinish { Libraries = [library], Kinds = kinds });
		TestFactories.AddToSceneTree(other);
		world.GetParent().RemoveChild(world);
		AssertObject(Drawn(0)).IsInstanceOf<SurfaceFinishMaterial>();
		other.GetParent().RemoveChild(other);
		AssertObject(Drawn(0)).IsSame(stone);
		AssertObject(Drawn(2)).IsSame(gilded);
	}

	/// <summary>
	/// A prop goes with the wall it hangs on or stays with the floor as a whole, though its parts enter the world one by
	/// one: a cage that hangs low goes, a bunk's upper bed and candles standing on an altar stay.
	/// </summary>
	[TestCase("props/traps/launchers/gargoyle_launcher", 0f, true)]
	[TestCase("levels/rooms/props/prison/hanging_cage", 0f, true)]
	[TestCase("levels/rooms/props/furniture/bunk_bed", 0f, false)]
	[TestCase("levels/rooms/props/tableware/candle_cluster", 1.3f, false)]
	public void APropIsCutWithItsWallAsAWhole(string path, float height, bool mounted)
	{
		var kinds = TestFactories.Load<MaterialKindProfile>(KindsPath);
		var definition = TestFactories.Load<Prop>($"res://scenes/{path}.tres");
		var world = new World();
		world.AddChild(new DungeonSurfaceFinish { Kinds = kinds });
		TestFactories.AddToSceneTree(world);
		var prop = RoomBlueprint.CreateNode(new(definition, 0, new Transform3D(Basis.Identity, Vector3.Up * height), default));
		world.AddChild(prop);

		var expected = SurfaceShaderBuilds.Get(kinds.Surface.Shader, mounted ? SurfaceCut.Mounted : SurfaceCut.None);
		// Every surface that carries kinds, so a part left unfinished counts as well.
		Shader[] drawn = [.. prop.FindChildren("*", nameof(MeshInstance3D), true, false).OfType<MeshInstance3D>().Where(part => part.Mesh != null)
			.SelectMany(part => Enumerable.Range(0, part.Mesh.GetSurfaceCount()).Where(surface => MaterialKindProfile.CarriesKinds(part.Mesh, surface))
				.Select(surface => (part.GetSurfaceOverrideMaterial(surface) as SurfaceFinishMaterial)?.Shader))];
		AssertArray(drawn).IsNotEmpty();
		AssertBool(drawn.All(shader => shader == expected)).OverrideFailureMessage("A part is unfinished or goes another way than its prop").IsTrue();
	}

	[TestCase]
	public void ShippedTilesDrawByKindInTheirOwnColors()
	{
		var floors = TestFactories.Load<MeshLibrary>("res://scenes/levels/dungeon/FloorMeshLibrary.tres");
		var walls = TestFactories.Load<MeshLibrary>("res://scenes/levels/dungeon/WallsMeshLibrary.tres");
		var kinds = TestFactories.Load<MaterialKindProfile>(KindsPath);
		int large = floors.FindItemByName("floor_tile_large"), small = floors.FindItemByName("floor_tile_small");
		// What every surface is authored with, read before the tiles wear their finish.
		var authored = new List<(MeshLibrary Library, int Id, int Surface, BaseMaterial3D Material)>();
		foreach (var library in new[] { floors, walls })
		{
			foreach (int id in library.GetItemList())
			{
				var mesh = library.GetItemMesh(id);
				for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
				{
					if (mesh.SurfaceGetMaterial(surface) is BaseMaterial3D material) authored.Add((library, id, surface, material));
				}
			}
		}
		Material Drawn(MeshLibrary library, int id, int surface) => library.GetItemMesh(id).SurfaceGetMaterial(surface);
		GridMap floorGrid = new() { MeshLibrary = floors }, wallGrid = new() { MeshLibrary = walls };
		var world = new Node();
		world.AddChild(floorGrid);
		world.AddChild(wallGrid);
		world.AddChild(new DungeonSurfaceFinish { GridMaps = [floorGrid, wallGrid], Kinds = kinds });
		TestFactories.AddToSceneTree(world);

		var finished = Drawn(floors, large, 0);
		AssertObject(finished).IsInstanceOf<SurfaceFinishMaterial>();
		// Effects that fade a tile work on a standard material that looks like the one it was authored with.
		var source = (BaseMaterial3D)SurfaceFinishMaterial.SourceOf(finished);
		AssertObject(source.AlbedoTexture).IsSame(authored.First(tile => tile.Library == floors && tile.Id == large).Material.AlbedoTexture);
		AssertObject(WallClippedMaterial.PrivateCopy(finished)?.Copy).IsInstanceOf<BaseMaterial3D>();
		// Tiles that look alike are drawn by one material.
		AssertObject(Drawn(floors, small, 0)).IsSame(finished);

		// Every tile keeps its own colors: alike-looking materials on different textures (the crypt walls' bones on the
		// skeleton sheet) are never merged into one.
		foreach (var (library, id, surface, own) in authored)
		{
			if (Drawn(library, id, surface) is not SurfaceFinishMaterial tile) continue;
			AssertObject(tile.GetShaderParameter("albedo_texture").AsGodotObject())
				.OverrideFailureMessage($"{library.GetItemName(id)} surface {surface} draws another texture")
				.IsSame(own.AlbedoTexture);
		}

		// The shipped libraries are as authored again once the world has left.
		world.GetParent().RemoveChild(world);
		var kept = authored.Where(tile => Drawn(tile.Library, tile.Id, tile.Surface) != tile.Material)
			.Select(tile => tile.Library.GetItemName(tile.Id));
		AssertString(string.Join(", ", kept)).IsEmpty();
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