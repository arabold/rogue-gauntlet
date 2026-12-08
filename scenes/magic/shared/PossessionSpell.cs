using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Possesses nearby non-boss enemies for a duration, turning them onto the caster's side while maintaining focus ownership.
/// </summary>
public partial class PossessionSpell : Node, IStatusRestoreSource, ICombatSpell
{
	[Export] public PossessionDefinition Definition { get; set; }
	[Export] public PackedScene WaveVisualScene { get; set; }
	[Export] public PackedScene TargetBurstScene { get; set; }
	[Export] public Node3D VisualRoot { get; set; }

	private readonly HashSet<BuffController> _affected = [];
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

	public void StatusRestored(BuffController target) => _affected.Add(target);

	public bool Cast(in SpellCastContext context, RandomNumberGenerator random)
	{
		if (!CanCast(in context)) return false;
		int level = context.Power.Level;
		float range = Definition.RangeByLevel[level - 1];
		if (!AreaCastLifecycle.TryCapture(this, in context, VisualRoot, random, range, out var cast)) return false;

		_affected.RemoveWhere(statuses => !IsInstanceValid(statuses) || !statuses.HasStatusFrom(this));

		var visibility = AreaVisibility.Capture(cast.World, cast.Origin, range);
		SpawnVisual(WaveVisualScene, cast.Origin, visibility, level, range);

		int maxTargets = Definition.TargetsByLevel[level - 1];
		float duration = Definition.DurationByLevel[level - 1];
		var candidates = AreaSpellTargets.NearestEligible(cast.Targets, cast.World, cast.Origin, maxTargets,
			node => node is EnemyBase { IsDead: false, IsBoss: false, PossessedStatus: not null });

		foreach (var target in candidates)
		{
			var enemy = (EnemyBase)target;
			if (!IsInstanceValid(enemy) || enemy.BuffController == null) continue;
			var statuses = enemy.BuffController;
			_affected.Add(statuses);
			if (!statuses.ApplyStatus(Definition.PossessedCondition, this, duration))
			{
				_affected.Remove(statuses);
				continue;
			}
			SpawnVisual(TargetBurstScene, enemy.GlobalPosition, visibility);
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
		if (visual is VisualEffectInstance effect) effect.SetVisibility(visibility);
		_cast.Track(visual);
	}

	public void Cancel()
	{
		var visuals = _cast.Cancel();
		var affected = _affected.ToArray();
		_affected.Clear();
		foreach (var statuses in affected)
			if (IsInstanceValid(statuses)) statuses.RemoveStatuses(this);
		AreaCastLifecycle.ClearVisuals(visuals);
	}

	public override void _ExitTree() => Cancel();
}