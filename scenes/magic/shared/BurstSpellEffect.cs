using Godot;
using System.Collections.Generic;

/// <summary>
/// A burst around the caster: every hostile it can see within <see cref="RadiusByLevel"/> takes <see cref="Effects"/>, and
/// damage at the levels that deal any, and the caster keeps <see cref="CasterEffects"/>. The Mage's protective burst.
/// </summary>
[Tool]
[GlobalClass]
public partial class BurstSpellEffect : SpellEffect
{
	/// <summary>Metres from the caster to the nearest edge of a body it still catches.</summary>
	[Export] public float[] RadiusByLevel { get; set; } = [3f];
	/// <summary>Damage as a share of the caster's weapon hit; 0 for a level that only throws back.</summary>
	[Export] public float[] DamageScaleByLevel { get; set; } = [];
	/// <summary>The element of the burst's damage; a burst without damage has none, so no resistance stops its push.</summary>
	[Export] public DamageElement Element { get; set; }
	/// <summary>What the burst does to the hostiles around the caster, a push above all.</summary>
	[Export] public Effect[] Effects { get; set; } = [];
	/// <summary>What the caster is left with.</summary>
	[Export] public Effect[] CasterEffects { get; set; } = [];
	/// <summary>How hard each level's burst strikes the floor around the caster; optional.</summary>
	[Export] public GroundImpact[] GroundByLevel { get; set; } = [];
	/// <summary>The blast each level shows, an <see cref="IAreaSpellVisual"/>; optional, and an empty entry shows none.</summary>
	[Export] public PackedScene[] VisualByLevel { get; set; } = [];

	public override int LevelCount => System.Math.Min(SpellLevels.Max, RadiusByLevel?.Length ?? 0);
	public override float ReachAt(int level) => SpellLevels.At(RadiusByLevel, level);

	private bool IsValidLevel(int level) => level >= 1 && level <= LevelCount && float.IsFinite(ReachAt(level)) && ReachAt(level) > 0
		&& float.IsFinite(SpellLevels.At(DamageScaleByLevel, level)) && SpellLevels.At(DamageScaleByLevel, level) >= 0;

	public override bool CanCast(in SpellCastContext context) =>
		GodotObject.IsInstanceValid(context.Caster) && context.Caster.IsInsideTree()
		&& context.Caster is IBuffTarget { Buffs: not null, Health.IsDead: false }
		&& IsValidLevel(context.Power.Level) && Effect.AreValid(Effects) && Effect.AreValid(CasterEffects);

	public override bool Cast(in SpellCastContext context, RandomNumberGenerator random)
	{
		int level = context.Power.Level;
		float radius = ReachAt(level), damage = SpellLevels.At(DamageScaleByLevel, level);
		if (!CanCast(in context) || !AreaCastLifecycle.TryCapture(context.Caster, in context, context.Caster, random, radius, out var cast)) return false;
		var faction = HurtBoxComponent.GetDamageSource(cast.Caster);
		Effect.ApplyAll(CasterEffects, (IBuffTarget)cast.Caster,
			new EffectContext(level, Origin: cast.Caster, Faction: faction, Random: random, Credit: context.Credit));
		SpellLevels.At(GroundByLevel, level)?.Play(cast.Caster, cast.Origin, radius);
		ShowBlast(in cast, level, radius);
		var contact = new ContactPayload(Effects, level).Carry(cast.CreateDamageContext(context.Parent,
			damage > 0 ? Element : DamageElement.None, AttackDefenseTraits.None));
		AreaSpellTargets.Resolve(cast.Targets, cast.World, cast.Origin, cast.Facing, contact,
			damage > 0 ? context.Power.ResolveDamage(damage) : default, () => cast.IsCasterAlive());
		return true;
	}

	private void ShowBlast(in AreaCastLifecycle.Cast cast, int level, float radius)
	{
		if (SpellLevels.At(VisualByLevel, level) is not { } scene || AreaCastLifecycle.WorldEffectsParent(cast.Caster) is not { } parent) return;
		var visual = scene.Instantiate<Node3D>();
		if (visual is not IAreaSpellVisual area || !area.ConfigureArea(level, radius)) { visual.Free(); return; }
		parent.AddChild(visual);
		visual.GlobalPosition = cast.Origin;
		visual.ResetPhysicsInterpolation();
		area.SetAreaVisibility(AreaVisibility.Capture(cast.World, cast.Origin, radius * 1.2f, AreaVisibility.SmallPatchSamples));
	}

	public override IEnumerable<DescriptionLine> DescribeLevel(in SpellPower power)
	{
		float damage = SpellLevels.At(DamageScaleByLevel, power.Level);
		List<DescriptionLine> lines = damage > 0 ? [new($"{SpellLevels.Damage(power.ResolveDamage(damage))} per hit", StatType.MinDamage)] : [];
		lines.AddRange(Effect.DescribeAll(Effects, power.Level));
		lines.AddRange(Effect.DescribeAll(CasterEffects, power.Level));
		return lines;
	}
}