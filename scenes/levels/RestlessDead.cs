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
		string instance = binding.InstanceId;
		int reward = binding.IsBargain ? Mathf.RoundToInt(xp * (1 + curse.Benefit)) : xp;
		using var roll = GenerationRandom.Create(level.Seed, "restless", id);
		bool rises = roll.Randf() < curse.Drawback && hero.Curses.MissingWiring == null;
		CombatTrace.Write(hero, "curse.restless", ("instance", instance), ("original", id), ("rises", rises), ("bonus_xp", reward - xp));
		if (!rises) return reward;
		original.DeathComponent.HoldBody();
		hero.Curses.Warn(original.GlobalPosition, original.BodyRadius, curse.Seconds, () =>
		{
			if (!GodotObject.IsInstanceValid(level) || !level.IsInsideTree() || !GodotObject.IsInstanceValid(original)) return;
			using var random = GenerationRandom.Create(level.Seed, "echo", id);
			if (RisenActor.Raise(level, original, curse.ReturnHealth, random, hero.Curses.EchoEffect) == null)
			{
				CombatTrace.Write(hero, "curse.return_blocked", ("instance", instance), ("original", id));
				return;
			}
			CombatTrace.Write(hero, "curse.return", ("instance", instance), ("original", id));
		});
		return reward;
	}
}