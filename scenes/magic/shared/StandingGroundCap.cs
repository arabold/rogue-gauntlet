using Godot;
using System.Collections.Generic;

/// <summary>
/// Enforces side-partitioned active standing-ground limits and shared per-target tick cooldowns across coexisting fields
/// from the same caster. Uses Godot's <c>standing_ground</c> group without introducing a global registry.
/// </summary>
public static class StandingGroundCap
{
	public static readonly StringName GroupName = "standing_ground";
	public const int MaxPerSide = 6;

	private static readonly List<LingeringAreaField> ActiveScratch = [];

	/// <summary>
	/// Keeps active spell-cast standing-ground fields on <paramref name="caster"/>'s side below <paramref name="maxPerSide"/>
	/// by ending the oldest field on that side only; <c>HoldWhileInside</c> monster puddles are exempt.
	/// </summary>
	public static void Enforce(SceneTree tree, Node3D caster, int maxPerSide = MaxPerSide)
	{
		if (tree == null || !GodotObject.IsInstanceValid(caster) || maxPerSide < 1) return;
		bool playerSide = CombatAllegiance.IsPlayerAllied(caster);
		ActiveScratch.Clear();
		foreach (Node node in tree.GetNodesInGroup(GroupName))
		{
			if (node is LingeringAreaField field && GodotObject.IsInstanceValid(field) && !field.HasEnded
				&& !field.IsHoldPatch && field.IsPlayerSide == playerSide)
				ActiveScratch.Add(field);
		}
		if (ActiveScratch.Count < maxPerSide) return;
		ActiveScratch.Sort((a, b) => a.SpawnSequence.CompareTo(b.SpawnSequence));
		int excess = ActiveScratch.Count - maxPerSide + 1;
		for (int i = 0; i < excess; i++)
			ActiveScratch[i].End();
	}

	/// <summary>
	/// Populates <paramref name="results"/> with every active standing-ground field belonging to
	/// (<paramref name="casterId"/>, <paramref name="spellKey"/>).
	/// </summary>
	public static void FillMatchingFields(SceneTree tree, ulong casterId, StringName spellKey, List<LingeringAreaField> results)
	{
		results.Clear();
		if (tree == null) return;
		foreach (Node node in tree.GetNodesInGroup(GroupName))
		{
			if (node is LingeringAreaField field && GodotObject.IsInstanceValid(field) && !field.HasEnded
				&& field.CasterId == casterId && field.SpellKey == spellKey)
				results.Add(field);
		}
	}

	/// <summary>Whether any field in <paramref name="matchingFields"/> holds an unexpired cooldown for <paramref name="target"/>.</summary>
	public static bool IsOnTickCooldown(List<LingeringAreaField> matchingFields, Node3D target, double now)
	{
		if (target == null) return false;
		for (int i = 0; i < matchingFields.Count; i++)
		{
			if (matchingFields[i].NextSharedTickFor(target) > now) return true;
		}
		return false;
	}

	/// <summary>
	/// Whether any active standing-ground field belonging to (<paramref name="casterId"/>, <paramref name="spellKey"/>)
	/// already holds an unexpired tick cooldown for <paramref name="target"/>.
	/// </summary>
	public static bool IsOnSharedTickCooldown(SceneTree tree, ulong casterId, StringName spellKey, Node3D target, double now)
	{
		if (tree == null || target == null) return false;
		foreach (Node node in tree.GetNodesInGroup(GroupName))
		{
			if (node is LingeringAreaField field && GodotObject.IsInstanceValid(field) && !field.HasEnded
				&& field.CasterId == casterId && field.SpellKey == spellKey && field.NextSharedTickFor(target) > now)
				return true;
		}
		return false;
	}
}
