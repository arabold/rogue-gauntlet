using System;
using Godot;

/// <summary>Tags generated presentation meshes (x-ray silhouettes, door indicators) so material-swapping effects such
/// as invisibility and the discovery pulse leave them alone, and finds an actor's own meshes around them.</summary>
public static class VisualHelper
{
	/// <summary>3D render layer 9: effects drawn in the air, such as smoke. A mesh drawn on this layer alone is no part
	/// of its prop's solid shape (<see cref="PropGeometry"/>).</summary>
	public const uint EffectsRenderLayer = 1u << 8;
	// Existing 3D render layer 10 is reserved for debug presentation, outside world-only probes.
	public const uint DebugRenderLayer = 1u << 9;
	/// <summary>3D render layer 11: interface drawn in the world (prompts, monster names and health bars, notices), which
	/// <see cref="VisualEffectsTool.InterfaceHidden"/> hides with the HUD. Damage numbers are action, not interface, and
	/// stay on the default layer.</summary>
	public const uint InterfaceRenderLayer = 1u << 10;
	public const string MetaKey = "visual_helper";
	public static void Mark(Node node) => node.SetMeta(MetaKey, true);
	public static bool IsHelper(Node node) => node.HasMeta(MetaKey);
	public static bool IsInHelperSubtree(Node node)
	{
		for (var current = node; current != null; current = current.GetParent())
			if (IsHelper(current)) return true;
		return false;
	}

	/// <summary>
	/// Calls <paramref name="apply"/> on every mesh under <paramref name="root"/> outside helper subtrees, now and for each
	/// one added later (gear, swapped models) while <paramref name="owner"/> is in the tree. New meshes are handled the
	/// moment they enter the tree, before a running surface effect captures them. Returns the action ending the watch.
	/// </summary>
	public static Action WatchMeshes(Node owner, Node root, Action<MeshInstance3D> apply)
	{
		ForEachMesh(root, apply);
		return owner.SubscribeUntilExit(owner.GetTree(), tree => tree.NodeAdded += OnAdded, tree => tree.NodeAdded -= OnAdded);

		void OnAdded(Node node)
		{
			if (node is MeshInstance3D mesh && root.IsAncestorOf(mesh) && !IsInHelperSubtree(mesh)) apply(mesh);
		}
	}

	private static void ForEachMesh(Node node, Action<MeshInstance3D> apply)
	{
		if (IsHelper(node)) return;
		if (node is MeshInstance3D mesh) apply(mesh);
		foreach (Node child in node.GetChildren()) ForEachMesh(child, apply);
	}

	/// <summary>
	/// Bounds of the meshes under <paramref name="root"/> in <paramref name="space"/>'s local space, skipping helper
	/// subtrees. Meshes only: particle visibility bounds are generous. Null when there are no meshes.
	/// </summary>
	public static Aabb? MeshBounds(Node root, Node3D space)
	{
		Aabb? bounds = null;
		MergeMeshBounds(root, space.GlobalTransform.AffineInverse(), ref bounds);
		return bounds;
	}

	private static void MergeMeshBounds(Node node, Transform3D toSpace, ref Aabb? bounds)
	{
		if (IsHelper(node)) return;
		if (node is MeshInstance3D { Mesh: not null } mesh)
		{
			Aabb box = toSpace * mesh.GlobalTransform * mesh.GetAabb();
			bounds = bounds?.Merge(box) ?? box;
		}
		foreach (Node child in node.GetChildren()) MergeMeshBounds(child, toSpace, ref bounds);
	}

	/// <summary>Creates a tagged, shadow-free debug-layer duplicate of <paramref name="source"/> for stencil silhouettes.</summary>
	public static MeshInstance3D CreateMeshDuplicate(MeshInstance3D source, Material material, string suffix, bool attachAsSibling)
	{
		var duplicate = new MeshInstance3D
		{
			Name = $"{source.Name}{suffix}",
			Mesh = source.Mesh,
			MaterialOverride = material,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			// Stencil silhouettes must never feed back into reflection captures.
			Layers = DebugRenderLayer,
		};
		Mark(duplicate);

		if (attachAsSibling && source.GetParent() is Node parent)
		{
			duplicate.Skin = source.Skin;
			duplicate.Skeleton = source.Skeleton;
			duplicate.Transform = source.Transform;
			duplicate.Visible = source.Visible;
			parent.AddChild(duplicate);
		}
		else
		{
			duplicate.Transform = Transform3D.Identity;
			source.AddChild(duplicate);
		}

		return duplicate;
	}
}