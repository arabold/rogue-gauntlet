using Godot;
using System.Collections.Generic;

public enum TargetDeliveryKind { Fireball, Traveling, Chain, Rockfall, Meteor }
public enum SpellTargetingKind { Forward, Area }

/// <summary>Target count, damage and delivery policy for a focused attack.</summary>
[GlobalClass]
public partial class TargetedSpellDefinition : SpellContactDefinition
{
	[Export] public string SpellName { get; set; } = "Targeted spell";
	[Export] public TargetDeliveryKind Delivery { get; set; }
	[Export] public SpellTargetingKind Targeting { get; set; } = SpellTargetingKind.Forward;
	[Export] public int[] TargetsByLevel { get; set; } = [1, 2, 3];
	/// <summary>Damage per hit as a multiple of the caster's weapon hit (see <see cref="SpellPower"/>).</summary>
	[Export] public float[] DamageScaleByLevel { get; set; } = [1, 1.1f, 1.2f];
	/// <summary>Number of staggered shower waves released per cast at each level (area-targeted spells like Meteor and Rockfall); empty releases one wave.</summary>
	[Export] public int[] WavesByLevel { get; set; } = [];
	/// <summary>Seconds between consecutive shower waves when <see cref="WavesByLevel"/> exceeds 1.</summary>
	[Export(PropertyHint.Range, "0.05,2,0.01")] public float WaveInterval { get; set; } = .45f;
	/// <summary>Reach of the spell; for forward-facing spells this defaults to 16 matching magic missiles.</summary>
	[Export] public float Radius { get; set; } = AreaSpellTargets.MissileRange;
	/// <summary>
	/// Reach of a strike's splash, or of a focused strike (Chain Lightning) that only hits its own target, measured to the
	/// body's edge (<see cref="AreaSpellTargets.Reaches"/>).
	/// </summary>
	[Export] public float HitRadius { get; set; } = .8f;
	/// <summary>When true, forward-targeted deliveries resolve an area splash of radius <see cref="HitRadius"/> on impact.</summary>
	[Export] public bool SplashOnImpact { get; set; }
	/// <summary>
	/// Share of the hit every monster in a strike's splash takes but the one struck directly, which takes the full hit;
	/// 1 hits everyone in the splash fully. A strike that strikes no one deals this share to everyone it reaches.
	/// </summary>
	[Export(PropertyHint.Range, "0,1,0.05")] public float SplashDamageScale { get; set; } = 1;
	/// <summary>
	/// A strike landing on a point (Ice Lance, Lightning Orb, Meteor, Rockfall) strikes directly the monster whose body edge
	/// lies this close to it, about the size of the visual; a Fireball strikes whatever its flight touches.
	/// </summary>
	[Export] public float StrikeRadius { get; set; } = .4f;
	/// <summary>Flight speed in m/s for fireball-style projectiles.</summary>
	[Export] public float ProjectileSpeed { get; set; } = 25f;
	/// <summary>Maximum hop distance in metres between consecutive Chain Lightning targets, to the body's edge.</summary>
	[Export] public float ChainBounceRadius { get; set; } = 6.5f;
	/// <summary>
	/// When no unvisited monster lies within hop range, the chain returns to the caster, using up that hop, and strikes
	/// again from there as far as <see cref="Radius"/>, with every monster eligible again. Off for monsters, whose chain
	/// would bounce through the monster.
	/// </summary>
	[Export] public bool RelaysThroughCaster { get; set; }
	/// <summary>Seconds between consecutive Chain Lightning hops, so the bounce reads.</summary>
	[Export(PropertyHint.Range, "0,0.5,0.01")] public float HopInterval { get; set; } = .06f;
	/// <summary>Half-cone angle in degrees for forward target acquisition (same as magic missiles: 55°).</summary>
	[Export] public float AimingAngle { get; set; } = AreaSpellTargets.MissileAimingAngle;
	/// <summary>
	/// Degrees between neighbouring shots of the fan that shots beyond the visible monsters fly, centred on the aimed one:
	/// a close or big monster takes several, a far one the splashes.
	/// </summary>
	[Export(PropertyHint.Range, "0,30,0.5")] public float ScatterSpacing { get; set; } = 8;
	public int LevelCount => System.Math.Min(SpellLevels.Max, System.Math.Min(TargetsByLevel?.Length ?? 0, DamageScaleByLevel?.Length ?? 0));
	public bool IsAreaTargeting => Targeting == SpellTargetingKind.Area;
	public int WavesAt(int level) => SpellLevels.WavesAt(WavesByLevel, level);
	public bool IsValidLevel(int level)
	{
		int i = level - 1;
		return !string.IsNullOrWhiteSpace(SpellName) && i >= 0 && i < LevelCount
			&& System.Enum.IsDefined(Delivery) && System.Enum.IsDefined(Targeting) && TargetsByLevel[i] > 0
			&& float.IsFinite(DamageScaleByLevel[i]) && DamageScaleByLevel[i] > 0
			&& SpellLevels.IsValidWaves(WavesByLevel, WaveInterval, i) && IsValidPayload(i)
			&& float.IsFinite(Radius) && Radius > 0 && float.IsFinite(HitRadius) && HitRadius > 0
			&& SplashDamageScale is >= 0 and <= 1 && float.IsFinite(StrikeRadius) && StrikeRadius >= 0
			&& float.IsFinite(ProjectileSpeed) && ProjectileSpeed > 0 && float.IsFinite(ChainBounceRadius) && ChainBounceRadius > 0
			&& float.IsFinite(HopInterval) && HopInterval >= 0
			&& (Targeting != SpellTargetingKind.Forward || (float.IsFinite(AimingAngle) && AimingAngle > 0 && float.IsFinite(ScatterSpacing) && ScatterSpacing >= 0));
	}

	/// <summary>Damage per hit, a splash's share below the full hit, the direct hit's effect, the waves and the relay.</summary>
	public IEnumerable<string> DescribeLevel(in SpellPower power)
	{
		if (!IsValidLevel(power.Level)) return [];
		AttackStats hit = power.ResolveDamage(DamageScaleByLevel[power.Level - 1]);
		List<string> lines = [SpellLevels.Damage(hit) + " per hit"];
		if ((SplashOnImpact || IsAreaTargeting) && SplashDamageScale < 1) lines.Add($"{SplashDamageScale:0%} to those beside it");
		if (PayloadAt(power.Level).Describe(hit) is { } effect) lines.Add(effect);
		int waves = WavesAt(power.Level);
		if (waves > 1) lines.Add($"{waves} waves");
		if (RelaysThroughCaster && Delivery == TargetDeliveryKind.Chain) lines.Add("Bounces back through you");
		return lines;
	}
}
