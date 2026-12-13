using Godot;
using System;
using System.Collections.Generic;

public partial class StairsTrigger : Area3D
{
	private static readonly StringName StairsGroup = "stairs";

	public int stairs;
	private readonly HashSet<Node> _stairs = [];
	private Node3D _currentStairRoot;

	// Called when the node enters the scene tree for the first time.
	public override void _Ready()
	{
		GD.Print("Initialized StairsTrigger");
		BodyEntered += OnBodyEntered;
		BodyExited += OnBodyExited;
		AreaEntered += OnAreaEntered;
		AreaExited += OnAreaExited;
	}

	private void OnBodyEntered(Node body)
	{
		AddStairs(body);
	}

	private void OnBodyExited(Node body)
	{
		RemoveStairs(body);
	}

	private void OnAreaEntered(Area3D area)
	{
		AddStairs(area);
	}

	private void OnAreaExited(Area3D area)
	{
		RemoveStairs(area);
	}

	private void AddStairs(Node node)
	{
		if (node.IsInGroup(StairsGroup) && _stairs.Add(node))
		{
			stairs = _stairs.Count;
			RefreshCurrentStairRoot();
		}
	}

	private void RemoveStairs(Node node)
	{
		if (_stairs.Remove(node))
		{
			stairs = _stairs.Count;
			RefreshCurrentStairRoot();
		}
	}

	private void RefreshCurrentStairRoot()
	{
		foreach (Node node in _stairs)
		{
			if (!GodotObject.IsInstanceValid(node)) continue;
			if (FindStairRoot(node) is { } root)
			{
				_currentStairRoot = root;
				return;
			}
		}
		_currentStairRoot = null;
	}

	/// <summary>Returns the root node of the staircase the actor is currently standing on, or null.</summary>
	public Node3D GetCurrentStairRoot()
	{
		if (_currentStairRoot != null && !GodotObject.IsInstanceValid(_currentStairRoot))
		{
			RefreshCurrentStairRoot();
		}
		return _currentStairRoot;
	}

	/// <summary>Resolves both the staircase root and its <see cref="LevelTransitionTrigger"/> from a stair collider or trigger.</summary>
	public static bool TryFindStair(Node node, out Node3D stairRoot, out LevelTransitionTrigger trigger)
	{
		for (Node cur = node;
			cur != null && cur is not Level and not MapGenerator and not DebugArena and not Viewport;
			cur = cur.GetParent())
		{
			if (cur is LevelTransitionTrigger directTrigger)
			{
				stairRoot = directTrigger.GetParent() as Node3D;
				trigger = directTrigger;
				return stairRoot != null;
			}
			if (cur is Node3D root && FindTransitionTrigger(root) is { } found)
			{
				stairRoot = root;
				trigger = found;
				return true;
			}
		}
		stairRoot = null;
		trigger = null;
		return false;
	}

	/// <summary>Walks up from a stair collider or trigger to the staircase root that owns a <see cref="LevelTransitionTrigger"/>.</summary>
	public static Node3D FindStairRoot(Node node) => TryFindStair(node, out Node3D root, out _) ? root : null;

	/// <summary>Returns the direct <see cref="LevelTransitionTrigger"/> child of <paramref name="root"/>, if any.</summary>
	public static LevelTransitionTrigger FindTransitionTrigger(Node root)
	{
		if (root == null) return null;
		int count = root.GetChildCount();
		for (int i = 0; i < count; i++)
		{
			if (root.GetChild(i) is LevelTransitionTrigger trigger)
			{
				return trigger;
			}
		}
		return null;
	}

	/// <summary>Returns the walkable landing position at the base/top entry of <paramref name="stairRoot"/>, if present.</summary>
	public static Vector3? GetLandingPosition(Node stairRoot)
	{
		if (stairRoot == null) return null;
		int count = stairRoot.GetChildCount();
		for (int i = 0; i < count; i++)
		{
			if (stairRoot.GetChild(i) is PlayerSpawnPoint spawn)
			{
				return spawn.LandingPosition;
			}
		}
		return null;
	}
}
