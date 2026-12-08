using Godot;
using System.Collections.Generic;

/// <summary>Data for a static Fire Wall spell placed perpendicular in front of the caster.</summary>
[Tool]
[GlobalClass]
public partial class FireWallDefinition : Resource
{
	[Export] public string SpellName { get; set; } = "Fire Wall";
	[Export] public float[] WidthByLevel { get; set; } = [6.0f, 8.5f, 11.0f, 14.0f, 0.0f];
	/// <summary>Maximum half-width per side when a tier's width is 0 or negative (extends until a wall or non-walkable tile).</summary>
	[Export(PropertyHint.Range, "4,120,1,suffix:m")] public float MaxUnlimitedHalfWidth { get; set; } = 32.0f;
	[Export(PropertyHint.Range, "0.4,4,0.05,suffix:m")] public float Depth { get; set; } = 1.25f;
	[Export(PropertyHint.Range, "0.5,12,0.1,suffix:m")] public float ForwardOffset { get; set; } = 3.0f;
	[Export(PropertyHint.Range, "0.5,20,0.1,suffix:s")] public float Duration { get; set; } = 6.0f;
	[Export(PropertyHint.Range, "0.1,3,0.05,suffix:s")] public float TickInterval { get; set; } = 0.5f;
	[Export] public float[] DamageScaleByLevel { get; set; } = [0.42f, 0.50f, 0.58f, 0.66f, 0.74f];
	[Export] public StatusCondition BurnCondition { get; set; }
	[Export(PropertyHint.Range, "0.2,10,0.1,suffix:s")] public float BurnDuration { get; set; } = 2.0f;
	[Export(PropertyHint.Range, "0.1,3,0.05,suffix:s")] public float BurnTickSeconds { get; set; } = 0.5f;
	[Export] public float[] BurnScaleByLevel { get; set; } = [0.16f, 0.19f, 0.22f, 0.25f, 0.28f];

	public int LevelCount => System.Math.Min(SpellLevels.Max,
		System.Math.Min(WidthByLevel?.Length ?? 0,
			System.Math.Min(DamageScaleByLevel?.Length ?? 0, BurnScaleByLevel?.Length ?? 0)));

	public bool IsUnlimitedWidth(int level) => level >= 1 && level <= LevelCount && WidthByLevel[level - 1] <= 0f;

	public float MaxHalfWidth(int level) => IsUnlimitedWidth(level) ? MaxUnlimitedHalfWidth : WidthByLevel[level - 1] * 0.5f;

	public bool IsValidLevel(int level)
	{
		int i = level - 1;
		return !string.IsNullOrWhiteSpace(SpellName)
			&& BurnCondition != null
			&& i >= 0 && i < LevelCount
			&& float.IsFinite(WidthByLevel[i]) && WidthByLevel[i] >= 0f
			&& float.IsFinite(MaxUnlimitedHalfWidth) && MaxUnlimitedHalfWidth > 0f
			&& float.IsFinite(Depth) && Depth > 0
			&& float.IsFinite(ForwardOffset) && ForwardOffset > 0
			&& float.IsFinite(Duration) && Duration > 0
			&& float.IsFinite(TickInterval) && TickInterval > 0
			&& float.IsFinite(DamageScaleByLevel[i]) && DamageScaleByLevel[i] > 0
			&& float.IsFinite(BurnDuration) && BurnDuration > 0
			&& float.IsFinite(BurnTickSeconds) && BurnTickSeconds > 0
			&& float.IsFinite(BurnScaleByLevel[i]) && BurnScaleByLevel[i] > 0;
	}

	public IEnumerable<string> DescribeLevel(in SpellPower power)
	{
		if (!IsValidLevel(power.Level)) return [];
		int i = power.Level - 1;
		string damage = SpellLevels.Damage(power.Hit.Scaled(DamageScaleByLevel[i]));
		float burnPerSecond = power.Hit.Average * BurnScaleByLevel[i] / BurnTickSeconds;
		string widthText = IsUnlimitedWidth(power.Level) ? "Full-span wall" : $"{WidthByLevel[i]:0.#} m wide wall";
		return
		[
			$"{widthText} dealing {damage} per tick for {Duration:0.#} s",
			$"Burns for {SpellLevels.Points(burnPerSecond)} damage per second for {BurnDuration:0.#} s"
		];
	}
}