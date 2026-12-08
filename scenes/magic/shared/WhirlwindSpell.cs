using Godot;
using System.Collections.Generic;

/// <summary>Spawns autonomous roaming tornado fields around the caster, canceled with their focus.</summary>
public partial class WhirlwindSpell : Node, ICombatSpell
{
	[Export] public WhirlwindDefinition Definition { get; set; }
	[Export] public PackedScene TornadoVisualScene { get; set; }
	[Export] public Node3D VisualRoot { get; set; }

	private readonly List<WhirlwindField> _fields = [];
	public ulong Generation { get; private set; }

	public string DisplayName => Definition?.SpellName ?? "";
	public int LevelCount => Definition?.LevelCount ?? 0;
	public DamageDeliveryKind? Delivery => DamageDeliveryKind.AreaImpact;
	public IEnumerable<string> DescribeLevel(in SpellPower power) => Definition?.DescribeLevel(power) ?? [];
	public AttackWarning Warning(int level) => Definition?.IsValidLevel(level) == true
		? AttackWarning.Circle(Definition.OrbitRadiusByLevel[level - 1]) : default;

	public bool CanCast(in SpellCastContext context) => IsInstanceValid(context.Caster)
		&& Definition?.IsValidLevel(context.Power.Level) == true
		&& TornadoVisualScene != null && VisualRoot != null;

	public bool Cast(in SpellCastContext context, RandomNumberGenerator random)
	{
		if (!CanCast(in context)) return false;
		if (!AreaCastLifecycle.TryCaptureFrame(this, in context, VisualRoot, random, out var cast)) return false;

		var field = new WhirlwindField();
		VisualRoot.AddChild(field);
		field.GlobalPosition = cast.Origin;
		if (!field.Configure(this, cast, Definition, context.Power, TornadoVisualScene))
		{
			field.End();
			return false;
		}
		_fields.RemoveAll(f => !IsInstanceValid(f));
		_fields.Add(field);
		return true;
	}

	public void Cancel()
	{
		Generation++;
		var fields = _fields.ToArray();
		_fields.Clear();
		foreach (var field in fields)
			if (IsInstanceValid(field)) field.End();
	}

	public override void _ExitTree() => Cancel();
}