using Godot;
using System.Collections.Generic;

/// <summary>
/// Data for a Whirlwind spell that spawns tornadoes roaming around the caster; each touch carries the spell's entries
/// (a push throws the monster aside).
/// </summary>
[Tool]
[GlobalClass]
public partial class WhirlwindDefinition : SpellContactDefinition
{
	[Export] public int[] CountByLevel { get; set; } = [1, 2, 3, 4, 5];
	[Export] public float[] OrbitRadiusByLevel { get; set; } = [3.6f, 4.1f, 4.6f, 5.2f, 5.8f];
	[Export] public float MinOrbitRadius { get; set; } = 1.6f;
	/// <summary>Damage per touch as a multiple of the caster's weapon hit.</summary>
	[Export] public float[] DamageScaleByLevel { get; set; } = [0.42f, 0.47f, 0.52f, 0.57f, 0.62f];
	[Export(PropertyHint.Range, "0.5,20,0.1,suffix:s")] public float Duration { get; set; } = 5.5f;
	/// <summary>How far from a tornado's centre a body's edge is touched.</summary>
	[Export(PropertyHint.Range, "0.2,5,0.05,suffix:m")] public float HitRadius { get; set; } = 1.2f;
	/// <summary>Seconds before one tornado touches the same monster again.</summary>
	[Export(PropertyHint.Range, "0.1,3,0.05,suffix:s")] public float HitCooldown { get; set; } = 0.45f;
	[Export(PropertyHint.Range, "0.5,20,0.1")] public float RoamSpeed { get; set; } = 5.2f;

	public int LevelCount => System.Math.Min(SpellLevels.Max,
		System.Math.Min(CountByLevel?.Length ?? 0,
			System.Math.Min(OrbitRadiusByLevel?.Length ?? 0, DamageScaleByLevel?.Length ?? 0)));

	public bool IsValidLevel(int level)
	{
		int i = level - 1;
		return IsNamed && IsValidPayload
			&& i >= 0 && i < LevelCount
			&& CountByLevel[i] >= 1
			&& float.IsFinite(MinOrbitRadius) && MinOrbitRadius > 0
			&& float.IsFinite(OrbitRadiusByLevel[i]) && OrbitRadiusByLevel[i] >= MinOrbitRadius
			&& float.IsFinite(DamageScaleByLevel[i]) && DamageScaleByLevel[i] > 0
			&& float.IsFinite(Duration) && Duration > 0
			&& float.IsFinite(HitRadius) && HitRadius > 0
			&& float.IsFinite(HitCooldown) && HitCooldown > 0
			&& float.IsFinite(RoamSpeed) && RoamSpeed > 0;
	}

	public IEnumerable<string> DescribeLevel(in SpellPower power)
	{
		if (!IsValidLevel(power.Level)) return [];
		int count = CountByLevel[power.Level - 1];
		AttackStats touch = power.ResolveDamage(DamageScaleByLevel[power.Level - 1]);
		var lines = new List<string>
		{
			$"{count} roaming {(count == 1 ? "tornado" : "tornadoes")} for {Duration:0.#} s",
			$"{SpellLevels.Damage(touch)} per touch"
		};
		lines.AddRange(Effect.DescribeAll(Effects, power.Level, touch));
		return lines;
	}
}