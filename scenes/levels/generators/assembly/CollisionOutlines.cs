using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>Solid collision projected onto the floor: a convex XZ outline and the height range it occupies.</summary>
public readonly record struct SolidOutline(Vector2[] Polygon, float Bottom, float Top, bool IsWall = false)
{
	public Aabb Bounds
	{
		get
		{
			var area = CollisionOutlines.Bounds(Polygon);
			return new Aabb(new Vector3(area.Position.X, Bottom, area.Position.Y), new Vector3(area.Size.X, Top - Bottom, area.Size.Y));
		}
	}
}

/// <summary>
/// Floor outlines of actual collision shapes. Convex shapes keep their true outline: a corner wall's L-shaped hull
/// does not fill its whole bounding square, so corners and corridor turns stay walkable where actors really fit.
/// </summary>
public static class CollisionOutlines
{
	/// <summary>Dungeon walls, which a phasing monster may ignore during an eligible movement step.</summary>
	public const uint WallLayer = 1 << 1;
	/// <summary>Props and furniture, doors among them; phasing monsters leave it out of their collision mask.</summary>
	public const uint PropsLayer = 1 << 4;
	/// <summary>Actor-only terrain barriers; projectiles and sight ignore this layer.</summary>
	public const uint WalkingTerrainLayer = 1 << 9;
	/// <summary>Marks the props that close a room off like a wall: doors, cell fronts and partitions. They carry it beside
	/// <see cref="PropsLayer"/>, so <see cref="WorldSight.Walls"/> tells them from furniture and columns.</summary>
	public const uint PartitionLayer = 1 << 10;
	/// <summary>Marks low railings (<see cref="Prop.Railing"/>), beside <see cref="PropsLayer"/>: actors stop at them, but
	/// melee blows reach across (<see cref="WorldSight.FirstHitPastRailings"/>).</summary>
	public const uint RailingLayer = 1 << 11;
	/// <summary>Collision layers that block actors: world, walls, props and walking terrain.</summary>
	public const uint BlockingLayers = 1 | WallLayer | PropsLayer | WalkingTerrainLayer;

	public static SolidOutline FromShape(Shape3D shape, Transform3D transform) => FromPoints(Points(shape), transform);

	/// <summary>The convex outline and height range of <paramref name="points"/>, at least one, placed by <paramref name="transform"/>.</summary>
	public static SolidOutline FromPoints(IEnumerable<Vector3> points, Transform3D transform)
	{
		var world = points.Select(point => transform * point).ToArray();
		var hull = Geometry2D.ConvexHull(world.Select(point => point.Xz()).ToArray());
		return new SolidOutline(hull, world.Min(point => point.Y), world.Max(point => point.Y));
	}

	public static SolidOutline FromBox(Aabb box) =>
		new(Corners(new Rect2(box.Position.X, box.Position.Z, box.Size.X, box.Size.Z)), box.Position.Y, box.End.Y);

	/// <summary>The outline of <paramref name="box"/> as <paramref name="transform"/> turns and places it.</summary>
	public static SolidOutline FromBox(Aabb box, Transform3D transform) => FromPoints(Corners(box), transform);

	/// <summary>Whether two convex polygons lie less than <paramref name="gap"/> apart, measured across their edges; at a zero
	/// gap, whether they overlap. Pure math: placement calls it for every candidate spot.</summary>
	public static bool Overlap(Vector2[] first, Vector2[] second, float gap)
	{
		return !SeparatedBy(first, second) && !SeparatedBy(second, first);

		bool SeparatedBy(Vector2[] edges, Vector2[] other)
		{
			for (int index = 0; index < edges.Length; index++)
			{
				var edge = edges[(index + 1) % edges.Length] - edges[index];
				if (edge.LengthSquared() < 1e-8f) continue;
				var normal = edge.Orthogonal().Normalized();
				var (minimum, maximum) = Project(edges, normal);
				var (otherMinimum, otherMaximum) = Project(other, normal);
				if (otherMinimum - maximum >= gap || minimum - otherMaximum >= gap) return true;
			}
			return false;
		}

		static (float Minimum, float Maximum) Project(Vector2[] polygon, Vector2 axis)
		{
			float minimum = float.MaxValue, maximum = float.MinValue;
			foreach (var point in polygon)
			{
				float along = axis.Dot(point);
				minimum = Mathf.Min(minimum, along);
				maximum = Mathf.Max(maximum, along);
			}
			return (minimum, maximum);
		}
	}

	/// <summary>Extrudes a 2D XZ polygon vertically from 0 to <paramref name="height"/> as a convex prism.</summary>
	public static ConvexPolygonShape3D CreatePrism(Vector2[] polygon, float height)
	{
		if (polygon is not { Length: >= 3 }) return null;
		var points = new Vector3[polygon.Length * 2];
		for (int i = 0; i < polygon.Length; i++)
		{
			points[2 * i] = new Vector3(polygon[i].X, 0f, polygon[i].Y);
			points[2 * i + 1] = new Vector3(polygon[i].X, height, polygon[i].Y);
		}
		return new ConvexPolygonShape3D { Points = points };
	}

	/// <summary>A shape's extreme points in its own space: a hull's points, a box's corners, or any other shape's bounding corners.</summary>
	public static Vector3[] Points(Shape3D shape) => shape switch
	{
		ConvexPolygonShape3D convex => convex.Points,
		BoxShape3D box => Corners(new Aabb(-box.Size / 2, box.Size)).ToArray(),
		_ => Corners(shape.GetDebugMesh().GetAabb()).ToArray(),
	};

