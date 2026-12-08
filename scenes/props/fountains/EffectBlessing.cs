using Godot;

/// <summary>
/// Grants its entries from the one effect list to the drinker: a health fountain's cure and full heal, or any other blessing
/// the effects can say. A drinker none of them would help sees a blocked prompt.
/// </summary>
[GlobalClass]
public partial class EffectBlessing : FountainBlessing
{
	[Export] public Effect[] Effects { get; set; } = [];

	public override bool CanBenefit(Player drinker) => Effect.AnyUseful(Effects, drinker);

	public override void Grant(Player drinker) => Effect.ApplyAll(Effects, drinker, default);
}