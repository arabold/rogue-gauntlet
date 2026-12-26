using System.Collections.Generic;
using Godot;

/// <summary>
/// Measured shape of one prop variant, in prop-local space after its <see cref="Prop.QuarterTurns"/>: the static
/// envelope (visual and collision, used for spacing and overlap) and the solid boxes actors cannot pass.
/// Mesh-library variants also carry the item's collision shapes for emission.
/// </summary>
public sealed class PropGeometry
{
	public Aabb Envelope { get; init; }
	public IReadOnlyList<Aabb> Solids { get; init; } = [];
	/// <summary>Collision shapes of a mesh-library item, in prop-local space; empty for scenes.</summary>
	public IReadOnlyList<(Shape3D Shape, Transform3D Transform)> Shapes { get; init; } = [];

	/// <summary>
	/// This shape without its rearmost <paramref name="depth"/>: the part a back-to-wall prop sinks into the wall
	/// (<see cref="Prop.WallReach"/>), which neither spaces nor blocks anything since the wall already does.
	/// </summary>
	public PropGeometry WithoutBack(float depth)
	{
		if (depth <= 0) return this;
		float back = Envelope.Position.Z + depth;
		var solids = new List<Aabb>(Solids.Count);
		foreach (var solid in Solids)
			if (solid.End.Z > back) solids.Add(Clip(solid));
		return new PropGeometry { Envelope = Clip(Envelope), Solids = solids, Shapes = Shapes };

		Aabb Clip(Aabb box)
		{
			if (box.Position.Z >= back) return box;
			var start = box.Position with { Z = back };
			return new Aabb(start, box.End - start);
		}
	}

	public static PropGeometry FromLibraryItem(MeshLibrary library, int item, Basis turn, bool blocking)
	{
		var mesh = library.GetItemMesh(item);
		var turnTransform = new Transform3D(turn, Vector3.Zero);
		var envelope = turnTransform * library.GetItemMeshTransform(item) * (mesh?.GetAabb() ?? new Aabb());
		var shapes = new List<(Shape3D, Transform3D)>();
		var solids = new List<Aabb>();
		var itemShapes = library.GetItemShapes(item);
		for (int index = 0; index + 1 < itemShapes.Count; index += 2)
		{
			if (itemShapes[index].AsGodotObject() is not Shape3D shape) continue;
			var transform = turnTransform * itemShapes[index + 1].AsTransform3D();
			shapes.Add((shape, transform));
			var box = transform * shape.GetDebugMesh().GetAabb();
			solids.Add(box);
			envelope = envelope.Merge(box);
		}
		// A blocking model without collision still blocks: emission gives it a box collider over its envelope.
		if (blocking && solids.Count == 0) solids.Add(envelope);
		return new PropGeometry { Envelope = envelope, Solids = blocking ? solids : [], Shapes = shapes };
	}

	public static PropGeometry FromScene(PackedScene scene, Basis turn, bool blocking)
	{
		var root = scene.Instantiate();
		try { return FromNode(root, turn, blocking); }
		finally { root.Free(); }
	}

	/// <summary>Measures an instantiated prop as if its root stood at the origin, turned by <paramref name="turn"/>.</summary>
	public static PropGeometry FromNode(Node root, Basis turn, bool blocking)
	{
		var turnTransform = new Transform3D(turn, Vector3.Zero);
		var solids = new List<Aabb>();
		Aabb? envelope = null;
		Collect(root, turnTransform);
		var bounds = envelope ?? new Aabb();
		if (blocking && solids.Count == 0 && bounds.Size != Vector3.Zero) solids.Add(bounds);
		return new PropGeometry { Envelope = bounds, Solids = blocking ? solids : [] };

		// Static visuals and collision only: light ranges, particles and meshes drawn on the effects layer alone, such
		// as a smolder wisp or chains stretched overhead, never reserve floor.
		void Collect(Node node, Transform3D transform)
		{
			if (node is MeshInstance3D { Mesh: not null } mesh && (mesh.Layers & ~VisualHelper.EffectsRenderLayer) != 0)
				Include(transform * mesh.GetAabb());
			if (node is GridMap grid && grid.MeshLibrary != null)
				foreach (Vector3I cell in grid.GetUsedCells())
				{
					int item = grid.GetCellItem(cell);
					var cellTransform = transform * grid.GetCellTransform(cell);
					if (grid.MeshLibrary.GetItemMesh(item) is { } itemMesh)
						Include(cellTransform * grid.MeshLibrary.GetItemMeshTransform(item) * itemMesh.GetAabb());
					var shapes = grid.MeshLibrary.GetItemShapes(item);
					for (int index = 0; index + 1 < shapes.Count; index += 2)
						if (shapes[index].AsGodotObject() is Shape3D shape) AddSolid(cellTransform * shapes[index + 1].AsTransform3D() * shape.GetDebugMesh().GetAabb());
				}
			if (node is CollisionShape3D { Disabled: false, Shape: not null } collision && collision.GetParent() is StaticBody3D)
				AddSolid(transform * collision.Shape.GetDebugMesh().GetAabb());
			foreach (Node child in node.GetChildren())
				Collect(child, child is Node3D spatial ? transform * spatial.Transform : transform);
		}

		void AddSolid(Aabb box)
		{
			solids.Add(box);
			Include(box);
		}

		void Include(Aabb box) => envelope = envelope?.Merge(box) ?? box;
	}
}