using Godot;

/// <summary>Pull a bud from the cube, pinch off its connection, and let it settle at its reserved position.</summary>
[GlobalClass]
public partial class BlobSpawnComponent : SpawnAnimationComponent
{
	[Export] public Node3D Model { get; set; }
	[Export] public MeshInstance3D Strand { get; set; }
	[Export] public CpuParticles3D Droplets { get; set; }
	[Export] public float Duration { get; set; } = .95f;
	[Export] public float Stagger { get; set; } = .13f;
	[Export] public float ReleaseHeight { get; set; } = 1.35f;
	/// <summary>The bud tearing off and landing.</summary>
	[Export] public SoundCueProfile SplitCue { get; set; }
	private const float Landing = .7f;
	private Transform3D _rest;
	private Vector3 _origin;
	private float _elapsed;

	public override void Begin()
	{
		_rest = Model.Transform;
		_elapsed = -Stagger * BatchIndex;
		_origin = (SummonerPosition ?? GlobalPosition) + Vector3.Up * ReleaseHeight;
		Model.Visible = false;
		Strand.Visible = false;
	}

	public override bool Advance(double delta)
	{
		float previous = _elapsed;
		_elapsed += (float)delta;
		if (_elapsed <= 0) return false;
		if (previous <= 0) SplitCue?.EmitFrom(this);
		if (_elapsed >= Duration) return true;
		float t = _elapsed / Duration;
		if (t >= Landing && previous < Duration * Landing) Droplets.Emitting = true;

		// Stretch along the split direction, then compress on contact and rebound.
		float flight = Mathf.Min(1, t / Landing);
		float settle = Mathf.Max(0, (t - Landing) / (1 - Landing));
		float size = Mathf.Lerp(.25f, 1, Mathf.SmoothStep(0, .7f, flight));
		float squash = .42f * Mathf.Cos(settle * Mathf.Tau * 1.4f) * (1 - settle) * (1 - settle)
			* Mathf.SmoothStep(.88f, 1, flight);
		float stretch = .45f * Mathf.Sin(Mathf.Pi * flight);
		float width = 1 + squash * .55f;
		float height = (1 - squash) / (1 + stretch);
		Vector3 radial = (GlobalPosition - _origin).Horizontal().Normalized();
		Basis outward = radial.IsZeroApprox() ? Basis.Identity : Basis.LookingAt(radial);
		var deform = outward * Basis.FromScale(new Vector3(width, height, width + stretch) * size) * outward.Transposed();
		var feet = _origin.Lerp(GlobalPosition, flight) + radial * (.34f * Mathf.Sin(Mathf.Pi * flight)) + Vector3.Up * (3.5f * flight * (1 - flight)
			+ .15f * Mathf.Sin(Mathf.Pi * settle));
		Model.GlobalTransform = new Transform3D(deform * Model.GetParentNode3D().GlobalBasis * _rest.Basis, feet);
		Model.Visible = true;
		if (previous <= 0) Model.ResetPhysicsInterpolation();
		StretchStrand(feet + Vector3.Up * (.48f * height * size), flight);
		return false;
	}

	private void StretchStrand(Vector3 tip, float flight)
	{
		Vector3 delta = tip - _origin;
		Strand.Visible = flight < .96f && !delta.Horizontal().IsZeroApprox();
		if (!Strand.Visible) return;
		float thickness = .44f * (1 - Mathf.SmoothStep(.64f, .96f, flight));
		var basis = Basis.LookingAt(delta) * Basis.FromScale(new Vector3(thickness, thickness, delta.Length() * .56f));
		Strand.GlobalTransform = new Transform3D(basis, _origin + delta * .5f);
	}

	public override void Finish()
	{
		Strand.Visible = false;
		Model.Transform = _rest;
		Model.Visible = true;
	}
}