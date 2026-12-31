using Godot;
using System;

/// <summary>Shared line-of-sight query, so interaction, pickup magnetism and hidden-object detection agree on what
/// blocks sight.</summary>
public static class WorldSight
{
	/// <summary>World (1) and walls (2): the dungeon's built structure, without the props standing in it.</summary>
	public const uint Structure = 1u | 2u;
	/// <summary>Structure and props (5): solid geometry that blocks sight and spawn placement.</summary>
	public const uint Blockers = Structure | 16u;
	/// <summary>Structure and the props that close a room off (partitions, shut doors), but no columns or furniture: what
	/// stops a tremor running through the ground.</summary>
	public const uint Walls = Structure | CollisionOutlines.PartitionLayer;
	/// <summary>How far aside <see cref="FirstHit"/> casts a missed ray again: well under any gap a shot should pass.</summary>
	private const float SeamNudge = .001f;

	/// <summary>
	/// Every caller runs on the main thread and reads the result before casting again, so one query and one result
	/// serve them all without allocating per cast.
	/// </summary>
	private static readonly PhysicsRayQueryParameters3D Query = new();
	private static readonly PhysicsIntersectRayResult3D Hit = new();

	/// <summary>
	/// Casts <paramref name="query"/>'s segment into <paramref name="hit"/>, as
	/// <see cref="PhysicsDirectSpaceState3D.IntersectRayInto"/> does. Wall pieces meet face to face, and the physics
	/// engine's rounding can leave a hairline between them that a ray lying exactly in their shared plane slips through,
	/// so a miss is cast again <see cref="SeamNudge"/> to the side. That leaves the query nudged.
	/// </summary>
	public static bool FirstHit(PhysicsDirectSpaceState3D space, PhysicsRayQueryParameters3D query, PhysicsIntersectRayResult3D hit)
	{
		if (space.IntersectRayInto(query, hit)) return true;
		Vector3 aside = (query.To - query.From).Cross(Vector3.Up).Normalized() * SeamNudge;
		if (aside == Vector3.Zero) return false;
		query.From += aside;
		query.To += aside;
		return space.IntersectRayInto(query, hit);
	}

	/// <summary>
	/// The first thing <paramref name="query"/> meets that is no low railing (<see cref="CollisionOutlines.RailingLayer"/>):
	/// what stops a blow. Leaves the railings it passed excluded from the query.
	/// </summary>
	public static bool FirstHitPastRailings(PhysicsDirectSpaceState3D space, PhysicsRayQueryParameters3D query, PhysicsIntersectRayResult3D hit)
	{
		while (space.IntersectRayInto(query, hit))
		{
			if (hit.Collider is not CollisionObject3D railing || (railing.CollisionLayer & CollisionOutlines.RailingLayer) == 0) return true;
			query.Exclude = [.. query.Exclude, railing.GetRid()];
		}
		return false;
	}

	/// <summary>True when a melee blow, or the eye of a monster waiting to strike one, passes from <paramref name="from"/>
	/// to <paramref name="to"/>: nothing on <paramref name="mask"/> stands between them but low railings.</summary>
	public static bool IsClearPastRailings(World3D world, Vector3 from, Vector3 to, uint mask = Blockers)
	{
		Aim(from, to, mask);
		bool blocked = FirstHitPastRailings(world.DirectSpaceState, Query, Hit);
		Query.Exclude = [];
		return !blocked;
	}

	/// <summary>True when nothing on <paramref name="mask"/> blocks the segment, or when <paramref name="acceptHit"/>
	/// recognizes the first hit (collider, position) as the target itself.</summary>
	public static bool IsClear(World3D world, Vector3 from, Vector3 to, Func<GodotObject, Vector3, bool> acceptHit = null, uint mask = Blockers)
	{
		Aim(from, to, mask);
		return !world.DirectSpaceState.IntersectRayInto(Query, Hit) || acceptHit?.Invoke(Hit.Collider, Hit.Position) == true;
	}

	/// <summary>Like <see cref="IsClear(World3D, Vector3, Vector3, Func{GodotObject, Vector3, bool}, uint)"/>, but
	/// <paramref name="target"/>'s own solid body, a nest's, does not hide it.</summary>
	public static bool IsClearTo(World3D world, Vector3 from, Vector3 to, Node3D target, uint mask = Blockers)
	{
		Aim(from, to, mask);
		return !world.DirectSpaceState.IntersectRayInto(Query, Hit) || Hit.Collider is Node body && (body == target || target.IsAncestorOf(body));
	}

	/// <summary>How far sight runs from <paramref name="from"/> along <paramref name="direction"/> before a blocker,
	/// up to <paramref name="maxDistance"/>: where a shot down that line stops.</summary>
	public static float ClearDistance(World3D world, Vector3 from, Vector3 direction, float maxDistance)
	{
		Aim(from, from + direction.Normalized() * maxDistance, Blockers);
		return FirstHit(world.DirectSpaceState, Query, Hit) ? from.DistanceTo(Hit.Position) : maxDistance;
	}

	/// <summary>The floor within <paramref name="depth"/> metres under <paramref name="from"/>; null over a pit or open water.</summary>
	public static Vector3? FloorBelow(World3D world, Vector3 from, float depth)
	{
		Aim(from, from + Vector3.Down * depth, Structure);
		return world.DirectSpaceState.IntersectRayInto(Query, Hit) ? Hit.Position : null;
	}

	/// <summary>True when <paramref name="collider"/> is an upright structural surface (wall, not floor or prop).</summary>
	public static bool IsWall(Rid collider, Vector3 normal) =>
		collider.IsValid && Mathf.Abs(normal.Y) < .5f && (PhysicsServer3D.BodyGetCollisionLayer(collider) & Structure) != 0;

	/// <summary>Points the shared query; nothing else on it ever changes, so it casts as a freshly created one would.</summary>
	private static void Aim(Vector3 from, Vector3 to, uint mask)
	{
		Query.From = from;
		Query.To = to;
		Query.CollisionMask = mask;
	}
}