using Godot;
using System.Collections.Generic;

/// <summary>
/// Data for a static Fire Wall spell placed perpendicular in front of the caster; every tick of its flames carries the
/// spell's entries (a burn) to each monster inside.
/// </summary>
[Tool]
[GlobalClass]
public partial class FireWallDefinition : SpellContactDefinition
{
	[Export] public float[] WidthByLevel { get; set; } = [6.0f, 8.5f, 11.0f, 14.0f, 0.0f];
	/// <summary>Maximum half-width per side when a tier's width is 0 or negative (extends until a wall or non-walkable tile).</summary>
	[Export(PropertyHint.Range, "4,120,1,suffix:m")] public float MaxUnlimitedHalfWidth { get; set; } = 32.0f;
	[Export(PropertyHint.Range, "0.4,4,0.05,suffix:m")] public float Depth { get; set; } = 1.25f;
	[Export(PropertyHint.Range, "0.5,12,0.1,suffix:m")] public float ForwardOffset { get; set; } = 3.0f;
	[Export(PropertyHint.Range, "0.5,20,0.1,suffix:s")] public float Duration { get; set; } = 6.0f;
	/// <summary>Seconds between two touches of the flames on the same monster.</summary>
	[Export(PropertyHint.Range, "0.1,3,0.05,suffix:s")] public float TickInterval { get; set; } = 0.5f;
	/// <summary>Damage per touch as a multiple of the caster's weapon hit.</summary>
	[Export] public float[] DamageScaleByLevel { get; set; } = [0.42f, 0.50f, 0.58f, 0.66f, 0.74f];

	public int LevelCount => System.Math.Min(SpellLevels.Max, System.Math.Min(WidthByLevel?.Length ?? 0, DamageScaleByLevel?.Length ?? 0));

	public bool IsUnlimitedWidth(int level) => level >= 1 && level <= LevelCount && WidthByLevel[level - 1] <= 0f;

	public float MaxHalfWidth(int level) => IsUnlimitedWidth(level) ? MaxUnlimitedHalfWidth : WidthByLevel[level - 1] * 0.5f;

	public bool IsValidLevel(int level)
	{
		int i = level - 1;
		return IsNamed && IsValidPayload
			&& i >= 0 && i < LevelCount
			&& float.IsFinite(WidthByLevel[i]) && WidthByLevel[i] >= 0f
			&& float.IsFinite(MaxUnlimitedHalfWidth) && MaxUnlimitedHalfWidth > 0f
			&& float.IsFinite(Depth) && Depth > 0
			&& float.IsFinite(ForwardOffset) && ForwardOffset > 0
			&& float.IsFinite(Duration) && Duration > 0
			&& float.IsFinite(TickInterval) && TickInterval > 0
			&& float.IsFinite(DamageScaleByLevel[i]) && DamageScaleByLevel[i] > 0;
	}

	public IEnumerable<string> DescribeLevel(in SpellPower power)
	{
		if (!IsValidLevel(power.Level)) return [];
		AttackStats touch = power.ResolveDamage(DamageScaleByLevel[power.Level - 1]);
		var lines = new List<string>
		{
			$"{(IsUnlimitedWidth(power.Level) ? "Wall to wall" : $"{WidthByLevel[power.Level - 1]:0.#} m wide")} for {Duration:0.#} s",
			$"{SpellLevels.Damage(touch)} per touch"
		};
		lines.AddRange(Effect.DescribeAll(Effects, power.Level, touch));
		return lines;
	}
}