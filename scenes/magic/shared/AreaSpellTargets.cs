using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Deterministic hostile actor capture shared by release-time area spells.</summary>
public static class AreaSpellTargets
{
	public const float MissileRange = 16.0f;
	public const float MissileAimingAngle = 55.0f;

	/// <summary>
	/// Horizontal radius of a target's body: a monster's own (<see cref="EnemyBase.BodyRadius"/>), else the hero's 0.5 m
	/// capsule. Every spell contact measures to this edge, so a big monster is reached from farther than a small one.
	/// </summary>
	public static float BodyRadius(Node3D target) => target is EnemyBase enemy ? enemy.BodyRadius : EnemyBase.DefaultBodyRadius;

	/// <summary>Flat distance from <paramref name="point"/> to the edge of <paramref name="target"/>'s body; negative inside it.</summary>
	public static float EdgeDistance(Node3D target, Vector3 point) => target.GlobalPosition.HorizontalDistanceTo(point) - BodyRadius(target);

	/// <summary>Whether <paramref name="target"/>'s body edge lies within <paramref name="radius"/> of <paramref name="point"/>.</summary>
	public static bool Reaches(Node3D target, Vector3 point, float radius) => EdgeDistance(target, point) <= radius;

	/// <summary>
	/// Hostile actors whose body edge lies within <paramref name="radius"/> of <paramref name="origin"/>, in node-path
	/// order, skipping <paramref name="exclude"/>.
	/// </summary>
	public static Node3D[] Capture(Node owner, Node3D caster, Vector3 origin, float radius, World3D world, HashSet<Node3D> exclude = null)
	{
		string group = caster.IsInGroup("player") ? "enemy"
			: caster.IsInGroup("enemy") || caster.IsInGroup("boss") ? "player" : null;
		if (group == null) return null;
		return owner.GetTree().GetNodesInGroup(group).OfType<Node3D>()
			.Where(target => target != caster && exclude?.Contains(target) != true && target is ICombatDamageable && target.IsInsideTree()
				&& target.GetWorld3D() == world && Reaches(target, origin, radius))
			.Distinct().OrderBy(target => target.GetPath().ToString(), StringComparer.Ordinal).ToArray();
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
	public static void Resolve(Node3D[] targets, World3D world, Vector3 origin, Vector3 facing,
		DamageContext contact, AttackStats hit, Func<bool> isActive, Action<Node3D, DamageResolution> afterContact = null)
	{
		foreach (var target in targets)
		{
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
