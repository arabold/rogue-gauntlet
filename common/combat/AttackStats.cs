using Godot;
using System;

/// <summary>
/// The damage range and critical-hit chance of one hit, resolved per attack (see <see cref="PlayerStats.ResolveAttack"/>),
/// and the one rule that rolls it: an amount from the range, then a critical check that multiplies it. Melee contacts,
/// projectiles and spells all roll through it, so a seeded run draws in the same order wherever the hit lands.
/// </summary>
public readonly record struct AttackStats(float MinDamage, float MaxDamage, float CritChance)
{
	public const float CriticalMultiplier = 2;
	public float CriticalBonus { get; init; }
	public WeaponCurseReceipt Payment { get; init; }

	/// <summary>Keep the off hand's part of the range so the one roll can price each hand's element exactly.</summary>
	public WeaponBonuses Bonuses { get; init; }
	public float OffhandMin { get; init; }
	public float OffhandMax { get; init; }

	/// <summary>The mean non-critical hit, for effects that need one number, such as a ward's capacity.</summary>
	public float Average => (MinDamage + MaxDamage) / 2;

	/// <summary>Damage in the whole points players read, halves rounded up.</summary>
	public static float Points(float damage) => MathF.Round(damage, MidpointRounding.AwayFromZero);

	/// <summary>A damage range as players read it, in whole points: "6–14", or "9" when both ends round alike.</summary>
	public static string FormatRange(float min, float max)
	{
		float low = Points(min), high = Points(max);
		return low == high ? $"{low:0}" : $"{low:0}–{high:0}";
	}

	/// <summary>The range multiplied by <paramref name="scale"/>; the critical chance stays.</summary>
	public AttackStats Scaled(float scale) => Mathf.IsEqualApprox(scale, 1f) ? this : this with
	{
		MinDamage = MinDamage * scale, MaxDamage = MaxDamage * scale,
		OffhandMin = OffhandMin * scale, OffhandMax = OffhandMax * scale,
	};

	/// <summary>Draws the amount from the range, then the critical check; the amount includes the critical multiplier.</summary>
	public (float Amount, bool Critical) Roll(RandomNumberGenerator random) => Roll(random, out _);

	/// <summary>Split the rolled amount at the same point in both hands' ranges, without another random draw.</summary>
	public (float Amount, bool Critical) Roll(RandomNumberGenerator random, out WeaponBonuses bonuses)
	{
		float amount = random.RandfRange(MinDamage, MaxDamage);
		bonuses = Bonuses;
		if (Bonuses.Total > 0 && OffhandMax > 0 && amount > 0)
		{
			float through = MaxDamage > MinDamage ? (amount - MinDamage) / (MaxDamage - MinDamage) : 0;
			float share = Mathf.Clamp(Mathf.Lerp(OffhandMin, OffhandMax, through) / amount, 0, 1);
			bonuses = new(Bonuses.Main.Scaled(1 - share), Bonuses.Offhand.Scaled(share));
		}
		bool critical = random.Randf() < CritChance;
		return (critical ? amount * (CriticalMultiplier + CriticalBonus) : amount, critical);
	}
}