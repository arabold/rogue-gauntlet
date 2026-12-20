using Godot;

/// <summary>Ends every harmful lasting effect on the target that runs on its own clock (<see cref="BuffController.CureAfflictions"/>).</summary>
[Tool]
[GlobalClass]
public partial class CureEffect : Effect
{
	protected override bool Apply(IBuffTarget target, in EffectContext context) => target.Buffs?.CureAfflictions() == true;

	public override bool IsUsefulOn(IBuffTarget target) => target?.Health?.IsDead != true && target?.Buffs?.HasCurableAffliction == true;

	public override string Describe(int level = 0, AttackStats hit = default, int hits = 1, float powerScale = 1f) => "Cures poison and afflictions";
}
