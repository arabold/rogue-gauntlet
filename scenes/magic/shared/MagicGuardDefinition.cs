using Godot;
using System.Collections.Generic;

/// <summary>Immutable per-level magic guard capacity and reflection tuning.</summary>
[GlobalClass]
public partial class MagicGuardDefinition : SpellContactDefinition
{
	[Export] public string SpellName { get; set; } = "Magic Guard";
	/// <summary>Damage the guard absorbs, as a multiple of the caster's average hit at cast time.</summary>
	[Export] public float[] CapacityScaleByLevel { get; set; } = [2.5f, 2.75f, 3];
	[Export] public float[] ReflectionByLevel { get; set; } = [.35f, .5f, .65f];
	public int LevelCount => System.Math.Min(SpellLevels.Max, System.Math.Min(CapacityScaleByLevel?.Length ?? 0, ReflectionByLevel?.Length ?? 0));
	public bool IsValidLevel(int level)
	{
		int i = level - 1;
		return !string.IsNullOrWhiteSpace(SpellName) && i >= 0 && i < LevelCount
			&& float.IsFinite(CapacityScaleByLevel[i]) && CapacityScaleByLevel[i] > 0
			&& float.IsFinite(ReflectionByLevel[i]) && ReflectionByLevel[i] >= 0 && IsValidPayload(i);
	}

	/// <summary>How much damage the guard absorbs, how much of it reflects, and the effect the reflected hit carries.</summary>
	public IEnumerable<string> DescribeLevel(in SpellPower power)
	{
		if (!IsValidLevel(power.Level)) return [];
		var lines = new List<string> { $"Absorbs {SpellLevels.Points(CapacityScaleByLevel[power.Level - 1] * power.Hit.Average)} damage",
			$"Reflects {Mathf.RoundToInt(ReflectionByLevel[power.Level - 1] * 100)}%" };
		// "Reflection staggers: ...", "Reflection pushes back ...".
		if (PayloadAt(power.Level).Describe() is { } effect) lines.Add($"Reflection {char.ToLowerInvariant(effect[0])}{effect[1..]}");
		return lines;
	}
}
