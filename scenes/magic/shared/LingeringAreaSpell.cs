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
	public AttackWarning Warning(int level) => Definition?.IsValidLevel(level) == true ? AttackWarning.Circle(Definition.RadiusByLevel[level - 1]) : default;
	public bool CanCast(in SpellCastContext context) => GodotObject.IsInstanceValid(context.Caster)
		&& Definition?.IsValidLevel(context.Power.Level) == true && VisualScene != null && VisualRoot != null;
	private readonly List<LingeringAreaField> _fields = [];

	public bool Cast(in SpellCastContext context, RandomNumberGenerator random)
	{
		Node3D caster = context.Caster;
		SpellPower power = context.Power;
		int level = power.Level;
		if (!CanCast(in context) || !AreaCastLifecycle.TryCapture(this, in context, VisualRoot, random, Definition.RadiusByLevel[level - 1], out var cast)) return false;
		Node node = VisualScene.Instantiate();
		if (node is not VisualEffectInstance visual || !Definition.Delivery.ConfigureVisual(visual, level, Definition.RadiusByLevel[level - 1]))
		{
			node?.Free(); return false;
		}
		var field = new LingeringAreaField();
		field.Configure(this, cast, Definition, power, visual);
		VisualRoot.AddChild(field); field.GlobalPosition = cast.Origin; field.AddChild(visual);
		visual.SetVisibility(AreaVisibility.Capture(cast.World, cast.Origin, Definition.RadiusByLevel[level - 1]));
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
