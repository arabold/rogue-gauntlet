using Godot;

/// <summary>
/// Holds while the action's target is in <see cref="State"/> (a spider pouncing on a stuck hero, however it got stuck),
/// or, with <see cref="Absent"/>, while it is not (a spider that will not web a hero already stuck). A target that carries
/// no effects is in none.
/// </summary>
[Tool]
[GlobalClass]
public partial class TargetStatusCondition : MonsterActionCondition
{
	[Export] public ActorState State { get; set; } = ActorState.Stunned;
	/// <summary>Hold while the target is not in the state instead.</summary>
	[Export] public bool Absent { get; set; }

	public override bool IsMet(EnemyContext context, Node3D target) =>
		((target as IStatusActor)?.BuffController?.HasState(State) == true) != Absent;

	public override void Validate(MonsterValidationContext context) =>
		context.Check(System.Enum.IsDefined(State), "TargetStatusCondition needs a state to look for.");
}
