using Godot;

/// <summary>
/// A protective bubble sized to the warded actor: <see cref="Bubble"/>, a sphere of radius one, grows to clear the head
/// and shoulders of whatever wears it, from a cultist to a giant.
/// </summary>
[GlobalClass]
public partial class ArcaneWardEffect : WorldEffectInstance
{
	[Export] public Node3D Bubble { get; set; }
	/// <summary>Bubble radius as a share of the actor's height, measured to the overhead anchor.</summary>
	[Export(PropertyHint.Range, "0.3,1,0.01")] public float RadiusPerHeight { get; set; } = 0.54f;
	/// <summary>How high the bubble's centre hangs, as a share of its radius.</summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float CentreHeight { get; set; } = 0.78f;
	[Export(PropertyHint.Range, "0.3,5,0.05,suffix:m")] public float MinimumRadius { get; set; } = 1f;
	[Export(PropertyHint.Range, "0.3,8,0.05,suffix:m")] public float MaximumRadius { get; set; } = 3.4f;

	public override void Start(WorldEffectHost host, uint seed)
	{
		if (Bubble != null && host.OverheadAnchor is { } overhead)
		{
			float height = overhead.GlobalPosition.Y - host.GlobalPosition.Y;
			float radius = Mathf.Clamp(height * RadiusPerHeight, MinimumRadius, MaximumRadius) / Mathf.Max(0.01f, GlobalBasis.Scale.Y);
			Bubble.Scale = Vector3.One * radius;
			Bubble.Position = Vector3.Up * (radius * CentreHeight);
		}
		base.Start(host, seed);
	}
}
