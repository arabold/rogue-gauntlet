using Godot;

/// <summary>
/// One deterministic return per original spawn: the body stays where it fell and an echo gets up in its place. No echo
/// survives a floor reconstruction.
/// </summary>
internal static class RestlessDead
{
	internal static int OnKill(Level level, Player hero, EnemyBase original, EquipableItem binding, string id, int xp)
	{
		var curse = binding.Curse;
		var scene = original.DeathComponent.ReturnScene;
		var layer = original.IsFlying ? NavigationLayer.Air : NavigationLayer.Ground;
		string instance = binding.InstanceId;
		int reward = hero.Curses.PaysBargain(binding) ? Mathf.RoundToInt(xp * (1 + curse.Benefit)) : xp;
		using var roll = GenerationRandom.Create(level.Seed, "restless", id);
		bool rises = roll.Randf() < curse.Drawback && hero.Curses.MissingWiring == null;
		CombatTrace.Write(hero, "curse.restless", ("instance", instance), ("original", id), ("rises", rises), ("bonus_xp", reward - xp));
		if (!rises) return reward;
		original.DeathComponent.HoldBody();
		hero.Curses.Warn(original.GlobalPosition, original.BodyRadius, curse.Seconds, () =>
		{
			if (!GodotObject.IsInstanceValid(level) || !level.IsInsideTree() || !GodotObject.IsInstanceValid(original)) return;
			// It lay down here, so any floor under it will do; a body pushed off the floor or into a doorway stays down.
			if (level.NavigationFor(layer)?.IsTraversable(original.GlobalPosition, 0) != true)
			{
				original.DeathComponent.ReleaseBody();
				CombatTrace.Write(hero, "curse.return_blocked", ("instance", instance), ("original", id));
				return;
			}
			using var random = GenerationRandom.Create(level.Seed, "echo", id);
			var echo = scene.Instantiate<EnemyBase>();
			echo.DeathComponent.RewardsEnabled = false;
			echo.DeathComponent.IsEcho = true;
			var revive = new ReviveComponent
			{
				Actor = echo, Health = echo.HealthComponent, HurtBox = echo.HurtBoxComponent, ActionGate = echo.ActionGate,
				Animation = echo.AttackController.AnimationComponent, CollapseClip = echo.EnemyBehaviorComponent.DeathClip,
				Revives = 0, ReviveHealthShare = curse.ReturnHealth,
			};
			echo.AddChild(revive);
			echo.Basis = original.GlobalBasis;
			level.AddWorldNode(echo, original.GlobalPosition);
			echo.ConfigureCombatRandom(random.Randi(), "echo");
			echo.HealthComponent.CurrentHealth = echo.HealthComponent.MaxHealth * curse.ReturnHealth;
			echo.EnemyBehaviorComponent.FinishEntrance(); // It gets up instead of arriving.
			revive.RiseFromDeath();
			// The pose already stands, so the bodies trade places within the same frame.
			echo.Visible = true;
			original.QueueFree();
			echo.WorldEffects?.SetSustained(echo, hero.Curses.EchoEffect, true, random.Randi());
			CombatTrace.Write(hero, "curse.return", ("instance", instance), ("original", id));
		});
		return reward;
	}
}