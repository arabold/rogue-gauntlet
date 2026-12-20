using Godot;
using System.Collections.Generic;

/// <summary>
/// Creates independently owned persistent area fields, whose contacts the definition's <see cref="LingeringDelivery"/>
/// shapes, canceled with their focus; the statuses they set outlive them.
/// </summary>
public partial class LingeringAreaSpell : Node, ICombatSpell
{
	[Export] public LingeringAreaDefinition Definition { get; set; }
	[Export] public PackedScene VisualScene { get; set; }
	[Export] public Node3D VisualRoot { get; set; }
	public string DisplayName => Definition?.SpellName ?? "";
	public int LevelCount => Definition?.LevelCount ?? 0;
	public DamageDeliveryKind? Delivery => DamageDeliveryKind.AreaImpact;
	public IEnumerable<string> DescribeLevel(in SpellPower power) => Definition?.DescribeLevel(power) ?? [];
	public AttackWarning Warning(int level) => Definition?.IsValidLevel(level) == true ? Definition.Delivery.Warning(level, Definition) : default;
	public bool CanCast(in SpellCastContext context) => GodotObject.IsInstanceValid(context.Caster)
		&& Definition?.IsValidLevel(context.Power.Level) == true && VisualScene != null && VisualRoot != null;
	private readonly List<LingeringAreaField> _fields = [];

	public bool Cast(in SpellCastContext context, RandomNumberGenerator random)
	{
		SpellPower power = context.Power;
		int level = power.Level;
		if (!CanCast(in context)) return false;
		if (Definition.Delivery.IsWorldOwned)
		{
			if (!AreaCastLifecycle.TryCaptureFrame(this, in context, VisualRoot, random, out var frame)) return false;
			return Definition.Delivery.SpawnField(this, frame, Definition, power);
		}
		float radius = Definition.RadiusByLevel[level - 1];
		if (!AreaCastLifecycle.TryCapture(this, in context, VisualRoot, random, radius, out var cast, Definition.GroundBorne)) return false;
		Node node = VisualScene.Instantiate();
		if (node is not VisualEffectInstance visual || !Definition.Delivery.ConfigureVisual(visual, level, radius))
		{
			node?.Free(); return false;
		}
		var field = new LingeringAreaField();
		VisualRoot.AddChild(field);
		field.GlobalPosition = cast.Origin;
		field.ResetPhysicsInterpolation();
		field.AddChild(visual);
		field.Configure(this, cast, Definition, power, visual);
		AreaVisibility visibility = AreaVisibility.Capture(cast.World, cast.Origin, radius);
		visual.SetVisibility(visibility);
		if (Definition.Ground != null)
			LingeringAreaField.SpawnStandingGround(cast.Caster, this, cast, Definition, Definition.Ground, power, cast.Origin, cast.Facing,
				sharedVisibility: visibility);
		_fields.RemoveAll(value => !IsInstanceValid(value)); _fields.Add(field);
		return true;
	}
	public void Cancel()
	{
		var fields = _fields.ToArray(); _fields.Clear();
		foreach (var field in fields) if (IsInstanceValid(field)) field.End();
	}
	public override void _ExitTree() => Cancel();
}
