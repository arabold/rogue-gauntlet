using Godot;
using System.Collections.Generic;

/// <summary>
/// A spell that only leaves its contact's standing ground around the caster (<see cref="StandingGroundProfile"/>), where
/// it stays when the caster walks on: the Rogue's smoke bomb.
/// </summary>
[Tool]
[GlobalClass]
public partial class StandingGroundSpellEffect : SpellEffect
{
	/// <summary>Names the spell and carries its <see cref="AreaDamageDefinition.Ground"/>; its own damage is never dealt.</summary>
	[Export] public AreaDamageDefinition Contact { get; set; }

	/// <summary>The cloud each level shows, in place of the ground's own; a level past the last keeps the last. Empty keeps the ground's.</summary>
	[Export] public PackedScene[] VisualByLevel { get; set; } = [];

	public override int LevelCount => Contact?.LevelCount ?? 0;
	public override float ReachAt(int level) => Contact?.Ground?.RadiusAt(level) ?? 0;

	public override bool CanCast(in SpellCastContext context) =>
		GodotObject.IsInstanceValid(context.Caster) && context.Caster.IsInsideTree()
		&& Contact?.Ground != null && Contact.IsValidLevel(context.Power.Level);

	public override bool Cast(in SpellCastContext context, RandomNumberGenerator random)
	{
		if (!CanCast(in context) || !AreaCastLifecycle.TryCaptureFrame(context.Caster, in context, context.Caster, random, out var cast)) return false;
		// The puffs' thinning edge drifts past the radius that counts, still clipped by actual walls.
		var visibility = AreaVisibility.Capture(cast.World, cast.Origin, Contact.Ground.RadiusAt(context.Power.Level) * 2, AreaVisibility.SmallPatchSamples);
		return LingeringAreaField.SpawnStandingGround(cast.Caster, cast.Owner, in cast, Contact, Contact.Ground, context.Power,
			cast.Origin, cast.Facing, SpellLevels.At(VisualByLevel, context.Power.Level), visibility) != null;
	}

	public override IEnumerable<DescriptionLine> DescribeLevel(in SpellPower power) =>
		Contact?.Ground?.DescribeAttached(in power, power.Hit) ?? [];
}