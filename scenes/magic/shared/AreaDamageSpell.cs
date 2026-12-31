using Godot;
using System;
using System.Collections.Generic;

/// <summary>Scene-composed damage-only area cast, with a separately authored visual.</summary>
public partial class AreaDamageSpell : Node, ICombatSpell
{
	[Export] public AreaDamageDefinition Definition { get; set; }
	[Export] public PackedScene VisualScene { get; set; }
	[Export] public Node3D VisualRoot { get; set; }
	public string DisplayName => Definition?.SpellName ?? "";
	public int LevelCount => Definition?.LevelCount ?? 0;
	public DamageDeliveryKind? Delivery => DamageDeliveryKind.AreaImpact;
	public IEnumerable<DescriptionLine> DescribeLevel(in SpellPower power) => Definition?.DescribeLevel(power) ?? [];
	public AttackWarning Warning(int level) => Definition?.IsValidLevel(level) == true ? AttackWarning.Circle(Definition.RadiusByLevel[level - 1]) : default;
	private readonly AreaCastLifecycle _cast = new();
	public bool CanCast(in SpellCastContext context) => GodotObject.IsInstanceValid(context.Caster)
		&& Definition?.IsValidLevel(context.Power.Level) == true && VisualScene != null;

	public override void _Ready() { ProcessPhysicsPriority = CombatPhysics.Damage; SetPhysicsProcess(false); }
	public override void _PhysicsProcess(double delta)
	{
		if (!_cast.Advance(delta)) SetPhysicsProcess(false);
	}

	/// <summary>Resolve one contact per visible hostile actor as the visual reaches it; empty areas still show the visual.</summary>
	public bool Cast(in SpellCastContext context, RandomNumberGenerator random)
	{
		SpellPower power = context.Power;
		int level = power.Level;
		if (!CanCast(in context)) return false;
		float radius = Definition.RadiusByLevel[level - 1];
		AttackStats hit = power.ResolveDamage(Definition.DamageScaleByLevel[level - 1]);
		if (!AreaCastLifecycle.TryCapture(this, in context, VisualRoot, random, radius, out var cast, Definition.GroundBorne)) return false;
		var shake = Definition.CameraShake;
		// A single impulse at the first contact, even as the front reaches more bodies.
		void ShakeOnce(Node3D target)
		{
			shake?.EmitAt(cast.Origin);
			shake = null;
		}
		Action<Node3D> afterContact = shake != null ? ShakeOnce : null;
		return _cast.TryReleaseWaves(VisualScene, VisualRoot, Definition, cast, radius, hit, afterContact, Cancel, in power);
	}

	/// <summary>Invalidate later contacts and remove this focus's active visuals.</summary>
	public void Cancel()
	{
		SetPhysicsProcess(false);
		AreaCastLifecycle.ClearVisuals(_cast.Cancel());
	}
	public override void _ExitTree() => Cancel();
}