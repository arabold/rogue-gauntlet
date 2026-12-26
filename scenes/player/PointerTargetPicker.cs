using System.Collections.Generic;
using Godot;

/// <summary>
/// Resolves hovered and clickable world targets (enemies, interactives, doors, stairs) under the cursor ray
/// with fog-of-war visibility checks and pre-allocated physics queries.
/// </summary>
internal sealed class PointerTargetPicker
{
	private static readonly StringName DoorGroup = "door";
	private static readonly StringName PropGroup = "prop";

	private readonly Player _player;
	private readonly Level _level;
	private readonly ExplorationVisibility _exploration;
	private readonly List<Node3D> _hostileBuffer = [];
	private readonly Godot.Collections.Array<Rid> _rayExclude = [];
	private readonly Godot.Collections.Array<Rid> _interactiveRayExclude = [];
	private readonly PhysicsIntersectRayResult3D _rayHit = new();
	private readonly PhysicsIntersectShapeResult3D _shapeHits = new() { MaxIntersections = 16 };

	private readonly PhysicsRayQueryParameters3D _enemyRayQuery = new()
	{
		CollisionMask = CombatAllegiance.EnemyHurtboxMask,
		CollideWithAreas = true,
		CollideWithBodies = true,
	};
	private readonly PhysicsRayQueryParameters3D _interactiveRayQuery = new()
	{
		CollisionMask = CollisionOutlines.WallLayer | CollisionOutlines.PropsLayer,
		CollideWithAreas = true,
		CollideWithBodies = true,
	};
	private readonly SphereShape3D _interactivePickShape = new();
	private readonly PhysicsShapeQueryParameters3D _interactiveShapeQuery = new()
	{
		CollisionMask = CollisionOutlines.PropsLayer,
		CollideWithAreas = true,
		CollideWithBodies = true,
	};
	private readonly PhysicsRayQueryParameters3D _stairsRayQuery = new()
	{
		CollisionMask = WorldSight.Blockers,
		CollideWithAreas = false,
		CollideWithBodies = true,
	};

	public PointerTargetPicker(Node context, Player player, Level level, float interactivePickMargin)
	{
		_player = player;
		_level = level;
		_exploration = new ExplorationVisibility(context);

		if (_player != null)
		{
			_rayExclude.Add(_player.GetRid());
			_enemyRayQuery.Exclude = _rayExclude;
			_interactiveRayQuery.Exclude = _rayExclude;
			_interactiveShapeQuery.Exclude = _rayExclude;
			_stairsRayQuery.Exclude = _rayExclude;
		}

		_interactivePickShape.Radius = interactivePickMargin;
		_interactiveShapeQuery.Shape = _interactivePickShape;
	}

	public Node3D PickEnemy(
		PhysicsDirectSpaceState3D space,
		Vector3 rayOrigin,
		Vector3 rayDir,
		bool hasCursorAim,
		Vector3 cursorGroundPoint,
		float enemyPickMargin)
	{
		_enemyRayQuery.From = rayOrigin;
		_enemyRayQuery.To = rayOrigin + rayDir * 120f;
		if (space.IntersectRayInto(_enemyRayQuery, _rayHit) && _rayHit.Collider is Node hitNode)
		{
			Node3D candidate = ResolveEnemyNode(hitNode);
			if (IsPickableEnemy(candidate)) return candidate;
		}

		if (!hasCursorAim) return null;

		CombatAllegiance.CollectHostileCandidates(_player.GetTree(), _player, _hostileBuffer);
		Node3D best = null;
		float bestDist = float.MaxValue;
		foreach (Node3D candidate in _hostileBuffer)
		{
			float limit = AreaSpellTargets.BodyRadius(candidate) + enemyPickMargin;
			float dist = candidate.GlobalPosition.HorizontalDistanceTo(cursorGroundPoint);
			if (dist > limit || dist >= bestDist) continue;
			if (!IsPickableEnemy(candidate)) continue;
			best = candidate;
			bestDist = dist;
		}
		return best;
	}

