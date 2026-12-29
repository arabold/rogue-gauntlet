using Godot;

/// <summary>
/// Hangs in the chains of its stage and throws itself against them until one after the other snaps, then charges to
/// where it fights and strikes the ground.
/// </summary>
[GlobalClass]
public partial class TearFreeSpawnComponent : StagedSpawnComponent
{
	[ExportGroup("Chains")]
	/// <summary>Where on its arms the stage's chains end, in the order of <see cref="EntranceStage.Chains"/>.</summary>
	[Export] public Node3D[] Wrists { get; set; } = [];
	/// <summary>From hanging in the chains to standing free.</summary>
	[Export] public StringName StruggleClip { get; set; } = "";
	/// <summary>When it throws itself against the chains, in the clip.</summary>
	[Export] public float[] Lunges { get; set; } = [];
	[Export] public CameraShakeProfile LungeShake { get; set; }
	/// <summary>When each chain snaps, in the clip and in the order of <see cref="Wrists"/>.</summary>
	[Export] public float[] Snaps { get; set; } = [];
	[Export] public CameraShakeProfile SnapShake { get; set; }

	/// <summary>When it roars at its freedom, in the clip.</summary>
	[Export(PropertyHint.Range, "0,6,0.01,suffix:s")] public float RoarMoment { get; set; }

	[Export] public SoundCueProfile LungeCue { get; set; }
	[Export] public SoundCueProfile SnapCue { get; set; }
	[Export] public SoundCueProfile RoarCue { get; set; }

	private float _struggleSeconds = 1;

	protected override float OpeningSeconds => _struggleSeconds;

	public override void Begin()
	{
		base.Begin();
		Pose.BeginPose(this, StruggleClip);
		_struggleSeconds = (float)Pose.PoseLength(this);
		for (int i = 0; i < Wrists.Length; i++) Stage.Chains[i].Hold(Wrists[i]);
	}

	protected override void Open()
	{
		if (Reaches(0))
			foreach (var chain in Stage.Chains) chain.Wake();
		Pose.SamplePose(this, Elapsed);
		foreach (float lunge in Lunges)
		{
			if (!Reaches(lunge)) continue;
			LungeShake?.EmitAt(GlobalPosition);
			LungeCue?.EmitFrom(this);
		}
		for (int i = 0; i < Snaps.Length; i++)
		{
			if (!Reaches(Snaps[i])) continue;
			Stage.Chains[i].Snap();
			SnapShake?.EmitAt(GlobalPosition);
			SnapCue?.EmitFrom(this);
		}
		if (Reaches(RoarMoment))
		{
			LungeShake?.EmitAt(GlobalPosition);
			RoarCue?.EmitFrom(this);
		}
	}

	public override void Finish()
	{
		if (IsInstanceValid(Stage))
			foreach (var chain in Stage.Chains) chain.Snap(sparks: false);
		base.Finish();
	}
}
