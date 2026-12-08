using Godot;
using System.Collections.Generic;

/// <summary>Data for a Whirlwind spell that spawns autonomous roaming tornadoes around the caster.</summary>
[Tool]
[GlobalClass]
public partial class WhirlwindDefinition : Resource
{
	[Export] public string SpellName { get; set; } = "Whirlwind";
	[Export] public int[] CountByLevel { get; set; } = [1, 2, 3, 4, 5];
	[Export] public float[] OrbitRadiusByLevel { get; set; } = [3.6f, 4.1f, 4.6f, 5.2f, 5.8f];
	[Export] public float MinOrbitRadius { get; set; } = 1.6f;
	[Export] public float[] DamageScaleByLevel { get; set; } = [0.42f, 0.47f, 0.52f, 0.57f, 0.62f];
	[Export(PropertyHint.Range, "0.5,20,0.1,suffix:s")] public float Duration { get; set; } = 5.5f;
	[Export(PropertyHint.Range, "0.2,5,0.05,suffix:m")] public float HitRadius { get; set; } = 1.2f;
	[Export(PropertyHint.Range, "0.1,3,0.05,suffix:s")] public float HitCooldown { get; set; } = 0.45f;
	[Export(PropertyHint.Range, "0.5,20,0.1")] public float RoamSpeed { get; set; } = 5.2f;
	[Export(PropertyHint.Range, "0,10,0.05,suffix:m")] public float PushDistance { get; set; } = 0.6f;

	public int LevelCount => System.Math.Min(SpellLevels.Max,
		System.Math.Min(CountByLevel?.Length ?? 0,
			System.Math.Min(OrbitRadiusByLevel?.Length ?? 0, DamageScaleByLevel?.Length ?? 0)));

	public bool IsValidLevel(int level)
	{
		int i = level - 1;
		return !string.IsNullOrWhiteSpace(SpellName)
			&& i >= 0 && i < LevelCount
			&& CountByLevel[i] >= 1
			&& float.IsFinite(MinOrbitRadius) && MinOrbitRadius > 0
			&& float.IsFinite(OrbitRadiusByLevel[i]) && OrbitRadiusByLevel[i] >= MinOrbitRadius
			&& float.IsFinite(DamageScaleByLevel[i]) && DamageScaleByLevel[i] > 0
			&& float.IsFinite(Duration) && Duration > 0
			&& float.IsFinite(HitRadius) && HitRadius > 0
			&& float.IsFinite(HitCooldown) && HitCooldown > 0
			&& float.IsFinite(RoamSpeed) && RoamSpeed > 0
			&& float.IsFinite(PushDistance) && PushDistance >= 0;
	}

	public IEnumerable<string> DescribeLevel(in SpellPower power)
	{
		if (!IsValidLevel(power.Level)) return [];
		int i = power.Level - 1;
		int count = CountByLevel[i];
		string tornadoWord = count == 1 ? "tornado" : "tornadoes";
		string damage = SpellLevels.Damage(power.Hit.Scaled(DamageScaleByLevel[i]));
		return
		[
			$"Spawns {count} roaming {tornadoWord} for {Duration:0.#} s",
			$"{damage} per hit"
		];
	}
}