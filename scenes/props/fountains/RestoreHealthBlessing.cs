using Godot;

/// <summary>Refills the drinker's health to its maximum and cures their afflictions (<see cref="Healing"/>).</summary>
[GlobalClass]
public partial class RestoreHealthBlessing : FountainBlessing
{
	public override bool CanBenefit(Player drinker) => Healing.Helps(drinker);

	public override void Grant(Player drinker)
	{
		Healing.Restore(drinker, drinker.HealthComponent.MaxHealth - drinker.HealthComponent.CurrentHealth);
	}
}