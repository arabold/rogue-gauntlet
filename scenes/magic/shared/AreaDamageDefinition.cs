using Godot;
using System.Collections.Generic;

/// <summary>Shared immutable contact values for an independently authored area spell.</summary>
[GlobalClass]
public partial class AreaDamageDefinition : Resource
{
	[Export] public string SpellName { get; set; } = "Area spell";
	[Export] public float[] RadiusByLevel { get; set; } = [3.5f, 5f, 6.5f];
	/// <summary>Damage per contact as a multiple of the caster's weapon hit (see <see cref="SpellPower"/>).</summary>
	[Export] public float[] DamageScaleByLevel { get; set; } = [.375f, .4125f, .45f];
	/// <summary>Metres each level shoves actors away from the cast point; empty does not push.</summary>
	[Export] public float[] PushByLevel { get; set; } = [];
	/// <summary>Number of staggered waves released per cast at each level; empty releases a single wave.</summary>
	[Export] public int[] WavesByLevel { get; set; } = [];
	/// <summary>Seconds between consecutive waves when <see cref="WavesByLevel"/> exceeds 1.</summary>
	[Export(PropertyHint.Range, "0.05,2,0.01")] public float WaveInterval { get; set; } = .24f;
	/// <summary>Seconds between the visual's release and its contact, for delayed eruptions.</summary>
	[Export(PropertyHint.Range, "0,10,0.05")] public float ContactDelay { get; set; }
	/// <summary>Optional camera shake requested each time the area reaches a target.</summary>
	[Export] public CameraShakeProfile CameraShake { get; set; }
	/// <summary>What defenses do against this area's contacts. An area is never Dodgeable: only leaving it avoids it.</summary>
	[Export] public AttackDefenseTraits DefenseTraits { get; set; } = AttackDefenseTraits.Guardable;
	[Export] public DamageElement Element { get; set; }
	/// <summary>
	/// Seconds each damaging contact exposes the monster it hits (<see cref="HitVulnerabilityProfile.Exposed"/>), setting
	/// up direct hits; 0, as for monster spells, exposes nothing.
	/// </summary>
	[Export(PropertyHint.Range, "0,10,0.5,suffix:s")] public float ExposeSeconds { get; set; }
	public int LevelCount => System.Math.Min(SpellLevels.Max, System.Math.Min(RadiusByLevel?.Length ?? 0, DamageScaleByLevel?.Length ?? 0));
	public float PushAt(int level) => PushByLevel is { Length: > 0 } ? PushByLevel[level - 1] : 0;
	public int WavesAt(int level) => SpellLevels.WavesAt(WavesByLevel, level);
	public virtual bool IsValidLevel(int level)
	{
		int i = level - 1;
		return !string.IsNullOrWhiteSpace(SpellName) && i >= 0 && i < LevelCount
			&& float.IsFinite(RadiusByLevel[i]) && RadiusByLevel[i] > 0
			&& float.IsFinite(DamageScaleByLevel[i]) && DamageScaleByLevel[i] > 0
			&& (PushByLevel is not { Length: > 0 } || i < PushByLevel.Length && float.IsFinite(PushByLevel[i]) && PushByLevel[i] >= 0)
			&& SpellLevels.IsValidWaves(WavesByLevel, WaveInterval, i)
			&& float.IsFinite(ContactDelay) && ContactDelay >= 0 && SpellLevels.IsValidExposure(ExposeSeconds)
			&& CameraShake?.IsValid != false;
	}

	/// <summary>Damage per contact, and the exposure it leaves.</summary>
	public virtual IEnumerable<string> DescribeLevel(in SpellPower power)
	{
		if (!IsValidLevel(power.Level)) return [];
		int waves = WavesAt(power.Level);
		string damage = SpellLevels.Damage(power.ResolveDamage(DamageScaleByLevel[power.Level - 1]));
		string hit = waves > 1 ? $"{damage} per wave ({waves} waves)" : $"{damage} per hit";
		return ExposeSeconds > 0 ? [hit, SpellLevels.Exposes(ExposeSeconds)] : [hit];
	}
}
