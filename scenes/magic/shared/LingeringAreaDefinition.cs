using Godot;
using System.Collections.Generic;

public enum LingeringAreaKind { SolarFlares, Hailstorm, IceWall }

/// <summary>Data for an area that remains active while its authored visual plays.</summary>
[GlobalClass]
public partial class LingeringAreaDefinition : Resource
{
	[Export] public string SpellName { get; set; } = "Lingering area";
	[Export] public LingeringAreaKind Kind { get; set; }
	[Export] public float[] RadiusByLevel { get; set; } = [3.5f, 5f, 6.5f];
	/// <summary>
	/// Damage per contact as a multiple of the caster's weapon hit: per flame touch for Solar Flares, per shard for
	/// Hailstorm, per repel for Ice Wall.
	/// </summary>
	[Export] public float[] DamageScaleByLevel { get; set; } = [.375f, .4125f, .45f];
	[Export] public StatusCondition[] SlowConditions { get; set; } = [];
	[Export] public StatusCondition BurnCondition { get; set; }
	[Export] public float BurnDuration { get; set; } = 2;
	[Export] public float BurnTickSeconds { get; set; } = .5f;
	/// <summary>Burn damage per tick as a multiple of the caster's average hit; burns never roll critical hits.</summary>
	[Export] public float[] BurnScaleByLevel { get; set; } = [.125f, .1375f, .15f];
	/// <summary>Fire Serpent reach: a flame head passing this close to an actor's body edge touches it.</summary>
	[Export] public float FlameContactRadius { get; set; } = 1f;
	/// <summary>Minimum seconds between repeated Fire Serpent sweep hits on the same target.</summary>
	[Export] public float FlameHitCooldown { get; set; } = .45f;
	/// <summary>Hailstorm shards landing per second. They spread evenly over the area, so larger areas need more.</summary>
	[Export] public float[] ShardsPerSecondByLevel { get; set; } = [14, 26, 40];
	/// <summary>Hailstorm shard reach: actors whose body edge lies this close to a landing point take that shard's hit.</summary>
	[Export] public float ShardHitRadius { get; set; } = 1f;
	/// <summary>Ice Wall: an enemy inside the ring is hit again at most this often while it stays.</summary>
	[Export] public float RepelSeconds { get; set; } = .8f;
	/// <summary>Ice Wall: metres each hit shoves an enemy back out of the ring.</summary>
	[Export(PropertyHint.Range, "0,10,0.1,suffix:m")] public float RepelPush { get; set; } = 1.1f;
	/// <summary>
	/// Seconds each damaging contact (a shard, touch or repel) exposes the monster it hits
	/// (<see cref="HitVulnerabilityProfile.Exposed"/>), so a monster that stays in the field stays exposed; 0 exposes nothing.
	/// </summary>
	[Export(PropertyHint.Range, "0,10,0.5,suffix:s")] public float ExposeSeconds { get; set; }
	public int LevelCount => System.Math.Min(SpellLevels.Max, System.Math.Min(RadiusByLevel?.Length ?? 0, DamageScaleByLevel?.Length ?? 0));
	public bool IsValidLevel(int level)
	{
		int i = level - 1;
		return !string.IsNullOrWhiteSpace(SpellName) && System.Enum.IsDefined(Kind) && i >= 0 && i < LevelCount
			&& SpellLevels.IsValidExposure(ExposeSeconds)
			&& float.IsFinite(RadiusByLevel[i]) && RadiusByLevel[i] > 0
			&& float.IsFinite(DamageScaleByLevel[i]) && DamageScaleByLevel[i] > 0
			&& float.IsFinite(FlameContactRadius) && FlameContactRadius > 0
			&& (Kind != LingeringAreaKind.Hailstorm || SlowConditions != null && i < SlowConditions.Length && SlowConditions[i] != null
				&& ShardsPerSecondByLevel != null && i < ShardsPerSecondByLevel.Length && float.IsFinite(ShardsPerSecondByLevel[i])
				&& ShardsPerSecondByLevel[i] > 0 && float.IsFinite(ShardHitRadius) && ShardHitRadius > 0)
			&& (Kind != LingeringAreaKind.IceWall || float.IsFinite(RepelSeconds) && RepelSeconds > 0 && float.IsFinite(RepelPush) && RepelPush >= 0)
			&& (Kind != LingeringAreaKind.SolarFlares || BurnCondition != null && float.IsFinite(BurnDuration) && BurnDuration > 0
				&& float.IsFinite(BurnTickSeconds) && BurnTickSeconds > 0 && float.IsFinite(FlameHitCooldown) && FlameHitCooldown > 0
				&& BurnScaleByLevel != null && i < BurnScaleByLevel.Length && float.IsFinite(BurnScaleByLevel[i]) && BurnScaleByLevel[i] > 0);
	}

	/// <summary>Damage per contact, the Solar Flares burn per second and the exposure it leaves.</summary>
	public IEnumerable<string> DescribeLevel(in SpellPower power)
	{
		if (!IsValidLevel(power.Level)) return [];
		int i = power.Level - 1;
		string hit = SpellLevels.Damage(power.Hit.Scaled(DamageScaleByLevel[i])) + Kind switch
		{
			LingeringAreaKind.Hailstorm => " per shard",
			LingeringAreaKind.IceWall => " per repel",
			_ => " per touch",
		};
		// Burns take the average hit each tick, as LingeringAreaField deals them; players read them per second.
		float burnPerSecond = power.Hit.Average * BurnScaleByLevel[i] / BurnTickSeconds;
		var lines = new List<string> { hit };
		if (Kind == LingeringAreaKind.SolarFlares) lines.Add($"Burns for {SpellLevels.Points(burnPerSecond)} damage per second for {BurnDuration:0.#} s");
		if (ExposeSeconds > 0) lines.Add(SpellLevels.Exposes(ExposeSeconds));
		return lines;
	}
}
