using Godot;
using System.Collections.Generic;

/// <summary>
/// Enforces side-partitioned active standing-ground limits across coexisting fields. Uses Godot's
/// <c>standing_ground</c> group without introducing a global registry.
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
}
