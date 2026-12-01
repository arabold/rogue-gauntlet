using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Applies authored surface finishes to private mesh-library copies before dungeon generation and to mesh-library
/// visuals emitted at runtime (such as sunken pool props and staged harness rooms). Geometry, tile IDs, collision and
/// source materials stay intact; metal, deliberate gloss and custom shaders retain their authored finish.
/// A tool script only because the tool <see cref="MapGenerator"/> exports it; it finishes nothing in the editor, so
/// the edited scene keeps its authored mesh libraries.
/// </summary>
[Tool]
[GlobalClass]
public partial class DungeonSurfaceFinish : Node
{
	[Export] public GridMap[] GridMaps { get; set; } = [];
	/// <summary>Optional mesh libraries to index for <see cref="Apply"/> when no static GridMap references them.</summary>
	[Export] public MeshLibrary[] Libraries { get; set; } = [];
	/// <summary>The first matching profile wins, so specific finishes precede the stone baseline.</summary>
	[Export] public SurfaceFinishProfile[] Profiles { get; set; } = [];

	private readonly Dictionary<(Mesh, SurfaceFinishProfile), Mesh> _meshes = [];
	private readonly Dictionary<(BaseMaterial3D, SurfaceFinishProfile), BaseMaterial3D> _materials = [];
	private readonly Dictionary<MeshLibrary, MeshLibrary> _libraries = [];
	private readonly Dictionary<Mesh, Mesh> _meshBySource = [];

	public override void _Ready()
	{
		if (Engine.IsEditorHint()) return;
		foreach (var grid in GridMaps)
		{
			if (grid?.MeshLibrary == null)
			{
				GD.PushError($"{Name}: assign each GridMap and its mesh library.");
				continue;
			}
			grid.MeshLibrary = FinishLibrary(grid.MeshLibrary);
		}
		foreach (var library in Libraries)
		{
			if (library != null) FinishLibrary(library);
		}
	}

	/// <summary>
	/// Swaps every <see cref="GridMap"/> library and mesh-library <see cref="MeshInstance3D"/> under
	/// <paramref name="root"/> to its cached finished copy so runtime props match GridMap surfaces.
	/// </summary>
	public void Apply(Node root)
	{
		if (root == null) return;
		ApplyRecursive(root);
	}

	private void ApplyRecursive(Node node)
	{
		if (node is GridMap { MeshLibrary: not null } grid)
		{
			grid.MeshLibrary = FinishLibrary(grid.MeshLibrary);
		}
		else if (node is MeshInstance3D { Mesh: not null } instance && _meshBySource.TryGetValue(instance.Mesh, out var finished))
		{
			instance.Mesh = finished;
		}
		else if (node is MultiMeshInstance3D { Multimesh.Mesh: not null } multi && _meshBySource.TryGetValue(multi.Multimesh.Mesh, out var finishedMulti))
		{
			multi.Multimesh.Mesh = finishedMulti;
		}
		foreach (Node child in node.GetChildren()) ApplyRecursive(child);
	}

	private MeshLibrary FinishLibrary(MeshLibrary sourceLibrary)
	{
		if (_libraries.TryGetValue(sourceLibrary, out var cached)) return cached;
		var library = (MeshLibrary)sourceLibrary.Duplicate();
		foreach (int id in library.GetItemList())
		{
			var profile = Profiles.FirstOrDefault(profile => profile?.Matches(library.GetItemName(id)) == true);
			var source = library.GetItemMesh(id);
			if (profile == null || source == null) continue;
			if (!_meshes.TryGetValue((source, profile), out var mesh))
			{
				mesh = (Mesh)source.Duplicate();
				for (int surface = 0; surface < source.GetSurfaceCount(); surface++)
				{
					if (source.SurfaceGetMaterial(surface) is not BaseMaterial3D material
						|| material.Metallic > 0 || material.Roughness < .25f) continue;
					if (!_materials.TryGetValue((material, profile), out var finish))
					{
						finish = (BaseMaterial3D)material.Duplicate();
						finish.Roughness = profile.Roughness;
						finish.MetallicSpecular = profile.Specular;
						_materials.Add((material, profile), finish);
					}
					mesh.SurfaceSetMaterial(surface, finish);
				}
				_meshes.Add((source, profile), mesh);
			}
			_meshBySource.TryAdd(source, mesh);
			library.SetItemMesh(id, mesh);
		}
		_libraries.Add(sourceLibrary, library);
		_libraries.TryAdd(library, library);
		return library;
	}
}