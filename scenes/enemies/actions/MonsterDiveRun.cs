using Godot;

/// <summary>
/// A started dive: holds the actor's action gate while the wake clip plays backwards, then puts the actor back into
/// hiding at its next spot. A hit that takes the gate (a stagger) keeps it in the open.
/// </summary>
public sealed class MonsterDiveRun(MonsterDiveAction action, Node3D target, EnemyBase actor) : MonsterActionRun(action, target, null)
{
	private ActorActionLease _lease;
	private double _remaining;
	private bool _finished;

	public override bool IsFinished => _finished;

	public void Begin(ActorActionLease lease)
	{
		_lease = lease;
		if (action.TravelCue != null) SignalBus.EmitWorldSoundEmitted(action.TravelCue, actor, actor.GlobalPosition);
		var animation = actor.AttackController.AnimationComponent;
		if (animation == null) return;
		animation.BeginPose(this, actor.AmbushComponent.WakeClip);
		_remaining = animation.PoseLength(this);
		animation.SamplePose(this, _remaining);
	}

	public override void Tick(EnemyContext context, double delta)
	{
		if (_finished) return;
		_remaining -= delta;
		actor.AttackController.AnimationComponent?.SamplePose(this, _remaining);
		if (_remaining > 0) return;
		End();
		actor.ActionGate.Release(_lease);
		var site = action.PickSite(context);
		actor.AmbushComponent.Hide(site, actor.GlobalPosition.HorizontalDistanceTo(site.Origin) / action.TravelSpeed,
			context.RandomRange(action.MinimumPatience, action.MaximumPatience), action.Flees);
	}

	/// <summary>The gate took the actor back before it was gone.</summary>
	public void Interrupted(ActionInterruptReason reason) => End();

	private void End()
	{
		_finished = true;
		if (GodotObject.IsInstanceValid(actor)) actor.AttackController.AnimationComponent?.EndPose(this);
	}

	public override void Cancel()
	{
		if (!_finished) actor.ActionGate.CancelCurrent(ActionInterruptReason.NewAction);
	}
}