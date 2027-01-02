/// <summary>
/// Active pursuit. The enemy follows the target's shared chase field for as long as it can still
/// reach the target, drops to Searching once the target becomes unreachable (a door closed between
/// them, say) or turns invisible, or the enemy is forgetful, and attacks when in range. Retention deliberately does NOT require line of sight: an
/// alerted enemy follows the target around corners and through other doors even when it cannot see the player.
/// </summary>
/// <remarks>
/// Line of sight gates <em>acquisition</em> only (see <see cref="EnemyContext.LookForNewTarget"/> and
/// <see cref="PerceptionComponent"/>); it must not be re-introduced as a chase give-up condition, or
/// an enemy taking the long way around - which loses sight of the player en route - would abandon the
/// chase exactly when it is pursuing correctly. See docs/level-design.md "Chase retention" and
/// "Enemy Door Awareness" for the authoritative rules.
/// </remarks>
public sealed class ChasingState : IEnemyState
{
	public EnemyBehaviorState Id => EnemyBehaviorState.Chasing;

	public void Enter(EnemyContext ctx)
	{
	}

	public EnemyBehaviorState? Update(EnemyContext ctx, double delta)
	{
		if (!ctx.IsTargetStillHostile())
		{
			ctx.Target = null;
			return EnemyBehaviorState.Idle;
		}
		// An invisible hero is searched for where it vanished, and so is any target by a forgetful monster.
		if (ctx.Actor.IsForgetful || ctx.Target is Player { Invisibility.IsInvisible: true } || !ctx.CanReachCurrentTarget())
		{
			return EnemyBehaviorState.Searching;
		}

		ctx.ExecuteTactics();
		return null;
	}

	public void Exit(EnemyContext ctx)
	{
	}

}