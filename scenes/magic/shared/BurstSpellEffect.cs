using Godot;
using System.Collections.Generic;

/// <summary>
/// A burst around the caster: every hostile it can see within <see cref="Radius"/> takes <see cref="Effects"/>, without
/// damage of its own, and the caster keeps <see cref="CasterEffects"/>. The Mage's protective burst.
/// </summary>
[Tool]
[GlobalClass]
public partial class BurstSpellEffect : SpellEffect
{
	/// <summary>Metres from the caster to the nearest edge of a body it still catches.</summary>
	[Export(PropertyHint.Range, "0.5,10,0.1,suffix:m")] public float Radius { get; set; } = 3f;
	/// <summary>What the burst does to the hostiles around the caster, a push above all.</summary>
	[Export] public Effect[] Effects { get; set; } = [];
	/// <summary>What the caster is left with.</summary>
	[Export] public Effect[] CasterEffects { get; set; } = [];
	/// <summary>How hard the burst strikes the floor around the caster; optional.</summary>
	[Export] public GroundImpact Ground { get; set; }

	public override int LevelCount => 1;
	public override float Reach => Radius;

	public override bool CanCast(in SpellCastContext context) =>
		GodotObject.IsInstanceValid(context.Caster) && context.Caster.IsInsideTree()
		&& context.Caster is IBuffTarget { Buffs: not null, Health.IsDead: false }
		&& context.Power.Level == 1 && float.IsFinite(Radius) && Radius > 0 && Effect.AreValid(Effects) && Effect.AreValid(CasterEffects);

	public override bool Cast(in SpellCastContext context, RandomNumberGenerator random)
	{
		if (!CanCast(in context) || !AreaCastLifecycle.TryCapture(context.Caster, in context, context.Caster, random, Radius, out var cast)) return false;
		var faction = HurtBoxComponent.GetDamageSource(cast.Caster);
		Effect.ApplyAll(CasterEffects, (IBuffTarget)cast.Caster,
			new EffectContext(context.Power.Level, Origin: cast.Caster, Faction: faction, Random: random, Credit: context.Credit));
		Ground?.Play(cast.Caster, cast.Origin, Radius);
		var contact = new ContactPayload(Effects, context.Power.Level).Carry(
			cast.CreateDamageContext(context.Parent, traits: AttackDefenseTraits.None));
		AreaSpellTargets.Resolve(cast.Targets, cast.World, cast.Origin, cast.Facing, contact, default, () => cast.IsCasterAlive());
		return true;
	}

	public override IEnumerable<DescriptionLine> DescribeLevel(in SpellPower power) =>
		[.. Effect.DescribeAll(Effects, power.Level), .. Effect.DescribeAll(CasterEffects, power.Level)];
}