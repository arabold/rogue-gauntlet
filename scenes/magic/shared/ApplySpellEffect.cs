using Godot;

/// <summary>
/// A spell that applies its entries straight to its recipient, the caster or its target: the monster heal, haste,
/// rage and regeneration casts, the Medusa's gaze, the healing potion and the rage scroll. Each entry's own
/// level ladder sets its amount by level (a heal's share of maximum health, a state's seconds); the longest ladder sets
/// the spell's levels.
/// </summary>
[Tool]
[GlobalClass]
public partial class ApplySpellEffect : SpellEffect
{
	[Export] public Effect[] Effects { get; set; } = [];

	public override int LevelCount => Effect.LevelsOf(Effects) is > 0 and var levels ? System.Math.Min(SpellLevels.Max, levels) : SpellLevels.Max;

	public override bool CanCast(in SpellCastContext context)
	{
		int level = context.Power.Level;
		return GodotObject.IsInstanceValid(Recipient(in context)) && Recipient(in context) is IBuffTarget { Buffs: not null, Health.IsDead: false }
			&& Effects is { Length: > 0 } && Effect.AreValid(Effects) && level >= 1 && level <= LevelCount;
	}

	public override bool IsUseful(in SpellCastContext context) =>
		CanCast(in context) && Effect.AnyUseful(Effects, (IBuffTarget)Recipient(in context), context.Power.Level);

	public override bool Cast(in SpellCastContext context, RandomNumberGenerator random)
	{
		if (random == null || !CanCast(in context)) return false;
		return Effect.ApplyAll(Effects, (IBuffTarget)Recipient(in context),
			new EffectContext(context.Power.Level, Origin: context.Caster, Faction: HurtBoxComponent.GetDamageSource(context.Caster), Random: random,
				Credit: context.Credit));
	}

	public override System.Collections.Generic.IEnumerable<DescriptionLine> DescribeLevel(in SpellPower power) =>
		power.Level >= 1 && power.Level <= LevelCount ? Effect.DescribeAll(Effects, power.Level) : [];
}