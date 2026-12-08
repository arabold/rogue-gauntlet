using Godot;
using System.Collections.Generic;

/// <summary>
/// Possesses the nearest monsters in reach that its entries can take hold of: each gets the Possessed state for its
/// seconds and fights for the hero (<see cref="EnemyBase.IsPossessed"/>). The state belongs to the monster and outlives
/// the spell; cancelling the focus only clears the visuals.
/// </summary>
public partial class PossessionSpell : Node, ICombatSpell
{
	[Export] public PossessionDefinition Definition { get; set; }
	[Export] public PackedScene WaveVisualScene { get; set; }
	[Export] public PackedScene TargetBurstScene { get; set; }
	[Export] public Node3D VisualRoot { get; set; }

	private readonly AreaCastLifecycle _cast = new();

	public string DisplayName => Definition?.SpellName ?? "";
	public int LevelCount => Definition?.LevelCount ?? 0;
	public DamageDeliveryKind? Delivery => DamageDeliveryKind.AreaImpact;
	public IEnumerable<string> DescribeLevel(in SpellPower power) => Definition?.DescribeLevel(power) ?? [];
	public AttackWarning Warning(int level) => Definition?.IsValidLevel(level) == true
		? AttackWarning.Circle(Definition.RangeByLevel[level - 1]) : default;

	public bool CanCast(in SpellCastContext context) => IsInstanceValid(context.Caster)
		&& Definition?.IsValidLevel(context.Power.Level) == true
		&& WaveVisualScene != null && VisualRoot != null;

	public bool Cast(in SpellCastContext context, RandomNumberGenerator random)
	{
		if (!CanCast(in context)) return false;
		int level = context.Power.Level;
		float range = Definition.RangeByLevel[level - 1];
		if (!AreaCastLifecycle.TryCapture(this, in context, VisualRoot, random, range, out var cast)) return false;

		var visibility = AreaVisibility.Capture(cast.World, cast.Origin, range);
		SpawnVisual(WaveVisualScene, cast.Origin, visibility, level, range);
		var effect = new EffectContext(level, Origin: cast.Caster, Faction: HurtBoxComponent.GetDamageSource(cast.Caster), Random: random);
		foreach (var target in AreaSpellTargets.NearestEligible(cast.Targets, cast.World, cast.Origin, Definition.TargetsByLevel[level - 1],
			target => target is IBuffTarget buffs && Definition.CanAffect(buffs)))
		{
			if (Effect.ApplyAll(Definition.Effects, (IBuffTarget)target, in effect))
				SpawnVisual(TargetBurstScene, target.GlobalPosition, visibility);
		}
		return true;
	}

	private void SpawnVisual(PackedScene scene, Vector3 position, AreaVisibility visibility, int level = 0, float range = 0)
	{
		if (scene?.Instantiate() is not Node3D visual) return;
		if (level > 0 && visual is IAreaSpellVisual area && !area.ConfigureArea(level, range))
		{
			visual.Free();
			return;
		}
		VisualRoot.AddChild(visual);
		visual.GlobalPosition = position;
		if (visual is VisualEffectInstance instance) instance.SetVisibility(visibility);
		_cast.Track(visual);
	}

	public void Cancel() => AreaCastLifecycle.ClearVisuals(_cast.Cancel());

	public override void _ExitTree() => Cancel();
}
