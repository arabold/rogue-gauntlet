using Godot;

/// <summary>
/// Rotating rings and orbiting stars shown while an actor is dazed, staggered or paralyzed. The definition anchors it
/// overhead, where the actor's nameplate and health bar show (<see cref="WorldEffectHost.OverheadAnchor"/>), and it
/// turns just below that mark, so each actor's authored nameplate height places it over the head.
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
	/// <summary>Meters below the overhead anchor: the gap between the nameplate and the head it floats over.</summary>
	[Export(PropertyHint.Range, "0,2,0.01")] public float AnchorDrop { get; set; } = 0.35f;
	/// <summary>
	/// The overhead anchor's height above the feet at which the halo shows at its authored size; taller actors get a
	/// larger halo, smaller ones a smaller one, within <see cref="MinimumScale"/> and <see cref="MaximumScale"/>.
	/// </summary>
	[Export(PropertyHint.Range, "0.5,6,0.05")] public float ReferenceHeight { get; set; } = 2.6f;
	[Export(PropertyHint.Range, "0.1,3,0.05")] public float MinimumScale { get; set; } = 0.85f;
	[Export(PropertyHint.Range, "0.1,3,0.05")] public float MaximumScale { get; set; } = 1.45f;

	private float _baseHeight;
	private float _localWobble = 0.055f;

	public override void Start(WorldEffectHost host, uint seed)
	{
		float hostScale = Mathf.Max(0.01f, Mathf.Abs(host?.Scale.Y ?? 1f));
		_baseHeight = -AnchorDrop / hostScale;
		_localWobble = WobbleAmplitude / hostScale;
		float anchorHeight = host?.OverheadAnchor is { } anchor ? anchor.GlobalPosition.Y - host.GlobalPosition.Y : ReferenceHeight;
		float size = Mathf.Clamp(anchorHeight / ReferenceHeight, MinimumScale, MaximumScale);
		base.Start(host, seed);
		if (HaloPivot != null)
		{
			HaloPivot.Position = new Vector3(0, _baseHeight, 0);
			HaloPivot.Scale = Vector3.One * (size / hostScale);
		}
		ApplyVisuals();
	}

	protected override void ApplyVisuals()
	{
		base.ApplyVisuals();
		float t = VisualTime;
		if (HaloPivot != null)
		{
			HaloPivot.Position = new Vector3(0, _baseHeight + Mathf.Sin(t * 4.5f) * _localWobble, 0);
			HaloPivot.Rotation = new Vector3(Mathf.Sin(t * 2.8f) * 0.14f, 0, Mathf.Cos(t * 2.8f) * 0.14f);
		}
		if (OuterRing != null) OuterRing.Rotation = new Vector3(0.22f, t * SpinSpeed, 0);
		if (InnerRing != null) InnerRing.Rotation = new Vector3(-0.24f, -t * SpinSpeed * 1.35f, 0);
		if (StarOrbit != null) StarOrbit.Rotation = new Vector3(0, t * SpinSpeed * 0.95f, 0);
	}
}