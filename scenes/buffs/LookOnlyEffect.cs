using Godot;

/// <summary>
/// A look with no rule of its own: the debug menu's previews hold it (burning, iron and stone skin) so a look shows
/// without its effect. Never authored; <see cref="BuffController.HoldLook"/> makes it.
/// </summary>
[Tool]
public sealed partial class LookOnlyEffect : LastingEffect
{
	protected override bool Apply(IBuffTarget target, in EffectContext context) => false;

	public override string Describe(float dose = 0, AttackStats hit = default, int hits = 1) => "";
}