	public IInteractionTarget PickInteractive(
		PhysicsDirectSpaceState3D space,
		Vector3 rayOrigin,
		Vector3 rayDir,
		bool hasCursorAim,
		Vector3 cursorGroundPoint,
		float interactivePickMargin)
	{
		_interactiveRayQuery.From = rayOrigin;
		_interactiveRayQuery.To = rayOrigin + rayDir * 120f;
		float maxRayDist = 120f;
		bool usingExpandedExclude = false;

		try
		{
			for (int step = 0; step < 4; step++)
			{
				if (!space.IntersectRayInto(_interactiveRayQuery, _rayHit) || _rayHit.Collider is not Node hitNode) break;

				IInteractionTarget direct = ResolveInteractiveTarget(hitNode);
				if (IsPickableInteractive(direct)) return direct;

				// Stop on wall occluders or non-pickable interactives so nothing behind walls gets picked.
				if (direct != null || (hitNode is CollisionObject3D col && (col.CollisionLayer & CollisionOutlines.WallLayer) != 0))
				{
					maxRayDist = rayOrigin.DistanceTo(_rayHit.Position);
					break;
				}

				Rid hitRid = _rayHit.ColliderRid;
				if (!hitRid.IsValid) break;
				if (!usingExpandedExclude)
				{
					usingExpandedExclude = true;
					_interactiveRayExclude.Clear();
					for (int i = 0; i < _rayExclude.Count; i++)
					{
						_interactiveRayExclude.Add(_rayExclude[i]);
					}
					_interactiveRayQuery.Exclude = _interactiveRayExclude;
				}
				_interactiveRayExclude.Add(hitRid);
			}
		}
		finally
		{
			if (usingExpandedExclude)
			{
				_interactiveRayQuery.Exclude = _rayExclude;
			}
		}

		IInteractionTarget leafDoor = PickDoorByLeafRay(rayOrigin, rayDir, maxRayDist);
		if (leafDoor != null) return leafDoor;

		if (!hasCursorAim) return null;

		_interactivePickShape.Radius = interactivePickMargin;
		_interactiveShapeQuery.Transform = new Transform3D(Basis.Identity, cursorGroundPoint + Vector3.Up * 1.0f);

		IInteractionTarget best = null;
		float bestDist = float.MaxValue;
		if (space.IntersectShapeInto(_interactiveShapeQuery, _shapeHits))
		{
			int count = _shapeHits.GetIntersectionCount();
			for (int i = 0; i < count; i++)
			{
				if (_shapeHits.GetCollider(i) is not Node node) continue;
				IInteractionTarget candidate = ResolveInteractiveTarget(node);
				if (!IsPickableInteractive(candidate)) continue;
				float dist = candidate.TargetNode.GlobalPosition.HorizontalDistanceTo(cursorGroundPoint);
				if (dist < bestDist)
				{
					best = candidate;
					bestDist = dist;
				}
			}
		}
		return best;
	}

	public LevelTransitionTrigger PickStairs(PhysicsDirectSpaceState3D space, Vector3 rayOrigin, Vector3 rayDir)
	{
		_stairsRayQuery.From = rayOrigin;
		_stairsRayQuery.To = rayOrigin + rayDir * 120f;
		if (space.IntersectRayInto(_stairsRayQuery, _rayHit)
			&& _rayHit.Collider is Node hitNode
			&& StairsTrigger.TryFindStair(hitNode, out _, out LevelTransitionTrigger trigger)
			&& IsPickableStairs(trigger))
		{
			return trigger;
		}
		return null;
	}

	public bool IsPickableStairs(LevelTransitionTrigger trigger)
	{
		if (_player == null || trigger == null || !GodotObject.IsInstanceValid(trigger) || !trigger.IsInsideTree())
		{
			return false;
		}
		if (_exploration != null)
		{
			Vector3? landing = StairsTrigger.GetLandingPosition(StairsTrigger.FindStairRoot(trigger));
			bool revealed = _exploration.IsRevealed(trigger.GlobalPosition)
				|| (landing.HasValue && _exploration.IsRevealed(landing.Value));
			if (!revealed) return false;
		}
		return true;
	}

	public bool IsPickableEnemy(Node3D candidate)
	{
		if (_player == null || !AttackController.IsLivingTarget(candidate)) return false;
		if (!CombatAllegiance.AreHostile(_player, candidate)) return false;
		if (candidate is IHideable { IsHiddenFromHero: true }) return false;
		return _exploration?.IsRevealed(candidate.GlobalPosition) != false;
	}

	public bool IsPickableInteractive(IInteractionTarget target)
	{
		if (_player == null || target == null || !target.IsInteractive || !GodotObject.IsInstanceValid(target.TargetNode))
		{
			return false;
		}
		if (_exploration != null)
		{
			Door door = ResolveDoor(target);
			bool revealed = door != null
				? _exploration.IsRevealed(door) || _exploration.IsRevealed(target.TargetNode.GlobalPosition)
				: _exploration.IsRevealed(target.TargetNode.GlobalPosition);
			if (!revealed) return false;
		}
		return target.GetOffer(_player.InteractionContext).IsValid;
	}

