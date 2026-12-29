using Godot;

/// <summary>
/// Gives an effect scene its sound: a child of an impact, blast or area effect that plays <see cref="Cue"/> once where the
/// effect appears, on every spawn from the pool. An effect that starts late sounds when its <see cref="Timeline"/> starts.
/// </summary>
[GlobalClass]
public partial class EffectSoundComponent : Node, IPooledNode
{
	[Export] public SoundCueProfile Cue { get; set; }
	/// <summary>Optional: waits for this timeline's start instead of the scene's first frame.</summary>
	[Export] public VisualEffectTimeline Timeline { get; set; }

	public override void _Ready() => OnSpawnedFromPool();

	public void OnSpawnedFromPool() => SetProcess(Cue != null);
	public void OnDespawnedToPool() => SetProcess(false);

	/// <summary>Spawners place an effect after it enters the tree, so its position holds from the first frame on.</summary>
	public override void _Process(double delta)
	{
		if (Timeline is { Started: false }) return;
		SetProcess(false);
		if (GetParent() is Node3D effect) SignalBus.EmitWorldSoundEmitted(Cue, effect, effect.GlobalPosition);
	}
}
