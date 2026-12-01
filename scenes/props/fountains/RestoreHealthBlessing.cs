using Godot;

/// <summary>Refills the drinker's health to its maximum and cures their afflictions, as all healing does.</summary>
[GlobalClass]
public partial class RestoreHealthBlessing : FountainBlessing
{
	public override bool CanBenefit(Player drinker) =>
		drinker?.HealthComponent is { IsDead: false } health
		&& (health.CurrentHealth < health.MaxHealth || drinker.BuffController?.HasCurableAffliction == true);

	public override void Grant(Player drinker)
	{
		var health = drinker.HealthComponent;
		health.Heal(health.MaxHealth - health.CurrentHealth);
		drinker.BuffController?.CureAfflictions();
	}
}