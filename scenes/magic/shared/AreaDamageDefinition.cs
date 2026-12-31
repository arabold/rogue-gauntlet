using Godot;
using System.Collections.Generic;

/// <summary>Shared immutable contact values for an independently authored area spell.</summary>
[Tool]
[GlobalClass]
public partial class AreaDamageDefinition : SpellContactDefinition
{
	[Export] public float[] RadiusByLevel { get; set; } = [3.5f, 5f, 6.5f];
	/// <summary>Damage per contact as a multiple of the caster's weapon hit (see <see cref="SpellPower"/>).</summary>
	[Export] public float[] DamageScaleByLevel { get; set; } = [.375f, .4125f, .45f];
	/// <summary>Number of staggered waves released per cast at each level; empty releases a single wave.</summary>
	[Export] public int[] WavesByLevel { get; set; } = [];
	/// <summary>Seconds between consecutive waves when <see cref="WavesByLevel"/> exceeds 1.</summary>
	[Export(PropertyHint.Range, "0.05,2,0.01")] public float WaveInterval { get; set; } = .24f;
	/// <summary>Seconds between the visual's release and its contact, for delayed eruptions.</summary>
	[Export(PropertyHint.Range, "0,10,0.05")] public float ContactDelay { get; set; }
	/// <summary>Optional camera shake requested when the area reaches its first target.</summary>
	[Export] public CameraShakeProfile CameraShake { get; set; }
	/// <summary>What defenses do against this area's contacts. An area is never Dodgeable: only leaving it avoids it.</summary>
	[Export] public AttackDefenseTraits DefenseTraits { get; set; } = AttackDefenseTraits.Guardable;
	/// <summary>Optional standing-ground zone spawned at the cast origin reusing the cast's visibility.</summary>
	[Export] public StandingGroundProfile Ground { get; set; }
	/// <summary>
	/// Whether the area runs on under columns and furniture, as a quake through the ground does, instead of being blocked
	/// by them. Walls, partitions and shut doors stop every area.
	/// </summary>
	[Export] public bool PassesProps { get; set; }
	/// <summary>The collision layers that shield a target from this area.</summary>
	public uint Cover => PassesProps ? WorldSight.Walls : WorldSight.Blockers;
	public int LevelCount => System.Math.Min(SpellLevels.Max, System.Math.Min(RadiusByLevel?.Length ?? 0, DamageScaleByLevel?.Length ?? 0));
	public override float DamageScaleAt(int level) => SpellLevels.At(DamageScaleByLevel, level, 1f);
	public int WavesAt(int level) => SpellLevels.WavesAt(WavesByLevel, level);
	public virtual bool IsValidLevel(int level)
	{
		int i = level - 1;
		return IsNamed && i >= 0 && i < LevelCount
			&& float.IsFinite(RadiusByLevel[i]) && RadiusByLevel[i] > 0
			&& float.IsFinite(DamageScaleByLevel[i]) && DamageScaleByLevel[i] > 0
			&& IsValidPayload
			&& SpellLevels.IsValidWaves(WavesByLevel, WaveInterval, i)
			&& float.IsFinite(ContactDelay) && ContactDelay >= 0
			&& CameraShake?.IsValid != false
			&& Ground?.IsValidLevel(level) != false;
	}

	/// <summary>Damage per contact, the effect it carries (a push summed over the waves), and the exposure it leaves.</summary>
	public virtual IEnumerable<DescriptionLine> DescribeLevel(in SpellPower power)
	{
		if (!IsValidLevel(power.Level)) return [];
		int waves = WavesAt(power.Level);
		AttackStats hit = power.ResolveDamage(DamageScaleByLevel[power.Level - 1]);
		string damage = SpellLevels.Damage(hit);
		var lines = new List<DescriptionLine> { new(waves > 1 ? $"{damage} per wave ({waves} waves)" : $"{damage} per hit", StatType.MinDamage) };
		lines.AddRange(Effect.DescribeAll(Effects, power.Level, hit, waves, power.EffectScale));
		if (Ground != null)
			lines.AddRange(Ground.DescribeAttached(in power, hit));
		return lines;
	}
}