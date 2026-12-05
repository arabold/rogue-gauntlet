using Godot;

/// <summary>Cures the drinker's afflictions and refills their health to its maximum: a cure and a full heal from the effect list.</summary>
[GlobalClass]
public partial class RestoreHealthBlessing : FountainBlessing
{
	private static Effect[] _restore;
	private static Effect[] Restore => _restore ??= [new CureEffect(), new HealthEffect { Points = 1, OfMaxHealth = true }];

	public override bool CanBenefit(Player drinker) => Effect.AnyUseful(Restore, drinker);

	public override void Grant(Player drinker) => Effect.ApplyAll(Restore, drinker, default);
}
