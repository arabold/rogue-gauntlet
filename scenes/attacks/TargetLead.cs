using Godot;

/// <summary>Where a moving target will be, for attacks that strike ahead of it.</summary>
public static class TargetLead
{
	/// <summary>
	/// <paramref name="target"/>'s position after <paramref name="seconds"/> at its present velocity, but no faster than it
	/// runs, so a dodge still carries it clear of a strike that led it.
	/// </summary>
	public static Vector3 Predict(Node3D target, float seconds)
	{
		if (target is not CharacterBody3D body || seconds <= 0) return target.GlobalPosition;
		var velocity = body.Velocity.Horizontal();
		if (target is Player { MovementComponent: { } movement }) velocity = velocity.LimitLength(movement.Speed * movement.SpeedMultiplier);
		return target.GlobalPosition + velocity * seconds;
	}
}