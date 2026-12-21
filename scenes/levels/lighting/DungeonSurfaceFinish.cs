using Godot;
using System.Collections.Generic;

/// <summary>
/// Finishes the dungeon's environment by the material kinds baked into its meshes (<see cref="MaterialKindProfile"/>):
/// private mesh-library copies before generation, and environment props as they enter the world. Geometry, tile IDs,
/// collision and source materials stay intact. A surface is finished because it carries kinds and the surface shader
/// can draw its material; it is drawn by <see cref="Kinds"/>' surface while the world's
/// <see cref="EnvironmentalEffect.SurfaceDetail"/> is on, wet as the realm's <see cref="Wetness"/>. Kinds also ride on
/// weapons, armor and monsters, so a mesh node joins only as environment (<see cref="Decides"/>).
/// A tool script only because the tool <see cref="MapGenerator"/> exports it; it finishes nothing in the editor, so
/// the edited scene keeps its authored mesh libraries.
/// </summary>
[Tool]
[GlobalClass]
public partial class DungeonSurfaceFinish : Node
{
	/// <summary>Props group their environment meshes under a node of this group, the mimic's disguise inside its actor too.</summary>
	private static readonly StringName PropGroup = "prop";

	[Export] public GridMap[] GridMaps { get; set; } = [];
	/// <summary>Optional mesh libraries to index for <see cref="Apply"/> when no static GridMap references them.</summary>
	[Export] public MeshLibrary[] Libraries { get; set; } = [];
	/// <summary>The look of every material kind and the surface that draws them.</summary>
	[Export] public MaterialKindProfile Kinds { get; set; }

	/// <summary>How wet the world is, from dry (0) to soaked (1); the generator sets its realm's.</summary>
	[Export(PropertyHint.Range, "0,1,0.05")]
	public float Wetness
	{
		get;
		set
		{
			if (field == value) return;
			field = value;
			foreach (var finish in _surfaces.Values) finish.Detailed.SetWetness(value);
		}
	} = .35f;

	/// <summary>
	/// Whether surfaces are drawn by their kinds. Off, they are plain standard materials with the profile's one
	/// <see cref="MaterialKindProfile.PlainRoughness"/> and specular, the cheapest a dungeon draws. Follows the world's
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

	/// <summary>A surface's two looks.</summary>
	private readonly record struct Finish(BaseMaterial3D Plain, SurfaceFinishMaterial Detailed);

	// Tiles ship one material copy each; those that look alike (texture, color, and the authored gloss and metal that
	// faces of no kind keep) share one finish.
	private readonly Dictionary<(Texture2D, Color, float, float, int), Finish> _surfaces = [];
	private readonly List<(Mesh Mesh, int Surface, Finish Finish)> _slots = [];
	private WorldLighting _lighting;
	private Node _world;
	private readonly Dictionary<MeshLibrary, MeshLibrary> _libraries = [];
	// Every mesh met, finished or not: its finished copy, or itself where nothing carries kinds.
	private readonly Dictionary<Mesh, Mesh> _meshBySource = [];

