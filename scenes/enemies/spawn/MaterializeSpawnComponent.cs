using Godot;

/// <summary>Unseen until a world effect gathers on its spot and the body condenses out of it, striking a pose.</summary>
[GlobalClass]
public partial class MaterializeSpawnComponent : SpawnAnimationComponent
{
	[Export] public Node3D Model { get; set; }
	[Export] public WorldEffectHost Effects { get; set; }
	/// <summary>Optional burst that marks the empty spot first.</summary>
	[Export] public WorldEffectDefinition Omen { get; set; }
	/// <summary>The burst whose surface brings the body in.</summary>
	[Export] public WorldEffectDefinition Arrival { get; set; }
	/// <summary>How long the omen has the empty spot to itself.</summary>
	[Export(PropertyHint.Range, "0,3,0.05,suffix:s")] public float OmenSeconds { get; set; } = .7f;
	/// <summary>How long the body takes to condense.</summary>
	[Export(PropertyHint.Range, "0.05,3,0.05,suffix:s")] public float CondenseSeconds { get; set; } = .9f;
	/// <summary>Rig clip played from the moment the body starts to show.</summary>
	[Export] public CombatAnimationComponent Pose { get; set; }
	[Export] public StringName Clip { get; set; } = "";
	/// <summary>How long the clip is stretched to; the entrance ends with it.</summary>
	[Export(PropertyHint.Range, "0.1,5,0.05,suffix:s")] public float ClipSeconds { get; set; } = 1.8f;

	/// <summary>Heard while something gathers on the empty spot; the arrival has its own sound.</summary>
	[Export] public SoundCueProfile GatherCue { get; set; }

	private float _elapsed;
	private bool _shown;

	public override void Begin()
	{
		_elapsed = 0;
		_shown = false;
		Model.Visible = false;
	}

	public override bool Advance(double delta)
	{
		if (_elapsed == 0)
		{
			if (Omen != null) Effects.PlayBurst(Omen, Seed);
			GatherCue?.EmitFrom(this);
		}
		_elapsed += (float)delta;
		if (_elapsed < OmenSeconds) return false;
		if (!_shown)
		{
			_shown = true;
			Pose.BeginPose(this, Clip);
			Effects.PlayBurstConfigured(Arrival, Seed, Stretch);
			Model.Visible = true;
		}
		float t = (_elapsed - OmenSeconds) / ClipSeconds;
		Pose.SamplePose(this, Pose.PoseLength(this) * Mathf.Min(1, t));
		return t >= 1;
	}

	private bool Stretch(WorldEffectInstance arrival)
	{
		arrival.Duration = CondenseSeconds;
		return true;
	}

	private uint Seed => (uint)(GetInstanceId() & 0xffffffff);

	public override void Finish()
	{
		Pose.EndPose(this);
		Model.Visible = true;
	}
}
