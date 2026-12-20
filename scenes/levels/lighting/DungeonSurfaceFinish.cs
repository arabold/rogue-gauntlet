using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Applies authored surface finishes to private mesh-library copies before dungeon generation and to mesh-library
/// visuals emitted at runtime (such as sunken pool props and staged harness rooms). Geometry, tile IDs, collision and
/// source materials stay intact. Tiles a profile's surface shader can draw get it while the world's
/// <see cref="EnvironmentalEffect.SurfaceDetail"/> is on, and the realm's <see cref="Wetness"/>.
/// A mesh surface that carries material kinds (<see cref="MaterialKindProfile.CarriesKinds"/>) is finished by the kind
/// baked into each face, from <see cref="Kinds"/>; its profile then supplies only context: the template's dampness
/// (a wet minimum for pools, drains and slimy walls) and specular. Any other surface is read by guesswork: its profile's
/// swatch table over the atlas, with metal, deliberate gloss and other textures keeping their authored finish.
/// Props built as their own scenes (chests, doors, stairs) join by the same signs as tiles: a mesh node named like a
/// profile's family, carrying kinds or colored from that profile's atlas, is finished when it enters the world.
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
	/// <summary>The look of every material kind, for meshes that carry kinds; unassigned, they keep their own material
	/// with the profile's roughness and specular.</summary>
	[Export] public MaterialKindProfile Kinds { get; set; }

	/// <summary>How wet the world is, from dry (0) to soaked (1); the generator sets its realm's.</summary>
	[Export(PropertyHint.Range, "0,1,0.05")]
	public float Wetness
	{
		get;
		set
		{
			field = value;
			foreach (var finish in _surfaces.Values) (finish.Detailed as SurfaceFinishMaterial)?.SetWetness(value);
		}
	} = .35f;

	/// <summary>
	/// Whether tiles are drawn by their profile's surface shader. Off, they are plain standard materials with the
	/// profile's roughness and specular, the cheapest a dungeon draws. Follows the world's
	/// <see cref="EnvironmentalEffect.SurfaceDetail"/> switch where there is one.
	/// </summary>
	[Export]
	public bool Detailed
	{
		get;
		set
		{
			if (field == value) return;
			field = value;
			// The finished meshes are shared, so every tile and prop drawing one follows at once.
			foreach (var slot in _slots) slot.Mesh.SurfaceSetMaterial(slot.Surface, value ? slot.Finish.Detailed : slot.Finish.Plain);
		}
	} = true;

	/// <summary>A surface's two looks; the same material twice where no surface shader draws it.</summary>
	private readonly record struct Finish(Material Plain, Material Detailed);

	private readonly Dictionary<(Mesh, SurfaceFinishProfile), Mesh> _meshes = [];
	private readonly Dictionary<(BaseMaterial3D, SurfaceFinishProfile, bool ByKind), Finish> _materials = [];
	// Tiles ship one material copy each; those that look alike (color, authored gloss and metal, and whether faces carry
	// kinds) share one finish.
	private readonly Dictionary<(Color, float, float, SurfaceFinishProfile, bool), Finish> _surfaces = [];
	private readonly List<(Mesh Mesh, int Surface, Finish Finish)> _slots = [];
	private WorldLighting _lighting;
	private Node _world;
	private readonly Dictionary<MeshLibrary, MeshLibrary> _libraries = [];
	private readonly Dictionary<Mesh, Mesh> _meshBySource = [];
	private readonly HashSet<Mesh> _finished = [];

	public override void _Ready()
	{
		if (Engine.IsEditorHint()) return;
		_lighting = this.GetAncestorOrNull<ILitWorld>()?.Lighting;
		if (_lighting != null)
		{
			this.SubscribeUntilExit(_lighting, world => world.EffectsChanged += ApplyEffects, world => world.EffectsChanged -= ApplyEffects);
			ApplyEffects();
		}
		// Props also arrive after generation, such as the chest a mimic hides as, and must look like the rest.
		_world = this.GetAncestorOrNull<ILitWorld>() as Node;
		if (_world != null) this.SubscribeUntilExit(GetTree(), tree => tree.NodeAdded += OnNodeAdded, tree => tree.NodeAdded -= OnNodeAdded);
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
		else if (node is MeshInstance3D { Mesh: not null } instance)
		{
			FinishInstance(instance);
		}
		else if (node is MultiMeshInstance3D { Multimesh.Mesh: not null } multi && _meshBySource.TryGetValue(multi.Multimesh.Mesh, out var finishedMulti))
		{
			multi.Multimesh.Mesh = finishedMulti;
		}
		foreach (Node child in node.GetChildren()) ApplyRecursive(child);
	}

	private void ApplyEffects() => Detailed = _lighting.IsEffectEnabled(EnvironmentalEffect.SurfaceDetail);

	private void OnNodeAdded(Node node)
	{
		if (node is MeshInstance3D { Mesh: not null } instance && _world.IsAncestorOf(instance)) FinishInstance(instance);
	}

	/// <summary>
	/// Gives a mesh node its finished mesh: a mesh-library mesh its library's, a scene prop's one by the node's name.
	/// Other meshes are left alone, and so is a prop no surface shader would draw.
	/// </summary>
	private void FinishInstance(MeshInstance3D instance)
	{
		Mesh source = instance.Mesh;
		if (_finished.Contains(source)) return;
		if (!_meshBySource.TryGetValue(source, out var mesh))
		{
			string name = instance.Name;
			var profile = Profiles.FirstOrDefault(profile => profile?.Matches(name) == true);
			if (profile == null || !CanFinish(source, profile)) return;
			mesh = FinishMesh(source, profile);
			_meshBySource.Add(source, mesh);
		}
		instance.Mesh = mesh;
	}

	/// <summary>Whether a surface shader would draw any surface of <paramref name="mesh"/>.</summary>
	private bool CanFinish(Mesh mesh, SurfaceFinishProfile profile)
	{
		for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
		{
			if (mesh.SurfaceGetMaterial(surface) is BaseMaterial3D material
				&& Draws(material, profile, MaterialKindProfile.CarriesKinds(mesh, surface))) return true;
		}
		return false;
	}

	/// <summary>
	/// Whether a surface shader can draw <paramref name="material"/>: one the shaders reproduce, on a profile with a
	/// surface template, and either carrying kinds or on the profile's atlas, whose swatches the profile describes.
	/// </summary>
	private bool Draws(BaseMaterial3D material, SurfaceFinishProfile profile, bool byKind) =>
		profile.Surface?.Shader != null && SurfaceFinishMaterial.Supports(material)
		&& (byKind ? Kinds?.Shader != null : material.AlbedoTexture == profile.Atlas);

	private Finish FinishOf(BaseMaterial3D material, SurfaceFinishProfile profile, bool byKind)
	{
		if (!Draws(material, profile, byKind))
		{
			var only = Plain(material, profile);
			return new Finish(only, only);
		}
		var key = (material.AlbedoColor, material.Roughness, material.Metallic, profile, byKind);
		if (!_surfaces.TryGetValue(key, out var finish))
		{
			var surface = byKind ? SurfaceFinishMaterial.CreateByKind(material, profile, Kinds) : SurfaceFinishMaterial.Create(material, profile);
			surface.SetWetness(Wetness);
			finish = new Finish(Plain(material, profile), surface);
			_surfaces.Add(key, finish);
		}
		return finish;
	}

	private static BaseMaterial3D Plain(BaseMaterial3D material, SurfaceFinishProfile profile)
	{
		var plain = (BaseMaterial3D)material.Duplicate();
		plain.Roughness = profile.Roughness;
		plain.MetallicSpecular = profile.Specular;
		return plain;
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
			var mesh = FinishMesh(source, profile);
			_meshBySource.TryAdd(source, mesh);
			library.SetItemMesh(id, mesh);
		}
		_libraries.Add(sourceLibrary, library);
		_libraries.TryAdd(library, library);
		return library;
	}

	/// <summary>A private copy of <paramref name="source"/> wearing <paramref name="profile"/>'s finishes.</summary>
	private Mesh FinishMesh(Mesh source, SurfaceFinishProfile profile)
	{
		if (_meshes.TryGetValue((source, profile), out var mesh)) return mesh;
		mesh = (Mesh)source.Duplicate();
		for (int surface = 0; surface < source.GetSurfaceCount(); surface++)
		{
			if (source.SurfaceGetMaterial(surface) is not BaseMaterial3D material) continue;
			// Without kinds, metal and gloss can only be guessed from the material, so they keep their authored finish.
			bool byKind = MaterialKindProfile.CarriesKinds(source, surface);
			if (!byKind && (material.Metallic > 0 || material.Roughness < .25f)) continue;
			if (!_materials.TryGetValue((material, profile, byKind), out var finish))
			{
				finish = FinishOf(material, profile, byKind);
				_materials.Add((material, profile, byKind), finish);
			}
			mesh.SurfaceSetMaterial(surface, Detailed ? finish.Detailed : finish.Plain);
			if (finish.Plain != finish.Detailed) _slots.Add((mesh, surface, finish));
		}
		_meshes.Add((source, profile), mesh);
		_finished.Add(mesh);
		return mesh;
	}
}