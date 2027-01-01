using Godot;

/// <summary>
/// Comes out of a parent body: it flies from there on an arc, still tied to it by a strand that thins and parts, and
/// settles at its reserved position. A cube sheds its blobs this way and a spider nest flings out its brood.
/// </summary>
[GlobalClass]
public partial class BirthSpawnComponent : SpawnAnimationComponent
{
	[Export] public Node3D Model { get; set; }
	/// <summary>What ties it to its parent on the way; none for one that just jumps out.</summary>
	[Export] public MeshInstance3D Strand { get; set; }
	[Export] public CpuParticles3D Droplets { get; set; }
	[Export] public float Duration { get; set; } = .95f;
	[Export] public float Stagger { get; set; } = .13f;
	/// <summary>How far above the parent's <see cref="SpawnAnimationComponent.SummonerPosition"/> it comes out.</summary>
	[Export] public float ReleaseHeight { get; set; } = 1.35f;
	/// <summary>How high it flies above the straight way down.</summary>
	[Export(PropertyHint.Range, "0,4,0.05,suffix:m")] public float ArcHeight { get; set; } = .875f;
	/// <summary>How many times it turns head over heels on the way.</summary>
	[Export(PropertyHint.Range, "0,3,1")] public int Somersaults { get; set; }
	[Export(PropertyHint.Range, "0.01,1,0.01,suffix:m")] public float StrandThickness { get; set; } = .44f;
	/// <summary>How far it is squashed as it arrives: soft bodies most, one that stays in the air not at all.</summary>
	[Export(PropertyHint.Range, "0,0.6,0.01")] public float Squash { get; set; } = .42f;
	/// <summary>The bud tearing off and landing.</summary>
	[Export] public SoundCueProfile SplitCue { get; set; }
	private const float Landing = .7f;
	private Transform3D _rest;
	private Vector3 _origin;
	private float _elapsed;
	private bool _tied;

	public override void Begin()
	{
		_rest = Model.Transform;
		_elapsed = -Stagger * BatchIndex;
		_origin = (SummonerPosition ?? GlobalPosition) + Vector3.Up * ReleaseHeight;
		Model.Visible = false;
		if (Strand != null) Strand.Visible = false;
		_tied = false;
	}

	public override bool Advance(double delta)
	{
		float previous = _elapsed;
		_elapsed += (float)delta;
		if (_elapsed <= 0) return false;
		if (previous <= 0) SplitCue?.EmitFrom(this);
		if (_elapsed >= Duration) return true;
		float t = _elapsed / Duration;
		if (t >= Landing && previous < Duration * Landing) Droplets?.SetEmitting(true);

		// Stretch along the split direction, then compress on contact and rebound.
		float flight = Mathf.Min(1, t / Landing);
		float settle = Mathf.Max(0, (t - Landing) / (1 - Landing));
		float size = Mathf.Lerp(.25f, 1, Mathf.SmoothStep(0, .7f, flight));
		float squash = Squash * Mathf.Cos(settle * Mathf.Tau * 1.4f) * (1 - settle) * (1 - settle)
			* Mathf.SmoothStep(.88f, 1, flight);
		float stretch = .45f * Mathf.Sin(Mathf.Pi * flight);
		float width = 1 + squash * .55f;
		float height = (1 - squash) / (1 + stretch);
		Vector3 radial = (GlobalPosition - _origin).Horizontal().Normalized();
		Basis outward = radial.IsZeroApprox() ? Basis.Identity : Basis.LookingAt(radial);
		// About its middle rather than its feet.
		var tumble = new Basis(outward.X, -Mathf.Tau * Somersaults * Mathf.SmoothStep(0, 1, flight));
		var middle = Vector3.Up * (.3f * size);
		var deform = tumble * outward * Basis.FromScale(new Vector3(width, height, width + stretch) * size) * outward.Transposed();
		var feet = _origin.Lerp(GlobalPosition, flight) + radial * (.34f * Mathf.Sin(Mathf.Pi * flight)) + Vector3.Up * (4 * ArcHeight * flight * (1 - flight)
			+ .15f * Mathf.Sin(Mathf.Pi * settle));
		// A flyer's body rides above its feet.
		feet += Model.GetParentNode3D().GlobalBasis * _rest.Origin * size;
		Model.GlobalTransform = new Transform3D(deform * Model.GetParentNode3D().GlobalBasis * _rest.Basis, feet + middle - tumble * middle);
		Model.Visible = true;
		if (previous <= 0) Model.ResetPhysicsInterpolation();
		StretchStrand(feet + Vector3.Up * (.48f * height * size), flight);
		return false;
	}

	private void StretchStrand(Vector3 tip, float flight)
	{
		if (Strand == null) return;
		Vector3 delta = tip - _origin;
		Strand.Visible = flight < .96f && !delta.Horizontal().IsZeroApprox();
		if (!Strand.Visible) return;
		bool first = !_tied;
		_tied = true;
		float thickness = StrandThickness * (1 - Mathf.SmoothStep(.64f, .96f, flight));
		var basis = Basis.LookingAt(delta) * Basis.FromScale(new Vector3(thickness, thickness, delta.Length() * .56f));
		Strand.GlobalTransform = new Transform3D(basis, _origin + delta * .5f);
		if (first) Strand.ResetPhysicsInterpolation();
	}

	public override void Finish()
	{
		if (Strand != null) Strand.Visible = false;
		Model.Transform = _rest;
		Model.Visible = true;
	}
}