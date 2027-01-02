using Godot;

/// <summary>
/// Default state when no target is known: the enemy wanders around its spawn point and keeps
/// scanning for a player. The roam target, roam pause, and "have a roam target" flag are state-local
/// and persist across re-entry (the single instance is reused for the enemy's lifetime), matching
/// the original per-component roam fields. A monster with amnesia (<see cref="EnemyBase.IsAmnesiac"/>) first walks off,
/// away from where its target stood.
/// </summary>
public sealed class PatrollingState : IEnemyState
{
	public EnemyBehaviorState Id => EnemyBehaviorState.Patrolling;

	/// <summary>How far a monster with amnesia walks off, and the shorter ways it settles for in a tight place.</summary>
	private static readonly float[] WalkOffDistances = [9, 6, 3];
	/// <summary>Turns from straight away to try, so it goes around what stands behind it.</summary>
	private static readonly float[] WalkOffTurns = [0, 35, -35, 70, -70, 100, -100];

	private bool _hasRoamTarget;
	private Vector3 _roamTargetPosition;
	private Cooldown _roamPauseCooldown;
	private bool _needsInitialPause = true;

	public void Enter(EnemyContext ctx)
	{
		if (!ctx.Actor.IsAmnesiac) return;
		_needsInitialPause = false;
		_roamPauseCooldown.Start(0);
	}

	/// <summary>
	/// Leaving patrol abandons any in-progress roam target, so a later return to patrol picks a fresh
	/// destination instead of resuming a stale one. (The original cleared this whenever the behavior
	/// became anything other than Patrolling.)
	/// </summary>
	public void Exit(EnemyContext ctx)
	{
		_hasRoamTarget = false;
	}

	public EnemyBehaviorState? Update(EnemyContext ctx, double delta)
	{
		if (_needsInitialPause)
		{
			_needsInitialPause = false;
			// Stagger the first roam so freshly spawned enemies don't all step off at once.
			_roamPauseCooldown.Start(ctx.RandomRange(0, ctx.Profile.RoamPauseMax));
		}

		if (ctx.ShouldScanForTarget() && ctx.LookForNewTarget())
		{
			return EnemyBehaviorState.Chasing;
		}

		Roam(ctx, delta);
		return null;
	}

	private void Roam(EnemyContext ctx, double delta)
	{
		if (!_roamPauseCooldown.IsReady)
		{
			_roamPauseCooldown.Tick(delta);
			ctx.Movement.Stop();
			return;
		}

		if (!_hasRoamTarget)
		{
			if (!(ctx.Actor.IsAmnesiac ? TryWalkOff(ctx) : TrySetRoamTarget(ctx)))
			{
				StartRoamPause(ctx);
				ctx.Movement.Stop();
				return;
			}
		}

		bool done = ctx.Actor.GlobalPosition.DistanceTo(_roamTargetPosition) <= ctx.Profile.RoamTargetDistance
			|| !ctx.Navigation.MoveTo(_roamTargetPosition) || ctx.Navigation.HasArrived;
		if (!done && !ctx.Navigation.IsStuck) return;
		// Arrived, unreachable, or stuck mid-roam: drop this destination and pause before trying a new one.
		if (!done) GameDebug.Ai($"{ctx.Actor.Name} appears stuck while patrolling; abandoning roam target.");
		_hasRoamTarget = false;
		StartRoamPause(ctx);
		ctx.Navigation.Stop();
	}

	private bool TrySetRoamTarget(EnemyContext ctx)
	{
		for (int i = 0; i < ctx.Profile.RoamTargetAttempts; i++)
		{
			float angle = ctx.RandomRange(0, Mathf.Pi * 2.0f);
			float distance = ctx.RandomRange(ctx.Profile.RoamRadius * 0.25f, ctx.Profile.RoamRadius);
			Vector3 offset = new(Mathf.Cos(angle) * distance, 0, Mathf.Sin(angle) * distance);
			if (!ctx.Navigation.TryFindTraversable(ctx.HomePosition + offset, ctx.Profile.RoamRadius, out Vector3 targetPosition)
				|| targetPosition.DistanceTo(ctx.HomePosition) > ctx.Profile.RoamRadius
				|| targetPosition.DistanceTo(ctx.Actor.GlobalPosition) <= ctx.Profile.RoamTargetDistance)
			{
				continue;
			}

			_roamTargetPosition = targetPosition;
			_hasRoamTarget = true;
			return true;
		}

		return false;
	}

	/// <summary>Picks a spot away from where the forgotten target stood, as straight away as the room allows.</summary>
	private bool TryWalkOff(EnemyContext ctx)
	{
		Vector3 position = ctx.Actor.GlobalPosition;
		if (!(position - ctx.LastKnownTargetPosition).TryNormalizeHorizontal(out Vector3 away)) away = ctx.Actor.GlobalBasis.Z;
		foreach (float distance in WalkOffDistances)
		{
			foreach (float turn in WalkOffTurns)
			{
				Vector3 spot = position + away.Rotated(Vector3.Up, Mathf.DegToRad(turn)) * distance;
				if (!ctx.Navigation.CanTravelTo(spot)) continue;
				_roamTargetPosition = spot;
				_hasRoamTarget = true;
				return true;
			}
		}
		return false;
	}

	private void StartRoamPause(EnemyContext ctx)
	{
		_roamPauseCooldown.Start(ctx.RandomRange(ctx.Profile.RoamPauseMin, ctx.Profile.RoamPauseMax));
	}
}
