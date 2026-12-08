using Godot;

/// <summary>
/// Authoritative, already-resolved presentation data for one attack warning frame. <see cref="Shape"/> says what to draw;
/// <see cref="Length"/> is a circle's radius or an aimed shot's reach, <see cref="Footprint"/> a footprint's outline and
/// <see cref="Directions"/> a spread's lanes (none means one lane along <see cref="Direction"/>).
/// </summary>
public readonly record struct AttackIndicatorFrame(AttackIdentity Execution, AttackIndicatorStage Stage,
	AttackThreatTier ThreatTier, AttackIndicatorShape Shape, Vector3 Origin, Vector3 Direction, float Length,
	Vector2[] Footprint = null, Vector3[] Directions = null, float AimProgress = 1, float AimHalfAngleDegrees = 0);

public enum AttackIndicatorStage { Aiming, Committed, Attacking, Released }

/// <summary>
/// What a warning frame draws, in the shader's <c>shape_mode</c> order (its mode 4, a lob's inward landing ring, is set by
/// that ring's own scene).
/// </summary>
public enum AttackIndicatorShape
{
	/// <summary>An authored ground outline in actor-local XZ, forward -Z (a melee swing, a gaze sector, a charge's run).</summary>
	Footprint,
	/// <summary>Everything within <see cref="AttackIndicatorFrame.Length"/> of the origin.</summary>
	Circle,
	/// <summary>An aimed shot picking its target: a cone of the aim's half angle that narrows to the lane as aim locks.</summary>
	Cone,
	/// <summary>An aimed shot's lane, or one lane per direction of a spread.</summary>
	Line
}
