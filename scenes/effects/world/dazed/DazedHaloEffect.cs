using Godot;

/// <summary>
/// Rotating rings and orbiting stars shown while an actor is dazed, staggered or paralyzed. They turn just above the
/// actor's head and follow it through every animation (<see cref="HeadTop"/>, measured from the model its
/// <see cref="WorldEffectHost.SurfaceController"/> dresses), so a nod, a lean or a run never sinks the head into them.
/// An actor without a measurable model keeps them at the definition's anchor.
/// </summary>
[GlobalClass]
public partial class DazedHaloEffect : WorldEffectInstance
{
	[Export] public Node3D HaloPivot { get; set; }
	[Export] public Node3D OuterRing { get; set; }
	[Export] public Node3D InnerRing { get; set; }
	[Export] public Node3D StarOrbit { get; set; }
	[Export] public float SpinSpeed { get; set; } = 3.6f;
	[Export] public float WobbleAmplitude { get; set; } = 0.055f;
	/// <summary>Meters between the top of the head (or the hat on it) and the centre of the rings.</summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float Clearance { get; set; } = 0.12f;
	/// <summary>
	/// The overhead anchor's height above the feet at which the halo shows at its authored size; taller actors get a
	/// larger halo, smaller ones a smaller one, within <see cref="MinimumScale"/> and <see cref="MaximumScale"/>.
	/// </summary>
	[Export(PropertyHint.Range, "0.5,6,0.05")] public float ReferenceHeight { get; set; } = 2.6f;
	[Export(PropertyHint.Range, "0.1,3,0.05")] public float MinimumScale { get; set; } = 0.85f;
	[Export(PropertyHint.Range, "0.1,3,0.05")] public float MaximumScale { get; set; } = 1.45f;

	private HeadTop _head;
	private Vector3 _base;
	private float _scale = 1;

	public override void Start(WorldEffectHost host, uint seed)
	{
		_scale = Mathf.Max(0.01f, Mathf.Abs(GlobalBasis.Scale.Y));
		_head = HeadTop.Measure(host?.SurfaceController?.Target);
		float anchorHeight = host?.OverheadAnchor is { } anchor ? anchor.GlobalPosition.Y - host.GlobalPosition.Y : ReferenceHeight;
		float size = Mathf.Clamp(anchorHeight / ReferenceHeight, MinimumScale, MaximumScale);
		base.Start(host, seed);
		if (HaloPivot != null) HaloPivot.Scale = Vector3.One * (size / _scale);
		ApplyVisuals();
	}

	protected override void ApplyVisuals()
	{
		base.ApplyVisuals();
		float t = VisualTime;
		if (HaloPivot != null)
		{
			if (_head?.IsValid == true) _base = _head.In(this) + Vector3.Up * (Clearance / _scale);
			HaloPivot.Position = _base + Vector3.Up * (Mathf.Sin(t * 4.5f) * WobbleAmplitude / _scale);
			HaloPivot.Rotation = new Vector3(Mathf.Sin(t * 2.8f) * 0.14f, 0, Mathf.Cos(t * 2.8f) * 0.14f);
		}
		if (OuterRing != null) OuterRing.Rotation = new Vector3(0.22f, t * SpinSpeed, 0);
		if (InnerRing != null) InnerRing.Rotation = new Vector3(-0.24f, -t * SpinSpeed * 1.35f, 0);
		if (StarOrbit != null) StarOrbit.Rotation = new Vector3(0, t * SpinSpeed * 0.95f, 0);
	}
}