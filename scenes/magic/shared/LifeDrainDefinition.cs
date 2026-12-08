using Godot;
using System.Collections.Generic;

/// <summary>Data for a Life Drain spell that tethers draining beams onto enemies and heals the caster.</summary>
[Tool]
[GlobalClass]
public partial class LifeDrainDefinition : Resource
{
	[Export] public string SpellName { get; set; } = "Life Drain";
	[Export] public DamageElement Element { get; set; } = DamageElement.Earth;
	[Export] public int[] BeamsByLevel { get; set; } = [1, 2, 3, 4, 5];
	[Export] public float[] RangeByLevel { get; set; } = [8.0f, 9.0f, 10.0f, 11.0f, 12.0f];
	/// <summary>Extra distance multiplier before an attached beam snaps.</summary>
	[Export(PropertyHint.Range, "1,2,0.05")] public float BreakRangeMultiplier { get; set; } = 1.25f;
	[Export(PropertyHint.Range, "0.2,15,0.1,suffix:s")] public float Duration { get; set; } = 3.0f;
	[Export(PropertyHint.Range, "0.1,5,0.05,suffix:s")] public float TickInterval { get; set; } = 0.45f;
	[Export] public float[] DamageScaleByLevel { get; set; } = [0.22f, 0.25f, 0.28f, 0.31f, 0.34f];
	[Export(PropertyHint.Range, "0,2,0.05")] public float LifeStealFraction { get; set; } = 0.5f;

	public int LevelCount => System.Math.Min(SpellLevels.Max,
		System.Math.Min(BeamsByLevel?.Length ?? 0,
			System.Math.Min(RangeByLevel?.Length ?? 0, DamageScaleByLevel?.Length ?? 0)));

	public bool IsValidLevel(int level)
	{
		int i = level - 1;
		return !string.IsNullOrWhiteSpace(SpellName)
			&& i >= 0 && i < LevelCount
			&& BeamsByLevel[i] >= 1
			&& float.IsFinite(RangeByLevel[i]) && RangeByLevel[i] > 0
			&& float.IsFinite(BreakRangeMultiplier) && BreakRangeMultiplier >= 1
			&& float.IsFinite(Duration) && Duration > 0
			&& float.IsFinite(TickInterval) && TickInterval > 0
			&& float.IsFinite(DamageScaleByLevel[i]) && DamageScaleByLevel[i] > 0
			&& float.IsFinite(LifeStealFraction) && LifeStealFraction >= 0;
	}

	public IEnumerable<string> DescribeLevel(in SpellPower power)
	{
		if (!IsValidLevel(power.Level)) return [];
		int i = power.Level - 1;
		int beams = BeamsByLevel[i];
		string beamWord = beams == 1 ? "beam" : "beams";
		string damage = SpellLevels.Damage(power.Hit.Scaled(DamageScaleByLevel[i]));
		return
		[
			$"{beams} {beamWord}, {damage} per tick for {Duration:0.#} s",
			$"Heals {LifeStealFraction * 100:0}% of damage dealt"
		];
	}
}