using Godot;

/// <summary>
/// The cutscene that shows a dead gatekeeper's way out: its seal comes off and its leaves swing open. It plays once the death
/// has played out, wherever the hero is, so nobody misses the way on. Without anybody to see it the door simply opens.
/// </summary>
public partial class WayOutOpening : Cutscene
{
	[ExportGroup("Door")]
	/// <summary>What the camera looks at, relative to the door, whose +Z faces the room.</summary>
	[Export] public Vector3 ShotCenter { get; set; } = new(0, 3, 1);
	/// <summary>Visible height of the shot, in metres.</summary>
	[Export(PropertyHint.Range, "5,32,0.5,suffix:m")] public float ShotSize { get; set; } = 14;
	/// <summary>How far to the side of its front, in degrees, the door may be seen: near enough to head-on to show its ornaments.</summary>
	[Export(PropertyHint.Range, "0,90,1")] public float ShotMaxAngle { get; set; } = 20;

	private Door _door;
	private float _openedAt = -1;

	protected override CameraShot? Shot =>
		IsInstanceValid(_door) ? new CameraShot(_door.ToGlobal(ShotCenter), _door.GlobalBasis.Z, ShotSize, ShotMaxAngle) : null;

	public void Prepare(Level level, Door door)
	{
		Prepare(level);
		_door = door;
	}

	/// <summary>Plays once: the door has only one seal to lose.</summary>
	public override void Play()
	{
		if (IsInstanceValid(_door) && _door.IsSealed) base.Play();
	}

	protected override void OnBegin() => KeepRunning(_door);

	protected override void OnPerform() => Unseal();

	protected override bool Perform()
	{
		if (_openedAt < 0)
		{
			if (_door.SealVisual is { IsClear: false }) return false;
			_door.Open();
			_openedAt = Elapsed;
		}
		return Elapsed >= _openedAt + _door.SwingSeconds;
	}

	protected override void Complete()
	{
		Unseal();
		_door.Open();
	}

	protected override void OnCancelled()
	{
		if (IsInstanceValid(_door)) Complete();
	}

	private void Unseal()
	{
		if (!_door.IsSealed) return;
		_door.Unseal();
		SignalBus.EmitPlayerStatusMessage("The way out stands open.", LogSeverity.Discovery);
	}
}