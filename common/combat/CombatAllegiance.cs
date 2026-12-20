using Godot;
using System.Collections.Generic;

/// <summary>
/// Shared combat allegiance rules, group names, and physics hurtbox masks separating player-allied actors
/// (the hero and possessed enemies) from hostile monsters.
/// </summary>
public static class CombatAllegiance
{
	public static readonly StringName PlayerGroup = "player";
	public static readonly StringName EnemyGroup = "enemy";
	public static readonly StringName BossGroup = "boss";
	public static readonly StringName DamageableGroup = "damageable";
	public static readonly StringName TrapGroup = "trap";

	public const uint PlayerHurtboxMask = 4;
	public const uint EnemyHurtboxMask = 8;

	/// <summary>True when <paramref name="node"/> fights on the player's side (the player or a possessed enemy).</summary>
	public static bool IsPlayerAllied(Node node) =>
		GodotObject.IsInstanceValid(node)
		&& (node is EnemyBase enemy ? enemy.IsPossessed : node.IsInGroup(PlayerGroup));

	/// <summary>True when <paramref name="node"/> fights on the dungeon monsters' side.</summary>
	public static bool IsMonsterHostile(Node node) =>
		GodotObject.IsInstanceValid(node)
		&& (node is EnemyBase enemy
			? !enemy.IsPossessed
			: node.IsInGroup(EnemyGroup) || node.IsInGroup(BossGroup));

	/// <summary>True when <paramref name="a"/> and <paramref name="b"/> belong to opposing combat sides.</summary>
	public static bool AreHostile(Node a, Node b)
	{
		if (!GodotObject.IsInstanceValid(a) || !GodotObject.IsInstanceValid(b) || ReferenceEquals(a, b))
			return false;
		return (IsPlayerAllied(a) && IsMonsterHostile(b)) || (IsMonsterHostile(a) && IsPlayerAllied(b));
	}

	/// <summary>True when <paramref name="a"/> and <paramref name="b"/> fight on the same side; a node on neither side has no allies.</summary>
	public static bool AreAllied(Node a, Node b) =>
		(IsPlayerAllied(a) && IsPlayerAllied(b)) || (IsMonsterHostile(a) && IsMonsterHostile(b));

	/// <summary>Appends every living-group opposing <see cref="Node3D"/> candidate for <paramref name="actor"/> into <paramref name="results"/> without LINQ allocations.</summary>
	public static void CollectHostileCandidates(SceneTree tree, Node actor, List<Node3D> results)
	{
		results.Clear();
		if (tree == null || !GodotObject.IsInstanceValid(actor)) return;
		if (IsPlayerAllied(actor))
		{
			AddOpponents(tree, EnemyGroup, actor, results);
		}
		else if (IsMonsterHostile(actor))
		{
			AddOpponents(tree, PlayerGroup, actor, results);
			AddOpponents(tree, EnemyGroup, actor, results);
		}
	}

	/// <summary>
	/// Appends opposing <see cref="Node3D"/> candidates for a captured side (<paramref name="playerAllied"/>), so
	/// world-owned fields keep targeting accurately even if the original caster is freed.
	/// </summary>
	public static void CollectHostileCandidates(SceneTree tree, bool playerAllied, List<Node3D> results, Node excluded = null)
	{
		results.Clear();
		if (tree == null) return;
		if (playerAllied)
		{
			foreach (Node node in tree.GetNodesInGroup(EnemyGroup))
				if (node is Node3D candidate && candidate != excluded && IsMonsterHostile(candidate) && !results.Contains(candidate))
					results.Add(candidate);
			return;
		}
		foreach (Node node in tree.GetNodesInGroup(PlayerGroup))
			if (node is Node3D candidate && candidate != excluded && IsPlayerAllied(candidate) && !results.Contains(candidate))
				results.Add(candidate);
		foreach (Node node in tree.GetNodesInGroup(EnemyGroup))
			if (node is Node3D candidate && candidate != excluded && IsPlayerAllied(candidate) && !results.Contains(candidate))
				results.Add(candidate);
	}

	private static void AddOpponents(SceneTree tree, StringName group, Node actor, List<Node3D> results)
	{
		foreach (Node node in tree.GetNodesInGroup(group))
		{
			if (node is Node3D candidate && candidate != actor && AreHostile(actor, candidate) && !results.Contains(candidate))
				results.Add(candidate);
		}
	}
}