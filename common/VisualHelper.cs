using System;
using System.Collections.Generic;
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
	/// <summary>3D render layer 12: what the <see cref="WorldLighting.MonsterLight"/> reaches. A monster's meshes carry it
	/// beside their own layer (<see cref="MonsterLightComponent"/>).</summary>
	public const uint MonsterLightRenderLayer = 1u << 11;
	/// <summary>3D render layer 13: what the <see cref="WorldLighting.InteractiveLight"/> reaches, carried beside a mesh's
	/// own layer while the hero can use or take it (<see cref="InteractiveComponent.LitVisual"/>, <see cref="Door"/>, <see cref="LootableItem"/>).</summary>
	public const uint InteractiveLightRenderLayer = 1u << 12;
	public const string MetaKey = "visual_helper";
	/// <summary>True when running on a mobile platform export or using the mobile renderer.</summary>
	public static readonly bool IsMobileRenderer = OS.HasFeature("mobile") || RenderingServer.GetCurrentRenderingMethod() == "mobile";

	/// <summary>Horizontal radius of <paramref name="body"/> in metres, node scale included; 0 when unsupported.</summary>
	public static float HorizontalRadius(CollisionShape3D body, bool includeBox = false)
	{
		float radius = body?.Shape switch
		{
			CapsuleShape3D capsule => capsule.Radius,
			CylinderShape3D cylinder => cylinder.Radius,
			SphereShape3D sphere => sphere.Radius,
			BoxShape3D box when includeBox => 0.5f * Mathf.Max(box.Size.X, box.Size.Z),
			_ => 0,
		};
		if (radius <= 0) return 0;
		Vector3 scale = body.Transform.Basis.Scale;
		return radius * Mathf.Max(Mathf.Abs(scale.X), Mathf.Abs(scale.Z));
	}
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
		ulong id = root.GetInstanceId();
		MeshWatch watch = null;
		return owner.SubscribeUntilExit(owner.GetTree(), Begin, End);

		void Begin(SceneTree tree)
		{
			if (MeshWatches.Count == 0) tree.NodeAdded += OnNodeAdded;
			if (!MeshWatches.TryGetValue(id, out var watches)) MeshWatches[id] = watches = [];
			watches.Add(watch = new MeshWatch(_nextWatch++, apply));
		}

		void End(SceneTree tree)
		{
			var watches = MeshWatches[id];
			watches.Remove(watch);
			if (watches.Count == 0) MeshWatches.Remove(id);
			if (MeshWatches.Count == 0) tree.NodeAdded -= OnNodeAdded;
		}
	}

	private sealed record MeshWatch(ulong Order, Action<MeshInstance3D> Apply);

	/// <summary>Every running watch by the instance ID of its root. They share one connection to the tree, which looks only
	/// above a new mesh for its watches, so an effect's mesh costs the same however many actors watch their own.</summary>
	private static readonly Dictionary<ulong, List<MeshWatch>> MeshWatches = [];
	private static ulong _nextWatch;

	private static void OnNodeAdded(Node node)
	{
		if (node is not MeshInstance3D mesh) return;
		List<MeshWatch> found = null;
		for (var above = mesh.GetParent(); above != null; above = above.GetParent())
			if (MeshWatches.TryGetValue(above.GetInstanceId(), out var watches)) (found ??= []).AddRange(watches);
		if (found == null || IsInHelperSubtree(mesh)) return;
		// In the order they began, whatever their roots: a finish dresses a mesh before its actor's wall clipping.
		if (found.Count > 1) found.Sort((one, other) => one.Order.CompareTo(other.Order));
		foreach (var watch in found) watch.Apply(mesh);
	}

	/// <summary>Calls <paramref name="apply"/> on every mesh under <paramref name="node"/> outside helper subtrees.</summary>
	public static void ForEachMesh(Node node, Action<MeshInstance3D> apply)
	{
		if (IsHelper(node)) return;
		if (node is MeshInstance3D mesh) apply(mesh);
		foreach (Node child in node.GetChildren()) ForEachMesh(child, apply);
	}

	/// <summary>Adds <paramref name="layer"/> to every mesh under <paramref name="root"/> outside helper subtrees, or takes it away.</summary>
	public static void SetRenderLayer(Node root, uint layer, bool enabled) =>
		ForEachMesh(root, mesh => mesh.Layers = enabled ? mesh.Layers | layer : mesh.Layers & ~layer);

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