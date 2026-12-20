namespace RogueGauntlet.Tests;

using System;
using System.Linq;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>The KayKit dungeon meshes carry the material kinds the game finishes them by: the kind table names the
/// game's own kinds, no KayKit mesh in the dungeon libraries lost its tags (a re-embedded mesh drops them), and every
/// imported environment model is stamped with the current table, so a checkout that pulls a table change re-imports
/// it. <c>assets/tag_kaykit_embedded_meshes.gd</c> restores both.</summary>
[TestSuite, RequireGodotRuntime]
public class KayKitMaterialKindsTest
{
	private const string Atlas = "res://assets/kaykit-dungeon-remastered/dungeon_texture.png";
	private const string Table = "res://assets/kaykit_material_kinds.json";

	[TestCase]
	public void TheKindTableNamesTheGameKinds()
	{
		var table = Json.ParseString(FileAccess.GetFileAsString(Table)).AsGodotDictionary();
		var kinds = table["kinds"].AsGodotDictionary();
		AssertThat(kinds.Count).IsEqual(Enum.GetValues<MaterialKind>().Length);
		foreach (var kind in Enum.GetValues<MaterialKind>())
			AssertThat(kinds[kind.ToString()].AsInt32()).OverrideFailureMessage($"{kind}").IsEqual((int)kind);
	}

	[TestCase]
	public void EveryEnvironmentImportIsStampedWithTheCurrentTable()
	{
		// The digest `kaykit_material_kinds.gd` takes: the table's content, whatever its formatting.
		string stamp = $"\"kaykit_kinds\": \"{Json.Stringify(Json.ParseString(FileAccess.GetFileAsString(Table)), "", true).Md5Text()}\"";
		int stamped = 0;
		foreach (string folder in new[] {
			"res://assets/kaykit-dungeon-remastered/", "res://assets/kaykit-dungeon-legacy/", "res://assets/kaykit-skeletons/" })
		{
			foreach (string file in DirAccess.GetFilesAt(folder).Where(file => file.EndsWith(".import")))
			{
				string text = FileAccess.GetFileAsString(folder + file);
				if (!text.Contains("res://assets/kaykit_environment_import.gd")) continue;
				AssertThat(text.Contains(stamp)).OverrideFailureMessage($"{file} is not stamped with the current kind table").IsTrue();
				stamped++;
			}
		}
		AssertThat(stamped).IsGreater(0);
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