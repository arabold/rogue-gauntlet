using Godot;

/// <summary>
/// Holds while the action's target has <see cref="Status"/> (a spider pouncing on a webbed hero), or, with
/// <see cref="Absent"/>, while it does not (a spider that will not web a hero already stuck). A target that carries no
/// statuses never has one.
/// </summary>
[Tool]
[GlobalClass]
public partial class TargetStatusCondition : MonsterActionCondition
{
	[Export] public StatusCondition Status { get; set; }
	/// <summary>Hold while the target lacks the status instead.</summary>
	[Export] public bool Absent { get; set; }

	public override bool IsMet(EnemyContext context, Node3D target) =>
		((target as IStatusActor)?.BuffController?.HasCondition(Status) == true) != Absent;

	public override void Validate(MonsterValidationContext context) =>
		context.Check(Status != null, "TargetStatusCondition needs the Status it looks for.");
}
