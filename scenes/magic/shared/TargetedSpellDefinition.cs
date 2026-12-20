using Godot;
using System.Collections.Generic;

/// <summary>Target count, damage and splash for a focused attack; its <see cref="Delivery"/> shapes the shots.</summary>
[GlobalClass]
public partial class TargetedSpellDefinition : SpellContactDefinition
{
	/// <summary>
	/// The shape of a cast: projectiles, travelling strikes or a chain flown ahead, or strikes falling all around
	/// (<see cref="TargetedDelivery"/>).
	/// </summary>
	[Export] public TargetedDelivery Delivery { get; set; }
	/// <summary>Shots per cast at each level: one per monster aimed at, per wave or per hop, as the delivery spends them.</summary>
	[Export] public int[] TargetsByLevel { get; set; } = [1, 2, 3];
	/// <summary>Damage per hit as a multiple of the caster's weapon hit (see <see cref="SpellPower"/>).</summary>
	[Export] public float[] DamageScaleByLevel { get; set; } = [1, 1.1f, 1.2f];
	/// <summary>Reach of the spell; for forward-facing spells this defaults to 16 matching magic missiles.</summary>
	[Export] public float Radius { get; set; } = AreaSpellTargets.MissileRange;
	/// <summary>
	/// Reach of a strike's splash, or of a focused hit (Chain Lightning) that only hits its own target, measured to the
	/// body's edge (<see cref="AreaSpellTargets.Reaches"/>).
	/// </summary>
	[Export] public float HitRadius { get; set; } = .8f;
	/// <summary>
	/// Share of the hit every monster in a strike's splash takes but the one struck directly, which takes the full hit;
	/// 1 hits everyone in the splash fully. A strike that strikes no one deals this share to everyone it reaches.
	/// </summary>
	[Export(PropertyHint.Range, "0,1,0.05")] public float SplashDamageScale { get; set; } = 1;
	/// <summary>
	/// A strike landing on a point (Ice Lance, Lightning Orb, Brimstone, Rockfall) strikes directly the monster whose body edge
	/// lies this close to it, about the size of the visual; a Fireball strikes whatever its flight touches.
	/// </summary>
	[Export] public float StrikeRadius { get; set; } = .4f;
	/// <summary>Half-cone angle in degrees in which a forward delivery picks its targets (same as magic missiles: 55°).</summary>
	[Export] public float AimingAngle { get; set; } = AreaSpellTargets.MissileAimingAngle;
	/// <summary>Optional standing-ground zone left by impacts or across the cast area.</summary>
	[Export] public StandingGroundProfile Ground { get; set; }
	public int LevelCount => System.Math.Min(SpellLevels.Max, System.Math.Min(TargetsByLevel?.Length ?? 0, DamageScaleByLevel?.Length ?? 0));
	public override float DamageScaleAt(int level) => SpellLevels.At(DamageScaleByLevel, level, 1f);
	public bool IsValidLevel(int level)
	{
		int i = level - 1;
		return IsNamed && Delivery != null && i >= 0 && i < LevelCount
			&& TargetsByLevel[i] > 0 && float.IsFinite(DamageScaleByLevel[i]) && DamageScaleByLevel[i] > 0 && IsValidPayload
			&& float.IsFinite(Radius) && Radius > 0 && float.IsFinite(HitRadius) && HitRadius > 0
			&& SplashDamageScale is >= 0 and <= 1 && float.IsFinite(StrikeRadius) && StrikeRadius >= 0
			&& (Delivery.IsArea || float.IsFinite(AimingAngle) && AimingAngle > 0)
			&& Delivery.IsValidLevel(level)
			&& Ground?.IsValidLevel(level) != false;
	}

	/// <summary>Damage per hit, a splash's share below the full hit, the direct hit's effect, then what its delivery adds.</summary>
	public IEnumerable<string> DescribeLevel(in SpellPower power)
	{
		if (!IsValidLevel(power.Level)) return [];
		AttackStats hit = power.ResolveDamage(DamageScaleByLevel[power.Level - 1]);
		List<string> lines = [SpellLevels.Damage(hit) + " per hit"];
		if (Delivery.Splashes && SplashDamageScale < 1) lines.Add($"{SplashDamageScale:0%} to those beside it");
		lines.AddRange(Effect.DescribeAll(Effects, power.Level, hit, powerScale: power.EffectScale));
		if (Ground != null && Ground.IsValidLevel(power.Level))
			lines.Add($"Ground patch ({Ground.RadiusAt(power.Level):0.#} m) for {Ground.DurationAt(power.Level):0.#} s");
		lines.AddRange(Delivery.DescribeLevel(power.Level));
		return lines;
	}
}
