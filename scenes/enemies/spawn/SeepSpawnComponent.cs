using Godot;

/// <summary>Seeps out of the floor melted flat, then pulls itself up: its melting death, played backwards.</summary>
[GlobalClass]
public partial class SeepSpawnComponent : SpawnAnimationComponent
{
	[Export] public Node3D Model { get; set; }
	[Export] public CombatAnimationComponent Pose { get; set; }
	/// <summary>Rig clip from the standing pose to the flat one.</summary>
	[Export] public StringName MeltClip { get; set; } = "";
	/// <summary>How long the flat body spreads before it rises.</summary>
	[Export(PropertyHint.Range, "0.05,3,0.05,suffix:s")] public float SeepSeconds { get; set; } = .6f;

	[Export] public SoundCueProfile SeepCue { get; set; }

	private Transform3D _rest;
	private float _elapsed;

	public override void Begin()
	{
		_elapsed = 0;
		_rest = Model.Transform;
		Pose.BeginPose(this, MeltClip);
		Sample();
	}

	public override bool Advance(double delta)
	{
		if (_elapsed == 0) SeepCue?.EmitFrom(this);
		_elapsed += (float)delta;
		Sample();
		return _elapsed - SeepSeconds >= Pose.PoseLength(this);
	}

	private void Sample()
	{
		Pose.SamplePose(this, Pose.PoseLength(this) - Mathf.Max(0, _elapsed - SeepSeconds));
		// Fast at first, like something poured out.
		float spread = 1 - Mathf.Pow(1 - Mathf.Min(1, _elapsed / SeepSeconds), 2);
		Model.Transform = new Transform3D(_rest.Basis.Scaled(Vector3.One * Mathf.Lerp(.08f, 1, spread)), _rest.Origin);
	}

	public override void Finish()
	{
		Pose.EndPose(this);
		Model.Transform = _rest;
	}
}