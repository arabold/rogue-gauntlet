namespace RogueGauntlet.Tests;

using System;
using System.Linq;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>The KayKit dungeon meshes carry the material kinds the game finishes them by: the kind table names the
/// game's own kinds, and no KayKit mesh in the dungeon libraries lost its tags (a re-embedded mesh drops them until
/// <c>assets/tag_kaykit_embedded_meshes.gd</c> runs again).</summary>
[TestSuite, RequireGodotRuntime]
public class KayKitMaterialKindsTest
{
	private const string Atlas = "res://assets/kaykit-dungeon-remastered/dungeon_texture.png";

	[TestCase]
	public void TheKindTableNamesTheGameKinds()
	{
		var table = Json.ParseString(FileAccess.GetFileAsString("res://assets/kaykit_material_kinds.json")).AsGodotDictionary();
		var kinds = table["kinds"].AsGodotDictionary();
		AssertThat(kinds.Count).IsEqual(Enum.GetValues<MaterialKind>().Length);
		foreach (var kind in Enum.GetValues<MaterialKind>())
			AssertThat(kinds[kind.ToString()].AsInt32()).OverrideFailureMessage($"{kind}").IsEqual((int)kind);
	}

	[TestCase]
	public void EveryKayKitLibraryMeshCarriesKnownKinds()
	{
		foreach (var path in new[] {
			"res://scenes/levels/dungeon/FloorMeshLibrary.tres",
			"res://scenes/levels/dungeon/WallsMeshLibrary.tres",
			"res://scenes/levels/dungeon/DecorationMeshLibrary.tres" })
		{
			var library = TestFactories.Load<MeshLibrary>(path);
			foreach (int id in library.GetItemList())
			{
				var mesh = library.GetItemMesh(id);
				for (int surface = 0; surface < (mesh?.GetSurfaceCount() ?? 0); surface++)
				{
					// The KayKit meshes are embedded; the Asset Studio's tiles share the atlas but are files of their own.
					if (!mesh.ResourcePath.StartsWith(path + "::")
						|| (mesh.SurfaceGetMaterial(surface) as BaseMaterial3D)?.AlbedoTexture?.ResourcePath != Atlas)
						continue;
					string name = $"{library.GetItemName(id)} surface {surface}";
					AssertThat(MaterialKindProfile.CarriesKinds(mesh, surface)).OverrideFailureMessage($"{name} has no kinds").IsTrue();
					// Only vertices a face draws: the KayKit meshes carry a few loose ones that no face uses.
					var arrays = mesh.SurfaceGetArrays(surface);
					var uv2 = arrays[(int)Mesh.ArrayType.TexUV2].AsVector2Array();
					var unknown = arrays[(int)Mesh.ArrayType.Index].AsInt32Array().Distinct()
						.Select(vertex => (int)Mathf.Round(uv2[vertex].X * 255)).Distinct()
						.Where(kind => kind <= 0 || !Enum.IsDefined((MaterialKind)kind)).ToArray();
					AssertThat(unknown).OverrideFailureMessage($"{name} carries kinds {string.Join(", ", unknown)}").IsEmpty();
				}
			}
		}
	}
}