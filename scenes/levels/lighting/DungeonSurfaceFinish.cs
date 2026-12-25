using Godot;
using System.Linq;

/// <summary>
/// Finishes a world's environment by the material kinds baked into its meshes (<see cref="MaterialKindProfile"/>): the
/// tiles of its mesh libraries where they are, and environment props as they enter the world, by surface overrides.
/// No mesh is copied, and geometry, tile IDs, collision and the files on disk stay as authored; the tiles draw as
/// authored again once the last finished world has left (<see cref="SurfaceFinishMaterials"/>). A surface is finished
/// because it carries kinds and the surface shader can draw its material; it is drawn by <see cref="Kinds"/>' surface
/// while the world's <see cref="EnvironmentalEffect.SurfaceDetail"/> is on, wet as the realm's <see cref="Wetness"/>.
/// Kinds also ride on weapons, armor and monsters, so a mesh node joins only as environment (<see cref="Decides"/>).
/// A tool script only because the tool <see cref="MapGenerator"/> exports it; it finishes nothing in the editor.
/// </summary>
[Tool]
[GlobalClass]
public partial class DungeonSurfaceFinish : Node
{
	/// <summary>Props group their environment meshes under a node of this group, the mimic's disguise inside its actor too.</summary>
	private static readonly StringName PropGroup = "prop";
	/// <summary>Items outside a <see cref="LootableItem"/>, such as a coin stack or a workbench's subject.</summary>
	private static readonly StringName ItemGroup = "item";

	[Export] public GridMap[] GridMaps { get; set; } = [];
	/// <summary>Mesh libraries to finish that none of <see cref="GridMaps"/> draws, such as one a room is built from later.</summary>
	[Export] public MeshLibrary[] Libraries { get; set; } = [];
	/// <summary>The libraries of wall tiles, which the wall cutaway cuts.</summary>
	[Export] public MeshLibrary[] WallLibraries { get; set; } = [];
	/// <summary>The look of every material kind and the surfaces that draw them.</summary>
	[Export] public MaterialKindProfile Kinds { get; set; }

	/// <summary>How wet the world is, from dry (0) to soaked (1); the generator sets its realm's.</summary>
	[Export(PropertyHint.Range, "0,1,0.05")]
	public float Wetness
	{
		get;
		set
		{
			field = value;
			if (_finish != null) _finish.Wetness = value;
		}
	} = .35f;

	/// <summary>
	/// Whether surfaces are drawn by their kinds. Off, they draw plain, under the profile's one
	/// <see cref="MaterialKindProfile.PlainRoughness"/> and specular, the cheapest a dungeon draws. Follows the world's
	/// <see cref="EnvironmentalEffect.SurfaceDetail"/> switch where there is one.
	/// </summary>
	[Export]
	public bool Detailed
	{
		get;
		set
		{
			field = value;
			if (_finish != null) _finish.Detailed = value;
		}
	} = true;

	private SurfaceFinishMaterials _finish;
	private WorldLighting _lighting;
	private Node _world;

	public override void _EnterTree()
	{
		// Back in the tree after leaving it, where `_Ready` does not run again.
		if (IsNodeReady()) Claim();
	}

	public override void _Ready()
	{
		if (Engine.IsEditorHint()) return;
		if (Kinds?.Surface?.Shader == null || Kinds.PlainSurface == null)
		{
			GD.PushError($"{Name}: assign Kinds with its Surface and PlainSurface; the dungeon stays unfinished.");
			return;
		}
		Claim();
		_lighting = this.GetAncestorOrNull<ILitWorld>()?.Lighting;
		if (_lighting != null)
		{
			this.SubscribeUntilExit(_lighting, world => world.EffectsChanged += ApplyEffects, world => world.EffectsChanged -= ApplyEffects);
			ApplyEffects();
		}
		// Props also arrive after generation, such as the chest a mimic hides as, and must look like the rest. What the
		// world's scene was authored with entered before this node was ready.
		_world = this.GetAncestorOrNull<ILitWorld>() as Node;
		if (_world == null) return;
		this.SubscribeUntilExit(GetTree(), tree => tree.NodeAdded += OnNodeAdded, tree => tree.NodeAdded -= OnNodeAdded);
		Apply(_world);
	}

