using Godot;

/// <summary>Overhead rotating rings and orbiting stars shown while an actor is dazed, staggered or paralyzed.</summary>
[GlobalClass]
public partial class DazedHaloEffect : WorldEffectInstance
{
	[Export] public Node3D HaloPivot { get; set; }
	[Export] public Node3D OuterRing { get; set; }
	[Export] public Node3D InnerRing { get; set; }
	[Export] public Node3D StarOrbit { get; set; }
	[Export] public float SpinSpeed { get; set; } = 3.6f;
	[Export] public float WobbleAmplitude { get; set; } = 0.055f;
	[Export] public float HeadClearance { get; set; } = 0.20f;

	private float _baseHeight = 1.95f;
	private float _localWobble = 0.055f;
	private float _localHaloScale = 1.0f;

	public override void Start(WorldEffectHost host, uint seed)
	{
		ResolveHeadPlacement(host, out float actorHeadY, out float actorRadius);
		float hostScaleY = Mathf.Max(0.01f, Mathf.Abs(host?.Scale.Y ?? 1f));
		float hostOffsetY = host?.Position.Y ?? 0f;
		_baseHeight = Mathf.Max(0.15f, (actorHeadY - hostOffsetY) / hostScaleY);
		_localWobble = WobbleAmplitude / hostScaleY;
		float desiredWorldScale = Mathf.Clamp(actorRadius / 0.45f, 0.85f, 1.45f);
		_localHaloScale = desiredWorldScale / hostScaleY;
		base.Start(host, seed);
		if (HaloPivot != null)
		{
			HaloPivot.Position = new Vector3(0, _baseHeight, 0);
			HaloPivot.Scale = Vector3.One * _localHaloScale;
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

	private void ResolveHeadPlacement(WorldEffectHost host, out float actorHeadY, out float actorRadius)
	{
		Node parent = host?.GetParent();
		if (parent == null)
		{
			actorHeadY = 1.95f;
			actorRadius = 0.45f;
			return;
		}
		if (parent.GetNodeOrNull<CollisionShape3D>("CollisionShape3D") is { Shape: { } shape } col)
		{
			float? top = shape switch
			{
				CapsuleShape3D capsule => capsule.Height * 0.5f + col.Position.Y,
				CylinderShape3D cylinder => cylinder.Height * 0.5f + col.Position.Y,
				SphereShape3D sphere => sphere.Radius + col.Position.Y,
				BoxShape3D box => box.Size.Y * 0.5f + col.Position.Y,
				_ => null
			};
			if (top is float bodyTop)
			{
				actorRadius = shape switch
				{
					CapsuleShape3D capsule => capsule.Radius,
					CylinderShape3D cylinder => cylinder.Radius,
					SphereShape3D sphere => sphere.Radius,
					BoxShape3D box => Mathf.Max(box.Size.X, box.Size.Z) * 0.5f,
					_ => 0.45f
				};
				actorHeadY = bodyTop + HeadClearance;
				return;
			}
		}
		if (parent.GetNodeOrNull<Node3D>("Nameplate") is { } nameplate)
		{
			actorHeadY = nameplate.Position.Y - 0.35f;
			actorRadius = 0.45f;
			return;
		}
		actorHeadY = 1.95f;
		actorRadius = 0.45f;
	}
}