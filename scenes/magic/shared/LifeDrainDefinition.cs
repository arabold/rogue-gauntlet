using Godot;
using System.Collections.Generic;

/// <summary>Data for a Life Drain spell that tethers draining beams onto the nearest opponents and heals the caster.</summary>
[Tool]
[GlobalClass]
public partial class LifeDrainDefinition : SpellContactDefinition
{
	[Export] public int[] BeamsByLevel { get; set; } = [1, 2, 3, 4, 5];
	[Export] public float[] RangeByLevel { get; set; } = [8.0f, 9.0f, 10.0f, 11.0f, 12.0f];
	/// <summary>Extra distance multiplier before an attached beam snaps.</summary>
	[Export(PropertyHint.Range, "1,2,0.05")] public float BreakRangeMultiplier { get; set; } = 1.25f;
	[Export(PropertyHint.Range, "0.2,15,0.1,suffix:s")] public float Duration { get; set; } = 3.0f;
	[Export(PropertyHint.Range, "0.1,5,0.05,suffix:s")] public float TickInterval { get; set; } = 0.45f;
	/// <summary>Damage per tick of each beam as a multiple of the caster's hit.</summary>
	[Export] public float[] DamageScaleByLevel { get; set; } = [0.22f, 0.25f, 0.28f, 0.31f, 0.34f];
	/// <summary>The share of the damage each tick deals that heals the caster.</summary>
	[Export(PropertyHint.Range, "0,2,0.05")] public float LifeStealFraction { get; set; } = 0.5f;

	public int LevelCount => System.Math.Min(SpellLevels.Max,
		System.Math.Min(BeamsByLevel?.Length ?? 0, System.Math.Min(RangeByLevel?.Length ?? 0, DamageScaleByLevel?.Length ?? 0)));

	/// <summary>Ticks each beam lands if it holds for the whole drain: one as it latches, then one every interval.</summary>
	public int Ticks => 1 + (int)(Duration / TickInterval + 1e-4f);

	public bool IsValidLevel(int level)
	{
		int i = level - 1;
		return IsNamed && IsValidPayload
			&& i >= 0 && i < LevelCount
			&& BeamsByLevel[i] >= 1
			&& float.IsFinite(RangeByLevel[i]) && RangeByLevel[i] > 0
			&& float.IsFinite(BreakRangeMultiplier) && BreakRangeMultiplier >= 1
			&& float.IsFinite(Duration) && Duration > 0
			&& float.IsFinite(TickInterval) && TickInterval > 0
			&& float.IsFinite(DamageScaleByLevel[i]) && DamageScaleByLevel[i] > 0
			&& float.IsFinite(LifeStealFraction) && LifeStealFraction >= 0;
	}

	public IEnumerable<DescriptionLine> DescribeLevel(in SpellPower power)
	{
		if (!IsValidLevel(power.Level)) return [];
		int beams = BeamsByLevel[power.Level - 1];
		AttackStats tick = power.ResolveDamage(DamageScaleByLevel[power.Level - 1]);
		var lines = new List<DescriptionLine>
		{
			new($"{beams} {(beams == 1 ? "beam" : "beams")}, {SpellLevels.Damage(tick)} per tick for {Duration:0.#} s", StatType.MinDamage),
			new($"Heals {LifeStealFraction:0%} of the damage dealt", StatType.MaxHealth)
		};
		lines.AddRange(Effect.DescribeAll(Effects, power.Level, tick, Ticks));
		return lines;
	}
}