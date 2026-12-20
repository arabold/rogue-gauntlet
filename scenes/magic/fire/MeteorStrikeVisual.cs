using Godot;

/// <summary>
/// Wraps <see cref="FallingMeteorVisual"/> as a pooled <see cref="IFallingStrikeVisual"/> for falling fire strikes. Sets
/// <c>Meteor.VisualRoot = this</c> so impacts spawn as siblings under <see cref="SpellEffectGroup"/> while the timeline
/// returns this adapter to <see cref="ScenePool"/> once the meteor fades out.
/// </summary>
[GlobalClass]
public partial class MeteorStrikeVisual : Node3D, IFallingStrikeVisual, IPooledNode
{
	[Export] public FallingMeteorVisual Meteor { get; set; }

	public bool CanFall => Meteor?.Timeline != null && Meteor.Fall != null;

	public void OnSpawnedFromPool() { }
	public void OnDespawnedToPool() { }

	public double Drop(Node parent, Vector3 floor, in FallingStrike strike)
	{
		if (!CanFall || parent == null)
		{
			if (ScenePool.IsTracked(this)) ScenePool.Despawn(this);
			else QueueFree();
			return 0;
		}
		Position = floor;
		Scale = Vector3.One * (strike.Cosmetic ? 0.6f : 1f);
		ResetPhysicsInterpolation();
		Meteor.VisualRoot = this;
		Meteor.Timeline.StartDelay = strike.Delay;
		if (GetParent() != parent)
		{
			parent.AddChild(this);
		}
		else
		{
			Meteor.Timeline.OnSpawnedFromPool();
			Meteor.Fall.OnSpawnedFromPool();
			Meteor.Rewind();
		}
		return strike.Delay + Meteor.Fall.FlightTime;
	}
}
