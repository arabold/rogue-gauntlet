using Godot;

/// <summary>Break the ground around a spawn clip or lift a creature without one through the breach.</summary>
[GlobalClass]
public partial class GroundSpawnComponent : SpawnAnimationComponent
{
	[Export] public Node3D Model { get; set; }
	[Export] public float Stagger { get; set; } = .13f;
	[Export] public float Depth { get; set; } = 1.5f;
	[Export] public float Duration { get; set; } = 1f;
	[Export] public CpuParticles3D Sparks { get; set; }
	/// <summary>Optional rig clip sampled as a creature pushes up through the opening.</summary>
	[Export] public CombatAnimationComponent Pose { get; set; }
	[Export] public StringName RiseClip { get; set; } = "";
	[Export] public AnimationTree Animation { get; set; }
	[Export] public MeshInstance3D Cracks { get; set; }
	[Export] public CpuParticles3D Rubble { get; set; }
	[Export] public CpuParticles3D Dust { get; set; }
	private Transform3D _rest;
	private float _elapsed;
	private static Mesh _stone;
	private AnimationNodeStateMachinePlayback _playback;
	private static readonly StringName Progress = "progress";
	private static readonly StringName StartState = "Start";
	private static readonly StringName SpawnState = "Spawn";

	/// <summary>Whether the rig climbs out of the ground through its locomotion tree's own spawn clip.</summary>
	public static bool HasSpawnClip(AnimationTree tree) =>
		tree?.TreeRoot is AnimationNodeStateMachine states && states.HasNode(SpawnState);

	public override void Begin()
	{
		// An entrance can play again, so undo what Finish and the last run left on the breach.
		Cracks.Visible = true;
		Cracks.SetInstanceShaderParameter(Progress, 0f);
		if (Animation != null)
			_playback = Animation.Get("parameters/playback").As<AnimationNodeStateMachinePlayback>();
		else
		{
			_rest = Model.Transform;
			Pose?.BeginPose(this, RiseClip);
			_elapsed = -BatchIndex * Stagger;
			Rise(0);
			Model.ResetPhysicsInterpolation();
		}
		Rubble.Mesh = _stone ??= FacetedRockMesh.Create(new Vector3(.13f, .095f, .11f), 38, null);
		Dust.MaterialOverride = EarthDust.Material(.29f);
		if (_playback != null) BreakGround();
	}

	private void BreakGround()
	{
		Rubble.Emitting = Dust.Emitting = true;
		if (Sparks != null) Sparks.Emitting = true;
	}

	public override bool Advance(double delta)
	{
		float progress;
		if (_playback != null)
		{
			var state = _playback.GetCurrentNode();
			if (state == StartState || state.IsEmpty) return false;
			if (state != SpawnState) return true;
			progress = _playback.GetCurrentPlayPosition() / Mathf.Max(.01f, _playback.GetCurrentLength());
		}
		else
		{
			bool waiting = _elapsed <= 0;
			_elapsed += (float)delta;
			if (_elapsed <= 0) return false;
			if (waiting) BreakGround();
			if (_elapsed >= Duration) return true;
			progress = _elapsed / Duration;
			Rise(progress);
		}
		Cracks.SetInstanceShaderParameter(Progress, progress);
		return false;
	}

	// Lead with the head, then push out of a crouch as the feet clear the floor.
	private void Rise(float t)
	{
		float lift = Mathf.SmoothStep(.06f, .73f, t);
		if (Pose != null)
		{
			// The rig supplies the curl. Let the head clear the floor before it unfurls.
			Model.Position = _rest.Origin + Vector3.Down * Depth * (1 - lift);
			Pose.SamplePose(this, Pose.PoseLength(this) * Mathf.SmoothStep(.44f, 1, t));
			return;
		}
		float tuck = Mathf.Sin(Mathf.Pi * Mathf.SmoothStep(.12f, .96f, t));
		var pitch = new Basis(Vector3.Right, .51f * tuck);
		var scale = new Vector3(1 + .12f * tuck, 1 - .25f * tuck, 1 + .12f * tuck);
		Model.Transform = new Transform3D(pitch * _rest.Basis.Scaled(scale), _rest.Origin + Vector3.Down * Depth * (1 - lift));
	}

	public override void Finish()
	{
		Pose?.EndPose(this);
		if (_playback == null) Model.Transform = _rest;
		if (Sparks != null) Sparks.Emitting = false;
		Cracks.Visible = false;
		Rubble.Emitting = Dust.Emitting = false;
	}
}