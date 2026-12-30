using System.Linq;
using Godot;

/// <summary>
/// Lies around as puddles, which run together and pull themselves up into the body. A small body needs none and rises
/// out of its own melted pose (<see cref="SeepSpawnComponent"/>).
/// </summary>
[GlobalClass]
public partial class PuddleSpawnComponent : SpawnAnimationComponent
{
	/// <summary>The puddles around the body, authored where they lie and hidden outside the entrance.</summary>
	[Export] public Node3D[] Puddles { get; set; } = [];
	/// <summary>Rig clip between the flat pose and the standing one.</summary>
	[Export] public CombatAnimationComponent Pose { get; set; }
	[Export] public StringName RiseClip { get; set; } = "Rise";
	/// <summary>How long the puddles take to run together; the body rises meanwhile.</summary>
	[Export(PropertyHint.Range, "0.1,5,0.05,suffix:s")] public float GatherSeconds { get; set; } = 1.2f;
	/// <summary>Optional shake as the body slaps down on its foot, and when in the clip it does.</summary>
	[Export] public CameraShakeProfile Slap { get; set; }
	[Export(PropertyHint.Range, "0,5,0.05,suffix:s")] public float SlapSeconds { get; set; } = 1.45f;

	/// <summary>The puddles running together.</summary>
	[Export] public SoundCueProfile GatherCue { get; set; }
	[Export] public SoundCueProfile SlapCue { get; set; }

	private Transform3D[] _lying;
	private float _elapsed;

	public override void _Ready()
	{
		_lying = [.. Puddles.Select(puddle => puddle.Transform)];
		foreach (var puddle in Puddles) puddle.Visible = false;
	}

	public override void Begin()
	{
		_elapsed = 0;
		Pose.BeginPose(this, RiseClip);
		Pose.SamplePose(this, 0);
		Gather(0);
		foreach (var puddle in Puddles)
		{
			puddle.Visible = true;
			puddle.ResetPhysicsInterpolation();
		}
	}

	public override bool Advance(double delta)
	{
		if (_elapsed == 0) GatherCue?.EmitFrom(this);
		float previous = _elapsed;
		_elapsed += (float)delta;
		Pose.SamplePose(this, _elapsed);
		Gather(Mathf.Min(1, _elapsed / GatherSeconds));
		if (previous < SlapSeconds && _elapsed >= SlapSeconds)
		{
			Slap?.EmitAt(GlobalPosition);
			SlapCue?.EmitFrom(this);
		}
		return _elapsed >= Pose.PoseLength(this);
	}

	/// <summary>They set off one after another, so the goo streams in rather than shrinking all at once.</summary>
	private void Gather(float t)
	{
		for (int i = 0; i < Puddles.Length; i++)
		{
			var lying = _lying[i];
			float start = .3f * i / Puddles.Length;
			float run = Mathf.SmoothStep(start, start + .7f, t);
			Puddles[i].Transform = new Transform3D(lying.Basis.Scaled(Vector3.One * Mathf.Lerp(1, .25f, run * run)), lying.Origin * (1 - run));
			if (run >= 1) Puddles[i].Visible = false;
		}
	}

	public override void Finish()
	{
		Pose.EndPose(this);
		foreach (var puddle in Puddles) puddle.Visible = false;
	}
}
