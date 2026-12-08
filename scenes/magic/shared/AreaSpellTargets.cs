using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Deterministic hostile actor capture shared by release-time area spells.</summary>
public static class AreaSpellTargets
{
	public const float MissileRange = 16.0f;
	public const float MissileAimingAngle = 55.0f;
	public const float MissileSpreadAngle = 60.0f;

	private static readonly Comparison<Node3D> ByNodePath = (a, b) =>
		string.CompareOrdinal(a.GetPath().ToString(), b.GetPath().ToString());

	/// <summary>Hostile actors within <paramref name="radius"/> of <paramref name="origin"/>, in node-path order, skipping <paramref name="exclude"/>.</summary>
	public static Node3D[] Capture(Node owner, Node3D caster, Vector3 origin, float radius, World3D world, HashSet<Node3D> exclude = null)
	{
		if (!CombatAllegiance.IsPlayerAllied(caster) && !CombatAllegiance.IsMonsterHostile(caster)) return null;
		var results = new List<Node3D>();
		CaptureInto(owner, caster, origin, radius, world, results, exclude);
		return results.ToArray();
	}

	/// <summary>Populates <paramref name="results"/> with hostile actors within <paramref name="radius"/> in node-path order without LINQ allocations.</summary>
	public static void CaptureInto(Node owner, Node3D caster, Vector3 origin, float radius, World3D world, List<Node3D> results,
		HashSet<Node3D> exclude = null)
	{
		CombatAllegiance.CollectHostileCandidates(owner?.GetTree(), caster, results);
		float radiusSq = radius * radius;
		for (int i = results.Count - 1; i >= 0; i--)
		{
			var target = results[i];
			if (exclude?.Contains(target) == true || target is not ICombatDamageable || !target.IsInsideTree()
				|| target.GetWorld3D() != world || target.GlobalPosition.DistanceSquaredTo(origin) > radiusSq)
				results.RemoveAt(i);
		}
		if (results.Count > 1) results.Sort(ByNodePath);
	}

	/// <summary>Sorts <paramref name="results"/> deterministically by node path when more than one target is present.</summary>
	public static void SortDeterministically(List<Node3D> results)
	{
		if (results.Count > 1) results.Sort(ByNodePath);
	}

	/// <summary>Selects up to <paramref name="maxCount"/> eligible targets ordered by horizontal distance from <paramref name="origin"/>, then node path.</summary>
	public static List<Node3D> NearestEligible(IEnumerable<Node3D> candidates, World3D world, Vector3 origin, int maxCount,
		Func<Node3D, bool> predicate = null)
	{
		var list = new List<(Node3D Target, float DistSq)>();
		foreach (var target in candidates)
		{
			if (!IsEligible(target, world, origin) || (predicate != null && !predicate(target))) continue;
			float dx = target.GlobalPosition.X - origin.X;
			float dz = target.GlobalPosition.Z - origin.Z;
			list.Add((target, dx * dx + dz * dz));
		}
		list.Sort((a, b) =>
		{
			int c = a.DistSq.CompareTo(b.DistSq);
			return c != 0 ? c : string.CompareOrdinal(a.Target.GetPath().ToString(), b.Target.GetPath().ToString());
		});
		int take = Mathf.Min(maxCount, list.Count);
		var result = new List<Node3D>(take);
		for (int i = 0; i < take; i++) result.Add(list[i].Target);
		return result;
	}

	/// <summary>
	/// Filters and sorts candidate targets within <paramref name="aimingAngle"/> degrees of <paramref name="facing"/>,
	/// ordered by horizontal angle from facing (closest to center line first), then horizontal distance.
	/// </summary>
	public static List<Node3D> FilterForward(IEnumerable<Node3D> candidates, Vector3 origin, Vector3 facing, float aimingAngle, World3D world)
	{
		var list = new List<(Node3D Target, float Angle, float Dist)>();
		foreach (var target in candidates)
		{
			if (!IsEligible(target, world, origin)) continue;
			float angle = facing.HorizontalAngleTo(target.GlobalPosition - origin);
			if (angle <= aimingAngle)
				list.Add((target, angle, origin.HorizontalDistanceTo(target.GlobalPosition)));
		}
		list.Sort((a, b) =>
		{
			int c = a.Angle.CompareTo(b.Angle);
			return c != 0 ? c : a.Dist.CompareTo(b.Dist);
		});
		var result = new List<Node3D>(list.Count);
		for (int i = 0; i < list.Count; i++) result.Add(list[i].Target);
		return result;
	}

	/// <summary>A targetable (<see cref="AttackController.IsTargetable"/>), visible target a seeking spell may pick.</summary>
	public static bool IsEligible(Node3D target, World3D world, Vector3 origin) =>
		AttackController.IsTargetable(target) && IsVisible(target, world, origin);

	public static bool IsVisible(Node3D target, World3D world, Vector3 origin) =>
		GodotObject.IsInstanceValid(target) && target.IsInsideTree() && target.GetWorld3D() == world
		&& WorldSight.IsClear(world, origin + Vector3.Up, target.GlobalPosition + Vector3.Up);

	/// <summary>
	/// Resolve each visible captured target once, rolling <paramref name="hit"/> per target as a projectile's splash
	/// does, and stopping immediately when the caller invalidates the cast. <paramref name="facing"/> is the cast's flat
	/// facing, the push direction for a target right at the origin.
	/// </summary>
	public static void Resolve(IReadOnlyList<Node3D> targets, World3D world, Vector3 origin, Vector3 facing,
		DamageContext contact, AttackStats hit, Func<bool> isActive, Action<Node3D, DamageResolution> afterContact = null)
	{
		for (int i = 0; i < targets.Count; i++)
		{
			var target = targets[i];
			if (!isActive()) break;
			if (!IsVisible(target, world, origin)) continue;
			Vector3 direction = target.GlobalPosition - origin; direction.Y = 0;
			if (direction.LengthSquared() < .0001f) direction = facing;
			var (amount, critical) = hit.Roll(contact.Random);
			var directed = contact with { IncomingDirection = direction.Normalized(), Amount = amount, Critical = critical };
			var result = ((ICombatDamageable)target).ResolveDamage(in directed);
			if (!isActive()) break;
			afterContact?.Invoke(target, result);
		}
	}
}
