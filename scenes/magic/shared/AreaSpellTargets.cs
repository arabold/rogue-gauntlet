using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Deterministic hostile actor capture shared by release-time area spells.</summary>
public static class AreaSpellTargets
{
	public const float MissileRange = 16.0f;
	public const float MissileAimingAngle = 55.0f;

	/// <summary>A target's own <see cref="ICombatTarget.BodyRadius"/>, else the hero's 0.5 m capsule. Every spell contact measures to this edge.</summary>
	public static float BodyRadius(Node3D target) => (target as ICombatTarget)?.BodyRadius ?? EnemyBase.DefaultBodyRadius;

	/// <summary>Flat distance from <paramref name="point"/> to the edge of <paramref name="target"/>'s body; negative inside it.</summary>
	public static float EdgeDistance(Node3D target, Vector3 point) => target.GlobalPosition.HorizontalDistanceTo(point) - BodyRadius(target);

	/// <summary>Whether <paramref name="target"/>'s body edge lies within <paramref name="radius"/> of <paramref name="point"/>.</summary>
	public static bool Reaches(Node3D target, Vector3 point, float radius) => EdgeDistance(target, point) <= radius;

	private static readonly Comparison<Node3D> ByNodePath = (a, b) => string.CompareOrdinal(a.GetPath().ToString(), b.GetPath().ToString());

	/// <summary>Whether a ground-borne contact skips <paramref name="target"/> because it flies (<see cref="NavigationLayer.Air"/>).</summary>
	public static bool IsGroundExcluded(Node3D target, bool groundBorne) => groundBorne && target is EnemyBase { IsFlying: true };

	/// <summary>
	/// Living actors on the other side from <paramref name="caster"/> (<see cref="CombatAllegiance"/>) whose body edge lies
	/// within <paramref name="radius"/> of <paramref name="origin"/>, in node-path order, skipping <paramref name="exclude"/>;
	/// null for a caster on neither side.
	/// </summary>
	public static Node3D[] Capture(Node owner, Node3D caster, Vector3 origin, float radius, World3D world, HashSet<Node3D> exclude = null,
		bool groundBorne = false)
	{
		if (!CombatAllegiance.IsPlayerAllied(caster) && !CombatAllegiance.IsMonsterHostile(caster)) return null;
		var results = new List<Node3D>();
		CaptureInto(owner, caster, origin, radius, world, results, exclude, groundBorne);
		return [.. results];
	}

	/// <summary><see cref="Capture"/> into a list the caller reuses, for a field that captures every tick.</summary>
	public static void CaptureInto(Node owner, Node3D caster, Vector3 origin, float radius, World3D world, List<Node3D> results,
		HashSet<Node3D> exclude = null, bool groundBorne = false)
	{
		CombatAllegiance.CollectHostileCandidates(owner?.GetTree(), caster, results);
		FilterCaptured(origin, radius, world, results, exclude, groundBorne);
	}

	/// <summary>Side-captured overload of <see cref="CaptureInto"/> for world-owned fields that may outlive their caster.</summary>
	public static void CaptureInto(Node owner, bool playerAllied, Vector3 origin, float radius, World3D world, List<Node3D> results,
		Node excluded = null, bool groundBorne = false)
	{
		CombatAllegiance.CollectHostileCandidates(owner?.GetTree(), playerAllied, results, excluded);
		FilterCaptured(origin, radius, world, results, null, groundBorne);
	}

	private static void FilterCaptured(Vector3 origin, float radius, World3D world, List<Node3D> results,
		HashSet<Node3D> exclude, bool groundBorne)
	{
		for (int i = results.Count - 1; i >= 0; i--)
		{
			var target = results[i];
			if (exclude?.Contains(target) == true || IsGroundExcluded(target, groundBorne)
				|| target is not ICombatDamageable || !AttackController.IsLivingTarget(target)
				|| target.GetWorld3D() != world || !Reaches(target, origin, radius))
				results.RemoveAt(i);
		}
		SortDeterministically(results);
	}

