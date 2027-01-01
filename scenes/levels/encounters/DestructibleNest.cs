using Godot;

/// <summary>
/// A small nest in plain sight, home of a pack (<see cref="MonsterPack.NestScene"/>). A hero who comes close or hurts it sets it off: it swells for
/// <see cref="MonsterNest.SwellTime"/>, the hero's chance to destroy it with its brood still inside, then its hatching
/// tears it apart.
/// </summary>
public partial class DestructibleNest : HatchingNest
{
	private OcclusionXrayComponent _xray;

	public override void _Ready()
	{
		base._Ready();
		AddChild(_xray = new OcclusionXrayComponent { Name = "OcclusionXrayComponent", Category = XrayCategory.Monster });
		if (Death != null) Death.Finished += QueueFree;
		if (HurtBoxComponent != null) HurtBoxComponent.DamageTaken += (_, _) => Wake();
	}

	public override void _PhysicsProcess(double delta)
	{
		if (World == null || HasHatched || !WatchForHero(delta)) return;
		Remaining -= delta;
		SwellUp();
		if (Remaining <= 0) Hatch();
	}

	protected override void OnHatched() => PlayDeath(throes: false);

	protected override void OnRestoredEmpty() => QueueFree();

	protected override void OnDestroyed()
	{
		if (HasHatched) return;
		Level?.Run.MarkCleared(SourceId);
		base.OnDestroyed();
	}

	protected override void Empty()
	{
		base.Empty();
		// Off for good, or what is left would shine through the brood flying out in front of it.
		_xray.IsEnabled = false;
		// The hero may walk through it as it falls.
		SetDeferred(PropertyName.CollisionLayer, 0u);
	}
}