	public override void _Ready()
	{
		if (Engine.IsEditorHint()) return;
		if (Kinds?.Surface?.Shader == null)
		{
			GD.PushError($"{Name}: assign Kinds and its Surface; the dungeon stays unfinished.");
			return;
		}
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
	/// Finishes every <see cref="GridMap"/> library and environment mesh under <paramref name="root"/>, so props placed
	/// during generation match the tiles.
	/// </summary>
	public void Apply(Node root)
	{
		if (root == null || Kinds?.Surface?.Shader == null) return;
		ApplyRecursive(root, IsEnvironment(root));
	}

	private void ApplyRecursive(Node node, bool environment)
	{
		environment = Decides(node) ?? environment;
		if (node is GridMap { MeshLibrary: not null } grid)
		{
			grid.MeshLibrary = FinishLibrary(grid.MeshLibrary);
		}
		else if (environment && node is MeshInstance3D { Mesh: not null } instance)
		{
			instance.Mesh = FinishMesh(instance.Mesh);
		}
		else if (environment && node is MultiMeshInstance3D { Multimesh.Mesh: not null } multi)
		{
			multi.Multimesh.Mesh = FinishMesh(multi.Multimesh.Mesh);
		}
		foreach (Node child in node.GetChildren()) ApplyRecursive(child, environment);
	}

	private void ApplyEffects() => Detailed = _lighting.IsEffectEnabled(EnvironmentalEffect.SurfaceDetail);

	/// <summary>Runs for every node that enters the tree, in play too, so it leaves on the cheapest test first.</summary>
	private void OnNodeAdded(Node node)
	{
		if (node is not MeshInstance3D { Mesh: { } mesh } instance) return;
		// A finished copy, or a mesh with nothing to finish, stays as it is wherever it hangs.
		if (_meshBySource.TryGetValue(mesh, out var known) && known == mesh) return;
		if (IsEnvironment(instance) && _world.IsAncestorOf(instance)) instance.Mesh = FinishMesh(mesh);
	}

	/// <summary>
	/// Whether <paramref name="node"/> is part of the environment: the nearest node above it that
	/// <see cref="Decides"/> does, and with none it belongs to the world itself.
	/// </summary>
	private bool IsEnvironment(Node node)
	{
		for (; node != null && node != _world; node = node.GetParent())
		{
			if (Decides(node) is { } environment) return environment;
		}
		return true;
	}

	/// <summary>
	/// What <paramref name="node"/> settles for the meshes under it, if anything. Not environment: an actor, a skinned
	/// body (heroes, monsters, the shopkeeper), an item or coins lying in the world, a pooled effect or projectile, or
	/// a sub-viewport of its own (item icons in a harness's interface), whose meshes may carry kinds too. Environment:
	/// a prop, also inside an actor (the mimic's disguise). A lying item is in the prop group as a pointer target and
	/// stays an item.
	/// </summary>
	private static bool? Decides(Node node)
	{
		if (node is CharacterBody3D or Skeleton3D or LootableItem or CoinStack or IPooledNode or SubViewport) return false;
		return node.IsInGroup(PropGroup) ? true : null;
	}

	private MeshLibrary FinishLibrary(MeshLibrary sourceLibrary)
	{
		if (_libraries.TryGetValue(sourceLibrary, out var cached)) return cached;
		var library = (MeshLibrary)sourceLibrary.Duplicate();
		foreach (int id in library.GetItemList())
		{
			var source = library.GetItemMesh(id);
			if (source != null) library.SetItemMesh(id, FinishMesh(source));
		}
		_libraries.Add(sourceLibrary, library);
		_libraries.TryAdd(library, library);
		return library;
	}

	/// <summary>
	/// A private copy of <paramref name="source"/> with each surface that carries kinds finished, shared by every node
	/// that draws it; <paramref name="source"/> itself where none does.
	/// </summary>
	private Mesh FinishMesh(Mesh source)
	{
		if (_meshBySource.TryGetValue(source, out var mesh)) return mesh;
		mesh = source;
		for (int surface = 0; surface < source.GetSurfaceCount(); surface++)
		{
			if (!MaterialKindProfile.CarriesKinds(source, surface)
				|| source.SurfaceGetMaterial(surface) is not BaseMaterial3D material
				|| !SurfaceFinishMaterial.Supports(material)) continue;
			if (mesh == source) mesh = (Mesh)source.Duplicate();
			var finish = FinishOf(material);
			mesh.SurfaceSetMaterial(surface, Detailed ? finish.Detailed : finish.Plain);
			_slots.Add((mesh, surface, finish));
		}
		_meshBySource.Add(source, mesh);
		_meshBySource.TryAdd(mesh, mesh);
		return mesh;
	}

	private Finish FinishOf(BaseMaterial3D material)
	{
		var key = (material.AlbedoTexture, material.AlbedoColor, material.Roughness, material.Metallic, material.RenderPriority);
		if (_surfaces.TryGetValue(key, out var finish)) return finish;
		var surface = SurfaceFinishMaterial.Create(material, Kinds);
		surface.SetWetness(Wetness);
		var plain = (BaseMaterial3D)material.Duplicate();
		plain.Roughness = Kinds.PlainRoughness;
		plain.MetallicSpecular = Kinds.PlainSpecular;
		finish = new Finish(plain, surface);
		_surfaces.Add(key, finish);
		return finish;
	}
}