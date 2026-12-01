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
	/// <summary>How far aside <see cref="FirstHit"/> casts a missed ray again: well under any gap a shot should pass.</summary>
	private const float SeamNudge = .001f;

	/// <summary>
	/// The first hit on <paramref name="query"/>'s segment, as <see cref="PhysicsDirectSpaceState3D.IntersectRay"/> reports
	/// it. Wall pieces meet face to face, and the physics engine's rounding can leave a hairline between them that a ray
	/// lying exactly in their shared plane slips through, so a miss is cast again <see cref="SeamNudge"/> to the side.
	/// That leaves the query nudged.
	/// </summary>
	public static Godot.Collections.Dictionary FirstHit(PhysicsDirectSpaceState3D space, PhysicsRayQueryParameters3D query)
	{
		var hit = space.IntersectRay(query);
		if (hit.Count > 0) return hit;
		Vector3 aside = (query.To - query.From).Cross(Vector3.Up).Normalized() * SeamNudge;
		if (aside == Vector3.Zero) return hit;
		query.From += aside;
		query.To += aside;
		return space.IntersectRay(query);
	}

	/// <summary>True when nothing on <paramref name="mask"/> blocks the segment, or when <paramref name="acceptHit"/>
	/// recognizes the first hit (collider, position) as the target itself.</summary>
	public static bool IsClear(World3D world, Vector3 from, Vector3 to, Func<GodotObject, Vector3, bool> acceptHit = null, uint mask = Blockers)
	{
		var hit = world.DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(from, to, mask));
		return hit.Count == 0 || acceptHit?.Invoke(hit["collider"].AsGodotObject(), hit["position"].AsVector3()) == true;
	}

	/// <summary>How far sight runs from <paramref name="from"/> along <paramref name="direction"/> before a blocker,
	/// up to <paramref name="maxDistance"/>: where a shot down that line stops.</summary>
	public static float ClearDistance(World3D world, Vector3 from, Vector3 direction, float maxDistance)
	{
		Vector3 to = from + direction.Normalized() * maxDistance;
		var hit = FirstHit(world.DirectSpaceState, PhysicsRayQueryParameters3D.Create(from, to, Blockers));
		return hit.Count == 0 ? maxDistance : from.DistanceTo(hit["position"].AsVector3());
	}
}