	/// <summary>Orders <paramref name="results"/> by node path, so contacts land in the same order on every run.</summary>
	public static void SortDeterministically(List<Node3D> results)
	{
		if (results.Count > 1) results.Sort(ByNodePath);
	}

	/// <summary>Up to <paramref name="maxCount"/> eligible targets, nearest first (then by node path).</summary>
	public static List<Node3D> NearestEligible(IEnumerable<Node3D> candidates, World3D world, Vector3 origin, int maxCount,
		Func<Node3D, bool> predicate = null) =>
		[.. candidates.Where(target => IsEligible(target, world, origin) && predicate?.Invoke(target) != false)
			.OrderBy(AttackController.IsLastResort).ThenBy(target => target.GlobalPosition.HorizontalDistanceTo(origin)).ThenBy(target => target.GetPath().ToString(), StringComparer.Ordinal)
			.Take(maxCount)];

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
			int c = AttackController.IsLastResort(a.Target).CompareTo(AttackController.IsLastResort(b.Target));
			if (c == 0) c = a.Angle.CompareTo(b.Angle);
			return c != 0 ? c : a.Dist.CompareTo(b.Dist);
		});
		var result = new List<Node3D>(list.Count);
		for (int i = 0; i < list.Count; i++) result.Add(list[i].Target);
		return result;
	}

	/// <summary>A targetable (<see cref="AttackController.IsTargetable"/>), visible target a seeking spell may pick.</summary>
	public static bool IsEligible(Node3D target, World3D world, Vector3 origin) =>
		AttackController.IsTargetable(target) && IsVisible(target, world, origin);

	/// <summary>Whether nothing on the <paramref name="cover"/> layers but the target itself, as a solid nest is, stands
	/// between <paramref name="origin"/> and <paramref name="target"/>.</summary>
	public static bool IsVisible(Node3D target, World3D world, Vector3 origin, uint cover = WorldSight.Blockers) =>
		GodotObject.IsInstanceValid(target) && target.IsInsideTree() && target.GetWorld3D() == world
		&& WorldSight.IsClear(world, origin + Vector3.Up, target.GlobalPosition + Vector3.Up,
			target is StaticBody3D ? IsHitOn(target) : null, cover);

	private static Func<GodotObject, Vector3, bool> IsHitOn(Node3D target) => (collider, _) => collider == target;

	/// <summary>Only a damaging hit leaves a burst. Use its identity for variation without advancing combat randomness.</summary>
	public static void ResolveContact(Node3D target, in DamageContext contact, WorldEffectDefinition hitBurst)
	{
		var result = ((ICombatDamageable)target).ResolveDamage(in contact);
		if (hitBurst == null || result.Amount <= 0 || !GodotObject.IsInstanceValid(target)) return;
		WorldEffectHost.Of(target)?.PlayBurst(hitBurst, (uint)(contact.ExecutionId.Sequence ^ target.GetInstanceId()));
	}

	/// <summary>
	/// Resolve each visible captured target once, rolling <paramref name="hit"/> per target as a projectile's splash
	/// does, and stopping immediately when the caller invalidates the cast. <paramref name="facing"/> is the cast's flat
	/// facing, the push direction for a target right at the origin.
	/// </summary>
	public static void Resolve(IReadOnlyList<Node3D> targets, World3D world, Vector3 origin, Vector3 facing,
		DamageContext contact, AttackStats hit, Func<bool> isActive, Action<Node3D> afterContact = null, WorldEffectDefinition hitBurst = null,
		uint cover = WorldSight.Blockers)
	{
		for (int i = 0; i < targets.Count; i++)
		{
			var target = targets[i];
			if (!isActive()) break;
			if (!IsVisible(target, world, origin, cover)) continue;
			Vector3 direction = target.GlobalPosition - origin; direction.Y = 0;
			if (direction.LengthSquared() < .0001f) direction = facing;
			var (amount, critical) = hit.Roll(contact.Random);
			var directed = contact with { IncomingDirection = direction.Normalized(), Amount = amount, Critical = critical };
			ResolveContact(target, in directed, hitBurst);
			if (!isActive()) break;
			afterContact?.Invoke(target);
		}
	}
}