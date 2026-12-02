/// <summary>
/// The one healing rule every healer follows: healing helps a living target that is hurt or, when it cures, carries an
/// affliction (<see cref="BuffController.HasCurableAffliction"/>), and restoring health also ends those afflictions.
/// Healing potions apply it through <see cref="Buff.CuresAfflictions"/>; food heals without curing.
/// </summary>
public static class Healing
{
	/// <summary>Whether healing <paramref name="target"/> would do anything: it is hurt, or <paramref name="cures"/> and afflicted.</summary>
	public static bool Helps(IBuffTarget target, bool cures = true) => target?.Health is { IsDead: false } health
		&& (health.CurrentHealth < health.MaxHealth || cures && target.Buffs?.HasCurableAffliction == true);

	/// <summary>Restore <paramref name="amount"/> health to <paramref name="target"/> and cure its afflictions.</summary>
	public static void Restore(IBuffTarget target, float amount)
	{
		target.Health.Heal(amount);
		target.Buffs?.CureAfflictions();
	}
}