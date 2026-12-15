using Godot;
using System;

/// <summary>
/// The balance model's expected hero on each depth: the level it plays the depth at and the attribute points it has drunk
/// from attribute potions by then, as <c>model.hero</c> builds it to size that depth's monsters. Its values come from
/// <c>scripts/balance/params.py</c> through <c>simulate.py derive</c>; the Hero tool's Upgrade to match floor reads them, so a
/// debug jump plays a floor with the hero its monsters were sized against.
/// </summary>
[Tool]
[GlobalClass]
public partial class ExpectedHeroProfile : Resource
{
	/// <summary>The expected hero's level on each depth, from depth 1 (<c>model.level_at</c>).</summary>
	[Export] public int[] LevelByDepth { get; set; } = [];
	/// <summary>
	/// Points of every attribute the expected hero has drunk from attribute potions on each depth, from depth 1: every
	/// earlier floor's potions and half of this floor's, each potion's attribute equally likely
	/// (<c>model.potion_attribute_points</c>).
	/// </summary>
	[Export] public float[] AttributePointsByDepth { get; set; } = [];

	/// <summary>The expected level on <paramref name="depth"/>; depths past the table keep its last entry.</summary>
	public int LevelAt(uint depth) => At(LevelByDepth, depth, 1);

	/// <summary>The expected potion points of every attribute on <paramref name="depth"/>; depths past the table keep its last entry.</summary>
	public float AttributePointsAt(uint depth) => At(AttributePointsByDepth, depth, 0f);

	private static T At<T>(T[] values, uint depth, T none) =>
		values.Length == 0 ? none : values[Math.Clamp((int)Math.Min(depth, int.MaxValue), 1, values.Length) - 1];
}
