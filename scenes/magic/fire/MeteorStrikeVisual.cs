using Godot;

/// <summary>
/// Wraps <see cref="FallingMeteorVisual"/> as an <see cref="IFallingStrikeVisual"/> for falling fire strikes. Sets
/// <c>Meteor.VisualRoot = this</c> so impacts spawn as siblings under <see cref="SpellEffectGroup"/> while the timeline
/// frees this adapter once the meteor fades out.
/// </summary>
[GlobalClass]
public partial class MeteorStrikeVisual : Node3D, IFallingStrikeVisual
{
	[Export] public FallingMeteorVisual Meteor { get; set; }

	public bool CanFall => Meteor?.Timeline != null && Meteor.Fall != null;

	public double Drop(Node parent, Vector3 floor, in FallingStrike strike)
	{
		if (!CanFall || parent == null)
		{
			QueueFree();
			return 0;
		}
		Position = floor;
		Scale = Vector3.One * (strike.Cosmetic ? 0.6f : 1f);
		Meteor.VisualRoot = this;
		Meteor.Timeline.StartDelay = strike.Delay;
		parent.AddChild(this);
		return strike.Delay + Meteor.Fall.FlightTime;
	}
}
