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

	[Export] public MeshInstance3D Boulder { get; set; }
	[Export] public Vector3 HalfExtents { get; set; } = new(.76f, .8f, .72f);

	public bool CanFall => Boulder != null && Meteor?.Timeline != null && Meteor.Fall != null;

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
		// Keep the generated mesh for the pool slot. Each drop exposes a different face without rolling combat RNG.
		Boulder.Mesh ??= FacetedRockMesh.Create(HalfExtents, strike.ShapeSeed, Boulder.MaterialOverride);
		var random = new RandomNumberGenerator { Seed = strike.ShapeSeed };
		Boulder.Rotation = new Vector3(random.Randf() * Mathf.Tau, random.Randf() * Mathf.Tau, 0);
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