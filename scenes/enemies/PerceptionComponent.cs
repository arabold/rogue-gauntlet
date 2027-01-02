using Godot;
using System;
using System.Linq;

/// <summary>
/// Senses players on behalf of an enemy. Detection has two modes: a forward vision cone for
/// long-range "sight", and an omnidirectional close-range "hearing" radius. BOTH modes are gated by
/// an unobstructed line of sight, so a target in another room is never detected through a wall.
/// </summary>
/// <remarks>
/// This component only answers "what can I perceive"; acquiring, holding, and reacting to a target
/// is the behavior layer's job. Keep this split: see docs/level-design.md
/// "Enemy Detection (sight &amp; hearing)" for the authoritative behavior description and invariants.
/// </remarks>
public partial class PerceptionComponent : Node
{
	private CharacterBody3D _actor;
	private EnemyBehaviorProfile _profile;
	private RayCast3D _sightRay;
	private PhysicsRayQueryParameters3D _query;
	private readonly PhysicsIntersectRayResult3D _hit = new();

	/// <summary>
	/// Wires the component to the actor that perceives and the <see cref="RayCast3D"/> whose
	/// authored eye height the line-of-sight test casts from (kept where it is authored in the
	/// scene so inherited enemy scenes are not disturbed; this component only references it).
	/// </summary>
	public void Initialize(CharacterBody3D actor, EnemyBehaviorProfile profile, RayCast3D sightRay, bool hitFromInside)
	{
		_actor = actor;
		_profile = profile;
		_sightRay = sightRay;
		_query ??= new PhysicsRayQueryParameters3D();
		_query.Exclude = [actor.GetRid()];
		// A phasing actor must emerge from the wall before sight can stop its approach for an attack.
		_query.HitFromInside = hitFromInside;
	}

	/// <summary>
	/// Scans eligible opposing actors and returns the nearest one this enemy can currently detect, or
	/// null. Both detection modes require a clear line of sight so a target in another room is never
	/// acquired through a wall:
	/// <list type="bullet">
	/// <item>Sight: long range (up to DetectionRange) inside the forward vision cone, so
	/// the player can sneak past behind a normal enemy (possessed enemies scan 360° for former allies).</item>
	/// <item>Hearing: close range (DetectionRange * CloseDetectionRangeMultiplier), omnidirectional -
	/// facing is ignored, but the line-of-sight check is not.</item>
	/// </list>
	/// The <see cref="CanSee"/> term gates the whole expression on purpose; do not move it inside
	/// the cone branch or proximity alone would aggro through walls.
	/// </summary>
	/// <param name="isReachable">
	/// Predicate (supplied by the behavior layer) that rejects targets this body cannot walk to,
	/// so an enemy never locks onto a target it can never reach. Passed as a delegate so perception
	/// does not depend on the navigation component.
	/// </param>
	public Node3D FindVisibleTarget(Func<Node3D, bool> isReachable)
	{
		if (IsForgetful) return null;
		bool isPossessed = _actor is EnemyBase { IsPossessed: true };
		Node3D best = null;
		float rangeSq = _profile.DetectionRange * _profile.DetectionRange;
		float bestDistanceSq = float.PositiveInfinity;

		void Consider(Node3D candidate, bool ignoreCone)
		{
			float distanceSq = _actor.GlobalPosition.DistanceSquaredTo(candidate.GlobalPosition);
			if (distanceSq <= 0 || distanceSq > rangeSq || distanceSq >= bestDistanceSq) return;
			float distance = Mathf.Sqrt(distanceSq);
			bool isClose = distance < _profile.DetectionRange * _profile.CloseDetectionRangeMultiplier;
			// Reachability last: it is the costliest test and sizes shared navigation fields.
			if ((ignoreCone || isClose || IsWithinVisionCone(candidate)) && CanSee(candidate) && isReachable(candidate))
			{
				best = candidate;
				bestDistanceSq = distanceSq;
			}
		}

		if (!isPossessed)
		{
			foreach (Node node in GetTree().GetNodesInGroup(CombatAllegiance.PlayerGroup))
				// An invisible hero is neither seen nor heard.
				if (node is Player { IsDead: false } player && player.Invisibility?.IsInvisible != true) Consider(player, ignoreCone: false);
		}

		foreach (Node node in GetTree().GetNodesInGroup(CombatAllegiance.EnemyGroup))
		{
			if (node is not EnemyBase other || other == _actor || other.IsDead || other.IsConcealed) continue;
			if (other.IsPossessed == isPossessed) continue;
			Consider(other, ignoreCone: isPossessed);
		}

		return best;
	}

