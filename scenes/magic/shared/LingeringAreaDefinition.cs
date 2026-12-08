using Godot;
using System.Collections.Generic;

/// <summary>Data for an area that remains active while its authored visual plays; its <see cref="Delivery"/> shapes the contacts.</summary>
[GlobalClass]
public partial class LingeringAreaDefinition : SpellContactDefinition
{
	/// <summary>The shape of the field's contacts: sweeping flames, falling shards or a repelling wall (<see cref="LingeringDelivery"/>).</summary>
	[Export] public LingeringDelivery Delivery { get; set; }
	[Export] public float[] RadiusByLevel { get; set; } = [3.5f, 5f, 6.5f];
	/// <summary>Damage per contact as a multiple of the caster's weapon hit: per touch, shard or repel, as the delivery lands them.</summary>
	[Export] public float[] DamageScaleByLevel { get; set; } = [.375f, .4125f, .45f];
	public int LevelCount => System.Math.Min(SpellLevels.Max, System.Math.Min(RadiusByLevel?.Length ?? 0, DamageScaleByLevel?.Length ?? 0));
	public bool IsValidLevel(int level)
	{
		int i = level - 1;
		return IsNamed && Delivery != null && i >= 0 && i < LevelCount
			&& IsValidPayload
			&& float.IsFinite(RadiusByLevel[i]) && RadiusByLevel[i] > 0
			&& float.IsFinite(DamageScaleByLevel[i]) && DamageScaleByLevel[i] > 0
			&& Delivery.IsValidLevel(level);
	}

	/// <summary>Damage per contact, the effect each contact carries and the exposure it leaves.</summary>
	public IEnumerable<string> DescribeLevel(in SpellPower power)
	{
		if (!IsValidLevel(power.Level)) return [];
		AttackStats contact = power.ResolveDamage(DamageScaleByLevel[power.Level - 1]);
		var lines = new List<string> { $"{SpellLevels.Damage(contact)} per {Delivery.ContactName}" };
		lines.AddRange(Effect.DescribeAll(Effects, power.Level, contact));
		return lines;
	}
}
