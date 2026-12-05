using Godot;

/// <summary>
/// A spell that applies its entries straight to its recipient, the caster or its target: the monster heal, haste,
/// rage and regeneration casts, the Medusa's gaze, the healing potion and the rage scroll. <see cref="DoseByLevel"/> sets
/// every entry's dose by level (a heal's share of maximum health, a state's seconds); empty keeps each entry's own.
/// </summary>
[Tool]
[GlobalClass]
public partial class ApplySpellEffect : SpellEffect
{
	[Export] public Effect[] Effects { get; set; } = [];
	[Export] public float[] DoseByLevel { get; set; } = [];

	public override int LevelCount => DoseByLevel is { Length: > 0 } doses ? System.Math.Min(SpellLevels.Max, doses.Length) : SpellLevels.Max;

	private float DoseAt(int level) => SpellLevels.DoseAt(DoseByLevel, level);

	public override bool CanCast(in SpellCastContext context)
	{
		int level = context.Power.Level;
		return GodotObject.IsInstanceValid(Recipient(in context)) && Recipient(in context) is IBuffTarget { Buffs: not null, Health.IsDead: false }
			&& Effects is { Length: > 0 } && Effect.AreValid(Effects) && level >= 1 && level <= LevelCount && SpellLevels.IsValidDose(DoseByLevel, level - 1);
	}

	public override bool IsUseful(in SpellCastContext context) =>
		CanCast(in context) && Effect.AnyUseful(Effects, (IBuffTarget)Recipient(in context));

	public override bool Cast(in SpellCastContext context, RandomNumberGenerator random)
	{
		if (random == null || !CanCast(in context)) return false;
		return Effect.ApplyAll(Effects, (IBuffTarget)Recipient(in context),
			new EffectContext(DoseAt(context.Power.Level), Origin: context.Caster, Faction: HurtBoxComponent.GetDamageSource(context.Caster), Random: random));
	}

	public override System.Collections.Generic.IEnumerable<string> DescribeLevel(in SpellPower power) =>
		power.Level >= 1 && power.Level <= LevelCount ? Effect.DescribeAll(Effects, DoseAt(power.Level)) : [];
}
