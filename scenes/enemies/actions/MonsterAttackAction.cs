using Godot;

/// <summary>One melee or projectile attack executed by the actor's <see cref="AttackController"/>.</summary>
[Tool]
[GlobalClass]
public partial class MonsterAttackAction : MonsterTimedAction
{
	[ExportGroup("Attack")]
	[Export] public AttackDefinition Attack { get; set; }
	/// <summary>A defense may answer a blocked or parried hit with this one at once, whatever its cooldown.</summary>
	[Export] public bool RiposteEligible { get; set; }
	/// <summary>Optional backward dash along the committed approach after the attack recovers.</summary>
	[Export] public DashProfile Retreat { get; set; }

	protected override AttackDefinition Definition => Attack;

	/// <summary>
	/// Projectile range, or the melee contact's engagement distance plus any run it makes; an attack without one never caps
	/// range.
	/// </summary>
	public override float Reach => Attack == null ? float.PositiveInfinity
		: Attack.IsRanged ? Attack.Range : Attack.MeleeContact?.EngagementDistance + Attack.TravelDistance ?? float.PositiveInfinity;

	/// <summary>
	/// A travelling attack started from a distance: a charge, pounce, swoop or lunge. One that also starts at contact, such
	/// as the gelatinous cube's engulf, is the monster's ordinary blow.
	/// </summary>
	public bool IsRush => Attack?.Travels == true && MinimumRange > 0;

	/// <summary>A weakened monster is too exhausted to rush and falls back on its other actions.</summary>
	public override bool IsAvailable(EnemyContext context) => base.IsAvailable(context)
		&& !(IsRush && context.Actor.BuffController?.PreventsDash == true);

	/// <summary>An attack that runs starts only along a body-wide clear line to its target, never into a wall or around a corner.</summary>
	public override bool IsUsefulOn(EnemyContext context, Node3D target) => Attack?.Travels != true
		|| context.Navigation?.HasClearDash(target.GlobalPosition - context.Actor.GlobalPosition,
			context.Actor.GlobalPosition.HorizontalDistanceTo(target.GlobalPosition)) == true;

	public override AttackSlotKind? SlotKind => Attack?.IsRanged == true ? AttackSlotKind.Ranged : AttackSlotKind.Melee;
	public override bool CanRiposte => RiposteEligible;

	public override ActorActionRequestResult TryStart(EnemyContext context, Node3D target, out MonsterActionRun run)
	{
		run = null;
		var controller = context.Actor.AttackController;
		if (Attack == null) return ActorActionRequestResult.InvalidDefinition;
		if (!context.TryReserveSlot(ReservedSlot, out var slots)) return ActorActionRequestResult.Busy;
		if (!controller.TryPrepareAttack(Attack, Style, Duration, out var prepared)
			|| !controller.StartAttack(prepared with { VoiceCue = VoiceCue }, ResolvePower(context), TargetMaskFor(context.Actor, target)))
		{
			slots?.Release(context.Actor, yield: false);
			return ActorActionRequestResult.InvalidDefinition;
		}
		context.NotifyAttackAccepted(controller.CurrentExecutionId);
		run = new MonsterTimedRun(this, target, slots, controller, controller.CurrentExecutionId, Retreat);
		return ActorActionRequestResult.Success;
	}

	public override void Validate(MonsterValidationContext context)
	{
		base.Validate(context);
		context.Check(IsOffensive, "attack actions must target a hostile.");
		context.Check(Duration > 0, "attack Duration must be positive.");
		if (!context.Check(Attack != null, "assign an AttackDefinition.")) return;
		ValidateDelivery(context);
		if (Retreat != null)
		{
			context.Check(Attack.Travels, "A retreat dash needs a travelling attack to backtrack from.");
			context.CheckDash(Retreat);
		}
		ValidateTiming(context, Attack, Duration, context.ContactStart(ResolvedStyle) is { } start ? Duration * start : null);
	}

	/// <summary>The payload must reach something: a projectile scene, or melee contact with the actor's detector and warning.</summary>
	private void ValidateDelivery(MonsterValidationContext context)
	{
		context.Check(Effect.AreValid(Attack.Effects), "contains an invalid effect entry.");
		context.Check(Attack.IsRanged ? Attack.ProjectileScene != null : Attack.MeleeContact != null,
			"must bind a projectile scene or a melee contact profile.");
		if (!Attack.IsRanged)
			context.CheckWiring(MonsterValidationContext.Object<Node>(context.AttackController, "MeleeDetector") != null,
				"AttackController.MeleeDetector: assign a hit detector.");
		if (Attack.Travels)
			context.CheckWiring(MonsterValidationContext.Object<Node>(context.AttackController, "Movement")
				== MonsterValidationContext.Object<Node>(context.Actor, "MovementComponent"),
				"AttackController.Movement: an attack that travels needs this actor's movement.");
		context.CheckWiring(context.Local(MonsterValidationContext.Object<Node>(context.AttackController, "Indicator")),
			"AttackController.Indicator: assign this actor's shared attack warning.");
	}

	/// <summary>The attack definition's own rules, against the wind-up this action and its binding prepare.</summary>
	private static void ValidateTiming(MonsterValidationContext context, AttackDefinition attack, float duration, float? windUp)
	{
		context.Check(attack.HasValidImpactValues,
			"Attack: poise damage, hit-stop, wind-up turn rate, travel and wall stagger must be nonnegative and finite, knockback finite, and only melee travels.");
		context.Check(attack.HasValidArmorWindow, "Attack.HyperArmorStart/End: require 0 <= start <= end <= 1.");
		context.Check(attack.HasValidFacingLock(windUp), "Attack.FacingLockLead: must be nonnegative, melee only and no longer than the prepared wind-up.");
		context.Check(attack.HasValidFlight(windUp, windUp != null ? duration : null),
			"Attack flight: stagger, homing and launch ramp must be finite and nonnegative with a launch scale in (0, 1]; stagger and homing belong to aimed single/spread shots whose last projectile leaves within the attack.");
		var tier = attack.ThreatTier;
		context.Check(!(windUp < tier.MinimumWindUp() - .001f), $"Attack: {tier} attacks need at least {tier.MinimumWindUp()} s of wind-up before contact.");
		float aimLock = attack.ProjectileAimLockDuration;
		context.Check(MonsterValidationContext.IsNonnegative(aimLock), "Attack.ProjectileAimLockDuration: must be nonnegative and finite.");
		if (aimLock <= 0) return;
		context.Check(attack.IsRanged && attack.ProjectilePattern is ProjectilePattern.Single or ProjectilePattern.Spread,
			"Attack.ProjectileAimLockDuration: only aimed single/spread shots support locking.");
		context.Check(windUp == null || aimLock <= windUp, "Attack.ProjectileAimLockDuration: cannot exceed the prepared wind-up.");
	}
}
