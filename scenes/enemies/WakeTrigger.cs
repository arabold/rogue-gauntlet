using Godot;

/// <summary>
/// Notices a hero who comes close enough to something lying in wait, and in its sight: a lurking monster
/// (<see cref="AmbushComponent"/>), a nest about to hatch (<see cref="HatchingNest"/>) or one that starts to
/// breed (<see cref="BroodNest"/>). What happens then is up to its owner.
/// </summary>
public sealed class WakeTrigger
{
	// How often it looks for the hero; well under any delay, and cheaper than every tick.
	private const float ScanInterval = .15f;

	private float _near;
	private Cooldown _scan;

	/// <summary>
	/// Looks for the hero from <paramref name="watcher"/> now and then. Returns them once they have stayed within
	/// <paramref name="radius"/> and in sight for <paramref name="delay"/> seconds, otherwise null.
	/// </summary>
	public Player Tick(double delta, Node3D watcher, float radius, float delay, uint mask = WorldSight.Blockers)
	{
		if (!_scan.Tick(delta)) return null;
		_scan.Start(ScanInterval);
		var hero = ClosestPlayer(watcher);
		bool near = hero != null && IsInReach(watcher, hero, radius, mask);
		_near = near ? _near + ScanInterval : 0;
		return near && _near >= delay ? hero : null;
	}

	/// <summary>Forgets how long the hero has been close and looks again on the next tick.</summary>
	public void Reset()
	{
		_near = 0;
		_scan = default;
	}

	/// <summary>Whether <paramref name="hero"/> is within <paramref name="radius"/> of <paramref name="watcher"/> with nothing on <paramref name="mask"/> between them.</summary>
	public static bool IsInReach(Node3D watcher, Player hero, float radius, uint mask = WorldSight.Blockers) =>
		hero.GlobalPosition.HorizontalDistanceTo(watcher.GlobalPosition) <= radius
		&& WorldSight.IsClearPastRailings(watcher.GetWorld3D(), watcher.GlobalPosition + Vector3.Up, hero.GlobalPosition + Vector3.Up, mask);

	/// <summary>The nearest living hero, seen or not; null without one.</summary>
	public static Player ClosestPlayer(Node3D watcher)
	{
		Player closest = null;
		float best = float.PositiveInfinity;
		foreach (Node node in watcher.GetTree().GetNodesInGroup(CombatAllegiance.PlayerGroup))
		{
			if (node is not Player { IsDead: false } player) continue;
			float distance = player.GlobalPosition.DistanceSquaredTo(watcher.GlobalPosition);
			if (distance < best) (best, closest) = (distance, player);
		}
		return closest;
	}
}
