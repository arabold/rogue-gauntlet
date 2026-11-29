using Godot;

/// <summary>
/// The ground warning one attack execution shows while it winds up, resolved once when it starts: an aimed shot's cone
/// and lane (projectiles and forward spells), a footprint around the attacker (melee contact and area spells), or none
/// for a cast that strikes nothing (heals, buffs, wards).
/// </summary>
public readonly record struct AttackWarning(AttackWarningShape Shape, float Reach = 0, float AimHalfAngleDegrees = 0,
	Vector2[] Footprint = null)
{
	/// <summary>A shot that picks its target ahead of the attacker, within <paramref name="aimHalfAngleDegrees"/> of its facing.</summary>
	public static AttackWarning Aimed(float reach, float aimHalfAngleDegrees) =>
		new(AttackWarningShape.Aimed, reach, aimHalfAngleDegrees, []);

	/// <summary>A ground outline in actor-local XZ (see <see cref="MeleeAttackProfile.FootprintOutline"/>).</summary>
	public static AttackWarning Covering(Vector2[] footprint) => new(AttackWarningShape.Footprint, Footprint: footprint);

	/// <summary>Everything within <paramref name="radius"/> of the attacker.</summary>
	public static AttackWarning Circle(float radius) => Covering(MeleeAttackProfile.RadialOutline(radius));
}

public enum AttackWarningShape { None, Aimed, Footprint }
