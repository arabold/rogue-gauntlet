using Godot;

/// <summary>
/// Stands a dead monster up again: a fresh instance takes the body's place, gets up from the same pose
/// (<see cref="ReviveComponent.RiseFromDeath"/>) and pays no rewards. The hero's Restless Dead curse and the Evil
/// Sorceress both raise through it.
/// </summary>
internal static class RisenActor
{
	/// <summary>
	/// The risen monster, or null when <paramref name="body"/> has no floor under it, having been pushed off it or into a
	/// doorway; the body is then released to fade as usual.
	/// </summary>
	internal static EnemyBase Raise(IActorSpawnWorld world, EnemyBase body, float healthShare, RandomNumberGenerator random, WorldEffectDefinition look)
	{
		var layer = body.IsFlying ? NavigationLayer.Air : NavigationLayer.Ground;
		// It lay down here, so any floor under it will do.
		if (world?.NavigationFor(layer)?.IsTraversable(body.GlobalPosition, 0) != true)
		{
			body.DeathComponent.ReleaseBody();
			return null;
		}
		var scene = body.DeathComponent.ReturnScene;
		var risen = scene.Instantiate<EnemyBase>();
		risen.DeathComponent.RewardsEnabled = false;
		risen.DeathComponent.IsEcho = true;
		risen.DeathComponent.ReturnScene = scene;
		var revive = new ReviveComponent
		{
			Actor = risen, Health = risen.HealthComponent, HurtBox = risen.HurtBoxComponent, ActionGate = risen.ActionGate,
			Animation = risen.AttackController.AnimationComponent, CollapseClip = risen.EnemyBehaviorComponent.DeathClip,
			Revives = 0, ReviveHealthShare = healthShare,
		};
		risen.AddChild(revive);
		risen.Basis = body.GlobalBasis;
		world.AddWorldNode(risen, body.GlobalPosition);
		risen.ConfigureCombatRandom(random.Randi(), "echo");
		risen.HealthComponent.CurrentHealth = risen.HealthComponent.MaxHealth * healthShare;
		risen.EnemyBehaviorComponent.FinishEntrance(); // It gets up instead of arriving.
		revive.RiseFromDeath();
		// The pose already stands, so the bodies trade places within the same frame.
		risen.Visible = true;
		body.QueueFree();
		risen.WorldEffects?.SetSustained(risen, look, true, random.Randi());
		return risen;
	}
}
