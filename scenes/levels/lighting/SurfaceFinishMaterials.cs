using Godot;
using System.Collections.Generic;

/// <summary>
/// The finish of one <see cref="MaterialKindProfile"/>, shared by every world that draws with it: one
/// <see cref="SurfaceFinishMaterial"/> per look, worn in place by the tile meshes the worlds' mesh libraries share and
/// handed to props as surface overrides, so no mesh is copied and no file is touched. A world claims it while it is in
/// the tree; when the last one leaves, the tiles get their authored materials back and the materials go, so nothing
/// outside a finished world (a harness's sample floor, the editor) draws a finished tile. Wetness and surface detail
/// belong to the set: worlds that share it share them.
/// </summary>
public sealed class SurfaceFinishMaterials
{
	private static readonly Dictionary<MaterialKindProfile, SurfaceFinishMaterials> Claimed = [];

	private readonly MaterialKindProfile _kinds;
	private int _claims;
	// Tiles ship one material copy each; those that look alike (texture, color, and the authored gloss and metal that
	// faces of no kind keep) share one finish.
	private readonly Dictionary<(Texture2D, Color, float, float, int, SurfaceCut Cut), SurfaceFinishMaterial> _looks = [];
	// Every mesh met: the finish of each surface as authored, or null where it has nothing to finish.
	private readonly Dictionary<Mesh, SurfaceFinishMaterial[]> _meshes = [];
	private readonly HashSet<MeshLibrary> _libraries = [];
	// Meshes wearing their finish in place, and what each of their surfaces was authored with.
	private readonly HashSet<Mesh> _worn = [];
	private readonly List<(Mesh Mesh, int Surface, Material Authored)> _authored = [];

	private SurfaceFinishMaterials(MaterialKindProfile kinds) => _kinds = kinds;

	/// <summary>How wet the worlds are, from dry (0) to soaked (1).</summary>
	public float Wetness
	{
		get;
		set
		{
			if (field == value) return;
			field = value;
			foreach (var finish in _looks.Values) finish.SetWetness(value);
		}
	}

	/// <summary>
	/// Whether surfaces are drawn by their kinds. Off, the same materials draw with the profile's
	/// <see cref="MaterialKindProfile.PlainSurface"/>, so every tile and prop follows at once.
	/// </summary>
	public bool Detailed
	{
		get;
		set
		{
			if (field == value) return;
			field = value;
			Reshade();
		}
	} = true;

	private Shader Surface(SurfaceCut cut) =>
		SurfaceShaderComparison.Build(Detailed ? _kinds.Surface.Shader : _kinds.PlainSurface, GameDebug.WallCutawayEnabled ? cut : SurfaceCut.None);

	/// <summary>The set for <paramref name="kinds"/>, held until <see cref="Release"/>.</summary>
	public static SurfaceFinishMaterials Claim(MaterialKindProfile kinds)
	{
		if (!Claimed.TryGetValue(kinds, out var set)) Claimed.Add(kinds, set = new SurfaceFinishMaterials(kinds));
		set._claims++;
		return set;
	}

	/// <summary>Gives a claim back. With the last one the tiles draw as authored again.</summary>
	public void Release()
	{
		if (--_claims > 0) return;
		foreach (var (mesh, surface, authored) in _authored) mesh.SurfaceSetMaterial(surface, authored);
		Claimed.Remove(_kinds);
	}

	/// <summary>Finishes every tile of <paramref name="library"/> where it is, for every GridMap that draws it.</summary>
	public void Wear(MeshLibrary library, SurfaceCut cut)
	{
		if (!_libraries.Add(library)) return;
		foreach (int id in library.GetItemList())
		{
			if (library.GetItemMesh(id) is { } mesh) Wear(mesh, cut);
		}
	}

	/// <summary>Finishes <paramref name="mesh"/> where it is, for everything that draws it: a tile, or the mesh of a
	/// <see cref="MultiMesh"/>, whose instances take no material of their own.</summary>
	public void Wear(Mesh mesh, SurfaceCut cut)
	{
		if (!_worn.Add(mesh) || FinishesOf(mesh, cut) is not { } finishes) return;
		for (int surface = 0; surface < finishes.Length; surface++)
		{
			if (finishes[surface] == null) continue;
			_authored.Add((mesh, surface, mesh.SurfaceGetMaterial(surface)));
			mesh.SurfaceSetMaterial(surface, finishes[surface]);
		}
	}

	/// <summary>Whether <paramref name="mesh"/> is known to leave a node drawing it nothing to take: it has no
	/// surface to finish, or wears its finish in place.</summary>
	public bool IsSettled(Mesh mesh) => _worn.Contains(mesh) || (_meshes.TryGetValue(mesh, out var finishes) && finishes == null);

	/// <summary>
	/// Finishes <paramref name="instance"/> alone, by surface overrides, so its mesh stays as authored for whatever
	/// else draws it (an item, a monster's gear). A surface that already has an override keeps it.
	/// </summary>
	public void Dress(MeshInstance3D instance, Mesh mesh, SurfaceCut cut)
	{
		if (_worn.Contains(mesh) || FinishesOf(mesh, cut) is not { } finishes) return;
		for (int surface = 0; surface < finishes.Length; surface++)
		{
			if (finishes[surface] != null && instance.GetSurfaceOverrideMaterial(surface) == null)
			{
				instance.SetSurfaceOverrideMaterial(surface, finishes[surface]);
			}
		}
	}

	/// <summary>Draws every claimed set with the shaders its state and <see cref="SurfaceShaderComparison"/> select.</summary>
	internal static void ReshadeAll()
	{
		foreach (var set in Claimed.Values) set.Reshade();
	}

	private void Reshade()
	{
		foreach (var (look, finish) in _looks) finish.Shader = Surface(look.Cut);
	}

	private SurfaceFinishMaterial[] FinishesOf(Mesh mesh, SurfaceCut cut)
	{
		if (_meshes.TryGetValue(mesh, out var finishes)) return finishes;
		int count = mesh.GetSurfaceCount();
		// Authored from the floor up but starting well above it: a banner or shelf on the wall.
		if (cut == SurfaceCut.Prop && mesh.GetAabb().Position.Y > 0.5f) cut = SurfaceCut.Hung;
		for (int surface = 0; surface < count; surface++)
		{
			if (MaterialKindProfile.CarriesKinds(mesh, surface) && mesh.SurfaceGetMaterial(surface) is BaseMaterial3D material
				&& SurfaceFinishMaterial.Supports(material))
			{
				(finishes ??= new SurfaceFinishMaterial[count])[surface] = FinishOf(material, cut);
			}
		}
		_meshes.Add(mesh, finishes);
		return finishes;
	}

	private SurfaceFinishMaterial FinishOf(BaseMaterial3D material, SurfaceCut cut)
	{
		var look = (material.AlbedoTexture, material.AlbedoColor, material.Roughness, material.Metallic, material.RenderPriority, cut);
		if (_looks.TryGetValue(look, out var finish)) return finish;
		finish = SurfaceFinishMaterial.Create(material, _kinds);
		finish.Shader = Surface(cut);
		finish.SetWetness(Wetness);
		_looks.Add(look, finish);
		return finish;
	}
}