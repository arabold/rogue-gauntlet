using Godot;
using System.Collections.Generic;

/// <summary>Data for a Possession spell that turns non-boss enemies onto the caster's side temporarily.</summary>
[Tool]
[GlobalClass]
public partial class PossessionDefinition : Resource
{
	[Export] public string SpellName { get; set; } = "Possession";
	[Export] public StatusCondition PossessedCondition { get; set; }
	[Export] public int[] TargetsByLevel { get; set; } = [1, 2, 3, 4, 5];
	[Export] public float[] RangeByLevel { get; set; } = [9.5f, 10.5f, 11.5f, 12.5f, 13.5f];
	[Export] public float[] DurationByLevel { get; set; } = [5.0f, 5.5f, 6.0f, 6.5f, 7.0f];

	public int LevelCount => System.Math.Min(SpellLevels.Max,
		System.Math.Min(TargetsByLevel?.Length ?? 0,
			System.Math.Min(RangeByLevel?.Length ?? 0, DurationByLevel?.Length ?? 0)));

	public bool IsValidLevel(int level)
	{
		int i = level - 1;
		return !string.IsNullOrWhiteSpace(SpellName)
			&& PossessedCondition != null
			&& i >= 0 && i < LevelCount
			&& TargetsByLevel[i] >= 1
			&& float.IsFinite(RangeByLevel[i]) && RangeByLevel[i] > 0
			&& float.IsFinite(DurationByLevel[i]) && DurationByLevel[i] > 0;
	}

	public IEnumerable<string> DescribeLevel(in SpellPower power)
	{
		if (!IsValidLevel(power.Level)) return [];
		int i = power.Level - 1;
		int count = TargetsByLevel[i];
		string enemyWord = count == 1 ? "enemy" : "enemies";
		return
		[
			$"Possesses up to {count} {enemyWord} for {DurationByLevel[i]:0.#} s",
			"Bosses are immune"
		];
	}
}