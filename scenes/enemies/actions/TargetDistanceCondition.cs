using Godot;

/// <summary>
/// Holds while the actor's current target stands within a horizontal distance band, letting self-targeted defensive
/// casts (such as Stone Golem's Stone Skin) trigger only when the hero fights from outside melee reach.
/// </summary>
[Tool]
[GlobalClass]
public partial class TargetDistanceCondition : MonsterActionCondition
{
	[Export(PropertyHint.Range, "0,40,0.1,suffix:m")] public float MinimumDistance { get; set; }
	[Export(PropertyHint.Range, "0,40,0.1,suffix:m")] public float MaximumDistance { get; set; } = 40f;
	[Export] public bool RequireLineOfSight { get; set; } = true;

	public override bool IsMet(EnemyContext context, Node3D target) =>
		GodotObject.IsInstanceValid(context.Target)
		&& context.HorizontalTargetDistance >= MinimumDistance
		&& context.HorizontalTargetDistance <= MaximumDistance
		&& (!RequireLineOfSight || context.HasLineOfSightToTarget());

	public override void Validate(MonsterValidationContext context) =>
		context.Check(float.IsFinite(MinimumDistance) && MinimumDistance >= 0
			&& float.IsFinite(MaximumDistance) && MaximumDistance >= MinimumDistance,
			"TargetDistanceCondition requires 0 <= MinimumDistance <= MaximumDistance.");
}
