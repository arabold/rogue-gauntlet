using Godot;

/// <summary>One deterministic return per original spawn. No echo survives a floor reconstruction.</summary>
internal static class RestlessDead
{
	internal static int OnKill(Level level, Player hero, EnemyBase original, EquipableItem binding, string id, int xp)
	{
		var curse = binding.Curse;
		var scene = original.DeathComponent.ReturnScene;
		var center = original.GlobalPosition;
		float radius = original.BodyRadius;
		var layer = original.IsFlying ? NavigationLayer.Air : NavigationLayer.Ground;
		string instance = binding.InstanceId;
		int reward = binding.IsBargain ? Mathf.RoundToInt(xp * (1 + curse.Benefit)) : xp;
		using var roll = GenerationRandom.Create(level.Seed, "restless", id);
		bool rises = roll.Randf() < curse.Drawback && hero.Curses.MissingWiring == null;
		CombatTrace.Write(hero, "curse.restless", ("instance", instance), ("original", id), ("rises", rises), ("bonus_xp", reward - xp));
		if (rises) hero.Curses.Warn(center, radius, curse.Seconds, () =>
		{
			if (!GodotObject.IsInstanceValid(level) || !level.IsInsideTree()) return;
			using var random = GenerationRandom.Create(level.Seed, "echo", id);
			var navigation = level.NavigationFor(layer);
			if (navigation == null || !SummonSpell.TryFindPosition(center, navigation, radius,
				SummonSpell.OccupiedByActors(hero, level), random, radius, radius * 4, out var position, true))
			{
				CombatTrace.Write(hero, "curse.return_blocked", ("instance", instance), ("original", id));
				return;
			}
			var echo = scene.Instantiate<EnemyBase>();
			echo.DeathComponent.RewardsEnabled = false;
			echo.DeathComponent.IsEcho = true;
			level.AddWorldNode(echo, position);
			echo.ConfigureCombatRandom(random.Randi(), "echo");
			echo.HealthComponent.CurrentHealth = echo.HealthComponent.MaxHealth * curse.ReturnHealth;
			echo.EnemyBehaviorComponent.PlayEntrance();
			echo.WorldEffects?.SetSustained(echo, hero.Curses.EchoEffect, true, random.Randi());
			CombatTrace.Write(hero, "curse.return", ("instance", instance), ("original", id));
		});
		return reward;
	}
}