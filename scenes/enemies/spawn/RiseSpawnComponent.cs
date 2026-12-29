using Godot;

/// <summary>
/// Wakes on a seat it has not left for an age, grey with dust: it lifts its head, stands up, shakes the dust off, walks
/// down to where it fights and strikes the ground.
/// </summary>
[GlobalClass]
public partial class RiseSpawnComponent : StagedSpawnComponent
{
	[ExportGroup("Rise")]
	/// <summary>From sitting to standing on the stage.</summary>
	[Export] public StringName RiseClip { get; set; } = "";
	/// <summary>When the first trickle of dust falls off, in the clip.</summary>
	[Export(PropertyHint.Range, "0,6,0.05,suffix:s")] public float StirMoment { get; set; } = .5f;
	/// <summary>When it starts to shake itself, in the clip.</summary>
	[Export(PropertyHint.Range, "0,6,0.05,suffix:s")] public float ShakeMoment { get; set; } = 2.3f;
	/// <summary>How long until the coat of dust is gone.</summary>
	[Export(PropertyHint.Range, "0.1,3,0.05,suffix:s")] public float ShakeSeconds { get; set; } = .8f;
	[Export] public CameraShakeProfile ShakeOff { get; set; }

	[ExportGroup("Dust")]
	[Export] public SurfaceAppearanceController Surface { get; set; }
	[Export] public SurfaceAppearanceProfile DustCoat { get; set; }
	/// <summary>One-shot trickles while it stirs.</summary>
	[Export] public GpuParticles3D[] Trickle { get; set; } = [];
	/// <summary>One-shot clouds when it shakes itself.</summary>
	[Export] public GpuParticles3D[] Cloud { get; set; } = [];
	/// <summary>The part of the body the dust comes off.</summary>
	[Export] public Node3D DustAnchor { get; set; }

	[ExportGroup("Sound")]
	[Export] public SoundCueProfile StirCue { get; set; }
	[Export] public SoundCueProfile ShakeCue { get; set; }

	private float _riseSeconds = 1;

	protected override float OpeningSeconds => _riseSeconds;

	public override void Begin()
	{
		base.Begin();
		Pose.BeginPose(this, RiseClip);
		_riseSeconds = (float)Pose.PoseLength(this);
		Surface.Acquire(this, "dust_coat", DustCoat, 1);
	}

	protected override void Open()
	{
		Pose.SamplePose(this, Elapsed);
		if (Reaches(StirMoment))
		{
			Shed(Trickle);
			StirCue?.EmitFrom(this);
		}
		float shaking = Elapsed - ShakeMoment;
		if (Reaches(ShakeMoment))
		{
			Shed(Cloud);
			ShakeOff?.EmitAt(GlobalPosition);
			ShakeCue?.EmitFrom(this);
		}
		if (shaking > 0) Surface.SetAmount(this, 1 - shaking / ShakeSeconds);
		if (shaking >= ShakeSeconds) Surface.Release(this);
	}

	private void Shed(GpuParticles3D[] dust)
	{
		foreach (var emitter in dust)
		{
			emitter.GlobalPosition = DustAnchor.GlobalPosition;
			emitter.Restart();
		}
	}

	public override void Finish()
	{
		Surface.Release(this);
		base.Finish();
	}
}
