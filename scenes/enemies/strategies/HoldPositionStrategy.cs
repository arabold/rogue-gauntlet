using Godot;

/// <summary>
/// Never moves: faces its target and attacks whatever comes within reach. For rooted monsters, such as a tentacle in
/// its pool, which a hero beats by fighting it at the bank or simply keeping away.
/// </summary>
[Tool]
[GlobalClass]
public partial class HoldPositionStrategy : EnemyMovementStrategy
{
	public override EnemyMovementIntent Evaluate(EnemyContext context) => new(EnemyMovementGoal.Hold, true);

	/// <summary>It never walks, so it gets at a target only within reach of its ordinary offensive actions.</summary>
	public override bool CanReach(EnemyContext context, Node3D target, bool whenUnknown)
	{
		float reach = 0;
		foreach (var action in context.CombatProfile.Actions)
			if (action is { IsOffensive: true, OpensAmbush: false }) reach = Mathf.Max(reach, action.EffectiveMaximumRange);
		return context.Actor.GlobalPosition.HorizontalDistanceTo(target.GlobalPosition) <= reach;
	}

	public override void Validate(MonsterValidationContext context, EnemyCombatProfile combat) => RequirePrimary(context, combat);
}