	/// <summary>A rectangle's outline, counter-clockwise from its minimum corner.</summary>
	public static Vector2[] Corners(Rect2 area) => [area.Position, new(area.End.X, area.Position.Y), area.End, new(area.Position.X, area.End.Y)];

	public static Rect2 Bounds(Vector2[] polygon)
	{
		var bounds = new Rect2(polygon[0], Vector2.Zero);
		foreach (var point in polygon) bounds = bounds.Expand(point);
		return bounds;
	}

	/// <summary>Every collision shape of a GridMap's cells, in the GridMap parent's space.</summary>
	public static IEnumerable<SolidOutline> FromGridMap(GridMap grid, Transform3D toParent, uint layers = BlockingLayers)
	{
		if (grid?.MeshLibrary == null || (grid.CollisionLayer & layers) == 0) yield break;
		bool isWall = grid.CollisionLayer == WallLayer;
		var cache = new Dictionary<(int Item, int Orientation), List<SolidOutline>>();
		var gridTransform = toParent * grid.Transform;
		foreach (Vector3I cell in grid.GetUsedCells())
		{
			int item = grid.GetCellItem(cell);
			int orientation = grid.GetCellItemOrientation(cell);
			var cellTransform = grid.GetCellTransform(cell);
			if (!cache.TryGetValue((item, orientation), out var localOutlines))
			{
				localOutlines = [];
				var orientedBasis = new Transform3D(gridTransform.Basis * cellTransform.Basis, Vector3.Zero);
				var shapes = grid.MeshLibrary.GetItemShapes(item);
				for (int index = 0; index + 1 < shapes.Count; index += 2)
				{
					if (shapes[index].AsGodotObject() is Shape3D shape)
					{
						localOutlines.Add(FromShape(shape, orientedBasis * shapes[index + 1].AsTransform3D()));
					}
				}
				cache[(item, orientation)] = localOutlines;
			}

			var shift = gridTransform * cellTransform.Origin;
			var shiftXZ = new Vector2(shift.X, shift.Z);
			foreach (var local in localOutlines)
			{
				var hull = new Vector2[local.Polygon.Length];
				for (int i = 0; i < hull.Length; i++) hull[i] = local.Polygon[i] + shiftXZ;
				yield return new SolidOutline(hull, local.Bottom + shift.Y, local.Top + shift.Y, isWall);
			}
		}
	}

	/// <summary>
	/// Static collision under <paramref name="root"/> (bodies and GridMaps). A door counts with its frame only: its open
	/// leaf lets actors through, and the shut leaf is a navigation gate (<see cref="ClearanceGrid.AddGate"/>). Bodies count
	/// when they collide on one of <paramref name="layers"/>. <paramref name="ignoreSecretDisguises"/> also omits the
	/// wall disguises of secret doors.
	/// </summary>
	public static IEnumerable<SolidOutline> FromStaticBodies(Node root, Transform3D toParent, uint layers = BlockingLayers,
		bool ignoreSecretDisguises = false)
	{
		var result = new List<SolidOutline>();
		var leaves = new HashSet<Node>();
		HashSet<Node> partitions = null;
		Collect(root, toParent, false);
		return result;

		void Collect(Node node, Transform3D transform, bool partition)
		{
			if (node.IsQueuedForDeletion() || leaves.Contains(node)) return;
			if (node is Door { Collision.Shape: not null } door) leaves.Add(door.Collision);
			if ((layers & PropsLayer) != 0 && node is Room room && room.StructuralProps.Count > 0)
			{
				partitions ??= [];
				foreach (var (part, _, _) in room.StructuralProps) partitions.Add(part);
			}
			partition |= partitions?.Contains(node) == true;
			if (node is GridMap grid)
			{
				if (ignoreSecretDisguises && grid.GetParent() is Door { Secret.IsSecret: true }) return;
				// GridMap.Transform is already part of transform here.
				result.AddRange(FromGridMap(grid, transform * grid.Transform.AffineInverse(), layers));
				return;
			}
			if (node is CollisionShape3D { Disabled: false, Shape: not null } collision && collision.GetParent() is StaticBody3D body)
			{
				uint layer = body.CollisionLayer;
				if ((layer & layers) != 0) result.Add(FromShape(collision.Shape, transform) with
				{
					IsWall = layer == WallLayer || (partition && (layer & PropsLayer) != 0),
				});
			}
			foreach (Node child in node.GetChildren())
				Collect(child, child is Node3D spatial ? transform * spatial.Transform : transform, partition);
		}
	}

	/// <summary>Zero inside a convex polygon (either winding), else the distance to its nearest edge. Pure math: grids call it per sample.</summary>
	public static float DistanceTo(Vector2[] polygon, Vector2 point)
	{
		if (polygon.Length == 1) return point.DistanceTo(polygon[0]);
		bool inside = polygon.Length >= 3;
		float sign = 0, best = float.MaxValue;
		for (int index = 0; index < polygon.Length; index++)
		{
			var a = polygon[index];
			var edge = polygon[(index + 1) % polygon.Length] - a;
			float lengthSquared = edge.LengthSquared();
			if (lengthSquared == 0) continue;
			var offset = point - a;
			float cross = edge.Cross(offset);
			if (cross != 0)
			{
				if (sign == 0) sign = Mathf.Sign(cross);
				else if (Mathf.Sign(cross) != sign) inside = false;
			}
			float along = Mathf.Clamp(offset.Dot(edge) / lengthSquared, 0, 1);
			best = Mathf.Min(best, (offset - edge * along).LengthSquared());
		}
		return inside ? 0 : Mathf.Sqrt(best);
	}

	private static IEnumerable<Vector3> Corners(Aabb box)
	{
		for (int corner = 0; corner < 8; corner++) yield return box.GetEndpoint(corner);
	}
}