	/// <summary>
	/// True when <paramref name="node"/> lies inside the enemy's forward vision cone (within
	/// DetectionAngle of its facing direction). This gates long-range sight detection so the
	/// player can slip past behind an enemy; it does not test for occluding geometry.
	/// </summary>
	public bool CanPerceive(Node3D node)
	{
		if (_actor == null || _profile == null || _sightRay == null || IsForgetful) return false;
		float distance = _actor.GlobalPosition.DistanceTo(node.GlobalPosition);
		if (distance > _profile.DetectionRange) return false;
		if (distance >= _profile.DetectionRange * _profile.CloseDetectionRangeMultiplier && !IsWithinVisionCone(node)) return false;
		Vector3 eye = _sightRay.GlobalPosition;
		Vector3 to = new(node.GlobalPosition.X, eye.Y, node.GlobalPosition.Z);
		return HasLineOfSight(eye, to, 1 | 2 | 16, node);
	}

	private bool IsForgetful => _actor is EnemyBase { IsForgetful: true };

	private bool IsWithinVisionCone(Node3D node)
	{
		Vector3 direction = (node.GlobalPosition - _actor.GlobalPosition).Normalized();
		Vector3 forward = -_actor.GlobalTransform.Basis.Z;
		float angle = Mathf.RadToDeg(Mathf.Acos(forward.Normalized().Dot(direction)));
		return angle <= _profile.DetectionAngle;
	}

	/// <summary>
	/// True when nothing on the sight collision mask blocks a straight line between the enemy and
	/// <paramref name="node"/>. Walls sit on the mask, so a clear line means the two share an open
	/// space (the same room); this is what lets close-range "hearing" detection ignore facing
	/// without waking enemies through walls in adjacent rooms. It gates target <em>acquisition</em>
	/// only - chase retention is reachability-based and does not use this (see ChasingState).
	/// </summary>
	/// <remarks>
	/// IMPORTANT: the ray is cast at the SightRay's eye height (its authored Y, ~1.5), not between
	/// the body origins. Both the enemy and the player have their origin at floor level (y≈0) while
	/// their collision shapes sit at hip height, so a floor-level ray grazes the ground and the
	/// bases of walls/props and almost never reaches the target cleanly - it would report "no clear
	/// line" for everyone and enemies would never detect the player. Casting horizontally at eye
	/// height passes over the floor and reliably hits walls, closed doors, and the target's body.
	/// Do not revert this to <c>_actor.GlobalPosition</c> / <c>node.GlobalPosition</c> endpoints.
	/// </remarks>
	public bool CanSee(Node3D node)
	{
		// Raise both endpoints to the SightRay's authored world height so the line runs at eye
		// level over the floor rather than along it (see remarks above).
		float eyeHeight = _sightRay.GlobalPosition.Y;
		Vector3 from = new Vector3(_actor.GlobalPosition.X, eyeHeight, _actor.GlobalPosition.Z);
		Vector3 to = new Vector3(node.GlobalPosition.X, eyeHeight, node.GlobalPosition.Z);

		return HasLineOfSight(from, to, _sightRay.CollisionMask, node);
	}

	private bool HasLineOfSight(Vector3 from, Vector3 to, uint mask, Node3D node)
	{
		_query.From = from;
		_query.To = to;
		_query.CollisionMask = mask;
		// A tall or short actor can cast above/below the target body. An empty ray is still clear.
		return !_sightRay.GetWorld3D().DirectSpaceState.IntersectRayInto(_query, _hit) || _hit.Collider == node;
	}
}