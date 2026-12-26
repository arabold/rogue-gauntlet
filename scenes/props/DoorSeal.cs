using Godot;

/// <summary>
/// What visibly holds a sealed door shut, such as chains or a lump of slime across its leaves. The <see cref="Door"/> shows
/// it while it is sealed; lifting the seal bursts it.
/// </summary>
[Tool, GlobalClass]
public partial class DoorSeal : Node3D
{
	/// <summary>The pooled effect that flies off the seal as it breaks; none breaks it without one.</summary>
	[Export] public PackedScene Burst { get; set; }
	/// <summary>Where the bursts fly off, relative to the seal.</summary>
	[Export] public Vector3[] BurstPoints { get; set; } = [];

	private const float SwellSeconds = .12f, CollapseSeconds = .22f, Swell = 1.15f;
	private Tween _tween;

	public override void _Ready()
	{
		// The editor keeps showing it, to be placed.
		if (!Engine.IsEditorHint()) Visible = false;
	}

	public void Appear()
	{
		_tween?.Kill();
		Scale = Vector3.One;
		Visible = true;
	}

	/// <summary>Swells and is gone.</summary>
	public void Break()
	{
		if (!Visible) return;
		_tween?.Kill();
		foreach (var point in BurstPoints) ScenePool.SpawnAt<Node3D>(Burst, this, ToGlobal(point));
		_tween = CreateTween();
		_tween.TweenProperty(this, "scale", Vector3.One * Swell, SwellSeconds);
		_tween.TweenProperty(this, "scale", Vector3.One * .01f, CollapseSeconds).SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Quad);
		_tween.TweenCallback(Callable.From(Hide));
	}
}
