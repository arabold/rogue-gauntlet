using Godot;

/// <summary>A started attack or cast, including its optional retreat after normal recovery.</summary>
public sealed class MonsterTimedRun(MonsterAction action, Node3D target, AttackSlotsComponent heldSlots,
	AttackController controller, AttackIdentity execution, DashProfile retreat = null) : MonsterActionRun(action, target, heldSlots)
{
	public AttackIdentity Execution { get; } = execution;

	private DashComponent _dash;
	private AttackIdentity _retreatExecution;
	private bool _retreatAttempted;

	private bool IsAttacking => GodotObject.IsInstanceValid(controller) && controller.IsAttacking
		&& controller.CurrentExecutionId == Execution;

	private bool CanRetreat => retreat != null && !_retreatAttempted && GodotObject.IsInstanceValid(controller)
		&& controller.CurrentExecutionId == Execution && controller.LastCompletedExecutionId == Execution;

	private bool IsRetreating => GodotObject.IsInstanceValid(_dash) && _dash.IsRunning(_retreatExecution);

	public override bool IsFinished => !IsAttacking && !CanRetreat && !IsRetreating;

	/// <summary>
	/// Track the target through the wind-up (movement rotation is off while acting), no faster than the attack's authored
	/// turn rate, then hold the committed facing. An early facing lock plus a capped turn lets a target sidestep a swing.
	/// </summary>
	public override void Tick(EnemyContext context, double delta)
	{
		if (!IsAttacking)
		{
			if (CanRetreat) TryRetreat(context);
			return;
		}
		if (!GodotObject.IsInstanceValid(Target) || ReferenceEquals(Target, context.Actor)) return;
		if (controller.HasCommittedFacing) context.Movement.FaceDirection(controller.CommittedFacing);
		else context.Movement.FaceDirection(TargetLead.Predict(Target, controller.CurrentAttack?.LeadsTarget == true ? controller.SecondsToContact : 0)
			- context.Actor.GlobalPosition, controller.CurrentAttack?.WindUpTurnRate ?? 0);
	}

	/// <summary>Backtrack along the swoop's approach while keeping its facing. A new obstruction cancels the retreat.</summary>
	private void TryRetreat(EnemyContext context)
	{
		_retreatAttempted = true;
		if (context.Actor.IsDead || !AttackController.IsLivingTarget(Target)) return;
		Vector3 facing = controller.CommittedFacing;
		_dash = context.Actor.DashComponent;
		if (_dash != null && context.Navigation?.HasClearDash(-facing, retreat.Distance) == true)
			_dash.TryDash(retreat, -facing, out _retreatExecution, facing);
	}

	public override void Cancel()
	{
		_retreatAttempted = true;
		if (IsAttacking) controller.CancelAttack();
		if (IsRetreating) _dash.Cancel();
	}
}