	public override void _ExitTree()
	{
		_finish?.Release();
		_finish = null;
	}

	/// <summary>
	/// Finishes every <see cref="GridMap"/> library and environment mesh under <paramref name="root"/>, so props placed
	/// during generation match the tiles.
	/// </summary>
	public void Apply(Node root)
	{
		if (root == null || _finish == null) return;
		ApplyRecursive(root, IsEnvironment(root));
	}

	private void Claim()
	{
		if (Engine.IsEditorHint() || _finish != null || Kinds?.Surface?.Shader == null || Kinds.PlainSurface == null) return;
		_finish = SurfaceFinishMaterials.Claim(Kinds);
		_finish.Wetness = Wetness;
		_finish.Detailed = Detailed;
		foreach (var grid in GridMaps)
		{
			if (grid?.MeshLibrary == null)
			{
				GD.PushError($"{Name}: assign each GridMap and its mesh library.");
				continue;
			}
			Wear(grid.MeshLibrary);
		}
		foreach (var library in Libraries)
		{
			if (library != null) Wear(library);
		}
	}

	private void Wear(MeshLibrary library) => _finish.Wear(library, WallLibraries.Contains(library) ? SurfaceCut.Wall : SurfaceCut.None);

	/// <summary>
	/// Whether the prop that <paramref name="part"/> belongs to hangs on a wall: all of it is placed off the floor, such
	/// as a torch, or starts well above it, such as a banner or a sconce. A raised part of a prop that stands on the
	/// floor, such as a bunk's upper bed, stays with the rest.
	/// </summary>
	public static bool IsMounted(Node3D part)
	{
		Node prop = part;
		while (prop.Owner is { } scene) prop = scene;
		return prop.FindChildren("*", nameof(MeshInstance3D), true, false).Append(prop).OfType<MeshInstance3D>()
			.All(mesh => mesh.Mesh == null || mesh.GlobalPosition.Y > 1f || mesh.Mesh.GetAabb().Position.Y > 0.5f);
	}

	/// <summary>A door's frame is cut like the wall around it; its leaf stays whole, so it is easy to see and use, unless
	/// it stands taller than the walls and would hide the hero by itself.</summary>
	private static SurfaceCut CutOf(MeshInstance3D instance)
	{
		if (instance.GetAncestorOrNull<Door>() is { } door) return door.Leaves.Contains(instance) && !door.IsTallerThanWalls ? SurfaceCut.None : SurfaceCut.Wall;
		return IsMounted(instance) ? SurfaceCut.Mounted : SurfaceCut.None;
	}

	private void ApplyRecursive(Node node, bool environment)
	{
		environment = Decides(node) ?? environment;
		if (node is GridMap { MeshLibrary: { } library })
		{
			Wear(library);
		}
		else if (environment && node is MeshInstance3D { Mesh: { } mesh } instance)
		{
			_finish.Dress(instance, mesh, CutOf(instance));
		}
		else if (environment && node is MultiMeshInstance3D { Multimesh.Mesh: { } shared })
		{
			_finish.Wear(shared, SurfaceCut.None);
		}
		foreach (Node child in node.GetChildren()) ApplyRecursive(child, environment);
	}

	private void ApplyEffects() => Detailed = _lighting.IsEffectEnabled(EnvironmentalEffect.SurfaceDetail);

	/// <summary>Runs for every node that enters the tree, in play too, so it leaves on the cheapest test first.</summary>
	private void OnNodeAdded(Node node)
	{
		if (node is not MeshInstance3D { Mesh: { } mesh } instance) return;
		if (_finish == null || _finish.IsBare(mesh)) return;
		if (IsEnvironment(instance) && _world.IsAncestorOf(instance)) _finish.Dress(instance, mesh, CutOf(instance));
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
		if (node.IsInGroup(ItemGroup)) return false;
		return node.IsInGroup(PropGroup) ? true : null;
	}
}