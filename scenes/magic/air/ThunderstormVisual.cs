using Godot;

/// <summary>
/// One of Thunderstorm's bolts: lightning from the storm overhead onto its point, cracking the floor where it strikes.
/// Lightning lands the moment it flashes, the bolts of a wave a beat apart; a cosmetic bolt is thinner and cracks nothing.
/// </summary>
public partial class ThunderstormVisual : VisualEffectInstance, IFallingStrikeVisual
{
	[Export] public PackedScene ArcScene { get; set; }
	[Export] public PackedScene CracksScene { get; set; }
	/// <summary>Seconds between the bolts of one wave.</summary>
	[Export] public float BoltStagger { get; set; } = .06f;
	/// <summary>How high above its point a bolt leaves the storm.</summary>
	[Export] public float SkyHeight { get; set; } = 14f;
	public bool Cosmetic { get; private set; }
	public bool CanFall => ArcScene != null && CracksScene != null && Timeline != null;

	public double Drop(Node parent, Vector3 floor, in FallingStrike strike)
	{
		StartDelay = strike.Delay + strike.Index * BoltStagger; Cosmetic = strike.Cosmetic;
		parent.AddChild(this); GlobalPosition = floor;
		var random = new RandomNumberGenerator { Seed = strike.ShapeSeed };
		if (ArcScene.Instantiate() is LightningArc arc)
		{
			var slant = new Vector3(random.RandfRange(-1.5f, 1.5f), 0, random.RandfRange(-1.5f, 1.5f));
			arc.Configure(floor + slant + Vector3.Up * SkyHeight, floor + Vector3.Up * .15f, random.Randi());
			arc.Width = (.24f + .035f * strike.Level) * (Cosmetic ? .55f : 1f);
			arc.Timeline.StartDelay = StartDelay; arc.Timeline.Duration = .42f; arc.Timeline.FadeOutStart = .42f;
			AddChild(arc); arc.Timeline.SetVisibility(strike.Visibility);
		}
		if (!Cosmetic && CracksScene.Instantiate() is VisualEffectInstance cracks)
		{
			cracks.StartDelay = StartDelay;
			AddChild(cracks); cracks.SetVisibility(strike.Visibility);
		}
		return StartDelay;
	}
}