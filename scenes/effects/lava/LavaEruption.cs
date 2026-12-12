using Godot;

/// <summary>
/// One blob of molten lava spat out of a lava lake: it bursts out, arcs, falls back in and splashes, lighting what it
/// passes with its own light. The meteor shower's pieces fly it: <see cref="FallingBodyMotion"/> throws the blob,
/// <see cref="FallingMeteorVisual"/> fades its flames and splashes it back in, and the <see cref="VisualEffectTimeline"/>
/// times its light. Spawn it through <see cref="ScenePool"/> and <see cref="Play"/> it; it returns to the pool once its
/// light has died down. Purely cosmetic: it touches no one.
/// </summary>
[GlobalClass]
public partial class LavaEruption : VisualEffectInstance
{
	[Export] public FallingBodyMotion Fall { get; set; }
	/// <summary>The splash where the blob bursts out of the lava; unassigned, it leaves without one.</summary>
	[Export] public PackedScene LaunchSplash { get; set; }
	/// <summary>
	/// How far below the surface the blob starts and ends: it rises out of the lava and sinks back under it, hidden by
	/// the surface rather than faded out.
	/// </summary>
	[Export(PropertyHint.Range, "0,2,0.01,suffix:m")] public float Depth { get; set; } = .6f;
	/// <summary>Seconds its light glows on under the surface after the blob sinks, a hot spot cooling into the lava.</summary>
	[Export(PropertyHint.Range, "0.05,2,0.05,suffix:s")] public float Afterglow { get; set; } = .5f;

	/// <summary>The lava surface point the blob bursts out of.</summary>
	public Vector3 Launch => GlobalPosition;
	/// <summary>The lava surface point the blob falls back into.</summary>
	public Vector3 Landing => GlobalPosition + new Vector3(Fall.End.X, 0, Fall.End.Z);

	/// <summary>
	/// Throws a blob from <paramref name="launch"/> to <paramref name="landing"/>, both on the lava surface, peaking
	/// <paramref name="rise"/> above it after half of <paramref name="flightTime"/>.
	/// </summary>
	public void Play(Vector3 launch, Vector3 landing, float rise, float flightTime)
	{
		if (Fall == null || Timeline == null) { GD.PushError($"{Name}: assign Fall and Timeline."); ScenePool.Despawn(this); return; }
		GlobalPosition = launch;
		ResetPhysicsInterpolation();
		Fall.Start = Vector3.Down * Depth;
		Fall.End = (landing - launch) with { Y = -Depth };
		Fall.Rise = rise + Depth;
		Fall.FlightTime = flightTime;
		Timeline.Duration = flightTime + Afterglow;
		Timeline.FadeOutStart = flightTime / Timeline.Duration;
		if (LaunchSplash == null) return;
		var splash = ScenePool.Spawn<Node3D>(LaunchSplash, GetParent());
		splash.GlobalPosition = launch;
		splash.ResetPhysicsInterpolation();
	}
}