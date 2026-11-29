using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>One focus-owned Frost Nova source; casting and equipment are supplied by its caller.</summary>
public partial class FrostNovaSpell : Node, IStatusRestoreSource, ICombatSpell
{
	public string DisplayName => Definition?.SpellName ?? "";
	public int LevelCount => Definition?.LevelCount ?? 0;
	public DamageDeliveryKind? Delivery => DamageDeliveryKind.AreaImpact;
	public IEnumerable<string> DescribeLevel(in SpellPower power) => Definition?.DescribeLevel(power) ?? [];
	public AttackWarning Warning(int level) => Definition?.IsValidLevel(level) == true ? AttackWarning.Circle(Definition.RadiusByLevel[level - 1]) : default;
	public bool CanCast(in SpellCastContext context) => GodotObject.IsInstanceValid(context.Caster)
		&& Definition?.IsValidLevel(context.Power.Level) == true && VisualScene != null && VisualRoot != null;
	[Export] public FrostNovaDefinition Definition { get; set; }
	[Export] public PackedScene VisualScene { get; set; }
	[Export] public Node3D VisualRoot { get; set; }
	private readonly HashSet<BuffController> _affected = [];
	private readonly AreaCastLifecycle _cast = new();
	public override void _Ready() { ProcessPhysicsPriority = CombatPhysics.Damage; SetPhysicsProcess(false); }
	public override void _PhysicsProcess(double delta) { if (!_cast.Advance(delta)) SetPhysicsProcess(false); }
	/// <summary>Reconnect a restored target so canceling this focus still removes its status.</summary>
	public void StatusRestored(BuffController target) => _affected.Add(target);

	/// <summary>Release one area contact per visible hostile actor as the wave reaches it; visual failure never causes damage.</summary>
	public bool Cast(in SpellCastContext context, RandomNumberGenerator random)
	{
		Node3D caster = context.Caster;
		SpellPower power = context.Power;
		int level = power.Level;
		if (!CanCast(in context)) return false;
		float radius = Definition.RadiusByLevel[level - 1];
		if (!AreaCastLifecycle.TryCapture(this, in context, VisualRoot, random, radius, out var cast)) return false;
		var node = VisualScene.Instantiate();
		if (node is not WaterSpellVisual visual || visual.Timeline == null || !visual.ConfigureArea(level, radius))
		{
			node?.Free();
			return false;
		}
		var visibility = AreaVisibility.Capture(cast.World, cast.Origin, radius);
		VisualRoot.AddChild(visual);
		visual.GlobalPosition = cast.Origin;
		visual.SetVisibility(visibility);
		_cast.Track(visual);
		_affected.RemoveWhere(statuses => !IsInstanceValid(statuses) || !statuses.HasStatusFrom(this));
		float freezeSeconds = Definition.FreezeSecondsByLevel[level - 1];
		StatusCondition frozen = Definition.Frozen;
		_cast.Schedule(cast, Definition.ContactDelay, visual.Front, power.Hit.Scaled(Definition.DamageScaleByLevel[level - 1]), Definition.DefenseTraits, Definition.PushAt(level), (target, result) =>
		{
			if (result.Outcome != DamageOutcome.Damaged || !IsInstanceValid(target) || !target.IsInsideTree()
				|| target is not IStatusActor { BuffController: { } statuses } || statuses.Health == null || statuses.Health.IsDead) return;
			_affected.Add(statuses);
			if (!statuses.ApplyStatus(frozen, this, freezeSeconds)) _affected.Remove(statuses);
		}, Definition.Element);
		return true;
	}

	/// <summary>End all remaining presentation and conditions owned by this focus.</summary>
	public void Cancel()
	{
		SetPhysicsProcess(false);
		var visuals = _cast.Cancel();
		var affected = _affected.ToArray();
		_affected.Clear();
		foreach (var statuses in affected) if (IsInstanceValid(statuses)) statuses.RemoveStatuses(this);
		AreaCastLifecycle.ClearVisuals(visuals);
	}
	public override void _ExitTree() => Cancel();
}