	public static Door ResolveDoor(IInteractionTarget target) => target?.TargetNode switch
	{
		Door door => door,
		InteractiveComponent ic => ic.GetParent() as Door,
		_ => null,
	};

	private IInteractionTarget PickDoorByLeafRay(Vector3 rayOrigin, Vector3 rayDir, float maxRayDist)
	{
		IInteractionTarget best = null;
		float bestDist = maxRayDist + 0.15f;

		if (_level?.Floor != null)
		{
			IReadOnlyList<Door> gates = _level.Floor.NavigationGates;
			for (int i = 0; i < gates.Count; i++)
			{
				EvaluateDoor(gates[i], rayOrigin, rayDir, ref best, ref bestDist);
			}
			return best;
		}

		SceneTree tree = _player?.GetTree();
		if (tree == null) return null;
		foreach (Node node in tree.GetNodesInGroup(DoorGroup))
		{
			if (node is Door door)
			{
				EvaluateDoor(door, rayOrigin, rayDir, ref best, ref bestDist);
			}
		}
		return best;
	}

	private void EvaluateDoor(Door door, Vector3 rayOrigin, Vector3 rayDir, ref IInteractionTarget best, ref float bestDist)
	{
		if (!GodotObject.IsInstanceValid(door) || door.Interactive == null) return;
		if ((door.GlobalPosition - rayOrigin).Cross(rayDir).LengthSquared() > 25f) return;
		EvaluateDoorLeaf(door, door.Leaf, rayOrigin, rayDir, ref best, ref bestDist);
		EvaluateDoorLeaf(door, door.SecondLeaf, rayOrigin, rayDir, ref best, ref bestDist);
	}

	private void EvaluateDoorLeaf(Door door, MeshInstance3D leaf, Vector3 rayOrigin, Vector3 rayDir, ref IInteractionTarget best, ref float bestDist)
	{
		if (leaf?.IsVisibleInTree() != true) return;

		Transform3D inv = leaf.GlobalTransform.AffineInverse();
		Vector3 localOrigin = inv * rayOrigin;
		Vector3 localDir = inv.Basis * rayDir;
		Aabb aabb = leaf.GetAabb().Grow(0.15f);
		if (!TryIntersectAabbRay(aabb, localOrigin, localDir, out Vector3 localHit)) return;

		float worldDist = rayOrigin.DistanceTo(leaf.GlobalTransform * localHit);
		if (worldDist <= bestDist && IsPickableInteractive(door.Interactive))
		{
			best = door.Interactive;
			bestDist = worldDist;
		}
	}

	private static bool TryIntersectAabbRay(Aabb box, Vector3 origin, Vector3 dir, out Vector3 hit)
	{
		Vector3 min = box.Position;
		Vector3 max = box.End;
		float tMin = 0f;
		float tMax = float.MaxValue;

		for (int axis = 0; axis < 3; axis++)
		{
			float o = origin[axis];
			float d = dir[axis];
			if (Mathf.Abs(d) < 1e-6f)
			{
				if (o < min[axis] || o > max[axis])
				{
					hit = Vector3.Zero;
					return false;
				}
				continue;
			}

			float invD = 1f / d;
			float t1 = (min[axis] - o) * invD;
			float t2 = (max[axis] - o) * invD;
			if (t1 > t2) (t1, t2) = (t2, t1);
			tMin = Mathf.Max(tMin, t1);
			tMax = Mathf.Min(tMax, t2);
			if (tMin > tMax)
			{
				hit = Vector3.Zero;
				return false;
			}
		}

		hit = origin + dir * tMin;
		return true;
	}

	private static Node3D ResolveEnemyNode(Node node)
	{
		for (Node cur = node; cur != null && cur is not Level and not MapGenerator and not DebugArena and not Viewport; cur = cur.GetParent())
		{
			if (cur is EnemyBase enemy) return enemy;
			if (cur is Node3D node3D && (cur.IsInGroup(CombatAllegiance.EnemyGroup) || cur.IsInGroup(CombatAllegiance.DamageableGroup)))
			{
				return node3D;
			}
		}
		return null;
	}

	private static IInteractionTarget ResolveInteractiveTarget(Node node)
	{
		for (Node cur = node; cur != null && cur is not Level and not MapGenerator and not DebugArena and not Viewport; cur = cur.GetParent())
		{
			if (cur is IInteractionTarget target) return target;
			if (cur.IsInGroup(PropGroup))
			{
				int count = cur.GetChildCount();
				for (int i = 0; i < count; i++)
				{
					if (cur.GetChild(i) is IInteractionTarget childTarget) return childTarget;
				}
			}
		}
		return null;
	}
}