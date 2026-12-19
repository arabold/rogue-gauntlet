using Godot;

/// <summary>
/// An innate cast of the monster's own <see cref="SpellDefinition"/>, prepared by the actor's <see cref="SpellCaster"/>
/// and timed by its <see cref="AttackController"/>. A monster spell may share a hero spell's visual, but it has its own
/// resources: one level, no mana cost, the monster's own values; its action's <see cref="MonsterAction.Cooldown"/> alone
/// limits how often it casts. The target selector decides whether it is an offensive cast, a self cast or an ally cast.
/// </summary>
[Tool]
[GlobalClass]
public partial class MonsterSpellAction : MonsterTimedAction
{
	[ExportGroup("Spell")]
	[Export] public SpellDefinition Spell { get; set; }
	/// <summary>
	/// How this monster casts the spell: its contact timing, hyper armor and threat. Empty uses the spell's own cast, as
	/// players cast it; a boss's signature cast authors its own, such as an armored slam nothing interrupts.
	/// </summary>
	[Export] public AttackDefinition Cast { get; set; }
	/// <summary>
	/// A burst around the caster, such as the acid blob's spatter: once wound up it goes off wherever the target has gone,
	/// so stepping out of its ring during the wind-up escapes it, where an aimed cast would be called off. Its range then
	/// only decides when it starts.
	/// </summary>
	[Export] public bool BurstsAroundCaster { get; set; }

	protected override AttackDefinition Definition => Cast ?? Spell?.Cast;
	public override float Reach => Definition?.Range ?? float.PositiveInfinity;
	public override AttackSlotKind? SlotKind => AttackSlotKind.Ranged;
	/// <summary>A monster spell authors a single level.</summary>
	private const int Level = 1;

	/// <summary>The spell would change something for this target; a spell's usefulness implies it can be cast.</summary>
	public override bool IsUsefulOn(EnemyContext context, Node3D target)
	{
		var cast = CastContext(context, target, default);
		return context.Actor.SpellCaster.TryResolve(Spell, this, Level, out var spell) && spell.IsUseful(in cast);
	}

	public override ActorActionRequestResult TryStart(EnemyContext context, Node3D target, out MonsterActionRun run)
	{
		run = null;
		var actor = context.Actor;
		var controller = actor.AttackController;
		if (Spell == null) return ActorActionRequestResult.InvalidDefinition;
		AttackStats power = ResolvePower(context);
		var cast = CastContext(context, target, power);
		if (!actor.SpellCaster.TryPrepare(Spell, this, in cast, out var release)) return ActorActionRequestResult.Unavailable;
		if (!context.TryReserveSlot(ReservedSlot, out var slots)) return ActorActionRequestResult.Busy;
		release = release with { Revalidate = released => CanRelease(context, released) };
		if (!controller.TryPrepareAttack(Definition, Style, Duration, out var prepared)
			|| !controller.StartAttack(prepared with { Spell = release }, power, TargetMaskFor(actor, target)))
		{
			slots?.Release(actor, yield: false);
			return ActorActionRequestResult.InvalidDefinition;
		}
		if (IsOffensive) context.NotifyAttackAccepted(controller.CurrentExecutionId);
		run = new MonsterTimedRun(this, target, slots, controller, controller.CurrentExecutionId);
		return ActorActionRequestResult.Success;
	}

	private SpellCastContext CastContext(EnemyContext context, Node3D target, AttackStats power) =>
		new(context.Actor, target, EffectiveTarget.Intent, new SpellPower(Level, power, ApplyDamageScale: false));

	/// <summary>At release the target must still be alive and worth the cast, and within range and visible unless the cast bursts around the caster.</summary>
	private bool CanRelease(EnemyContext context, SpellCastContext cast)
	{
		if (context.Actor.IsDead || !GodotObject.IsInstanceValid(cast.Target)) return false;
		if (cast.Target is IBuffTarget { Health.IsDead: true }) return false;
		if (!BurstsAroundCaster && !ReferenceEquals(cast.Target, context.Actor)
			&& (!IsInRange(context.Actor.GlobalPosition.HorizontalDistanceTo(cast.Target.GlobalPosition)) || !context.CanSee(cast.Target))) return false;
		return context.Actor.SpellCaster.TryResolve(Spell, this, Level, out var spell) && spell.IsUseful(in cast);
	}

	public override void Validate(MonsterValidationContext context)
	{
		base.Validate(context);
		if (!context.Check(Spell?.IsValidLevel(Level) == true, "assign a SpellDefinition with a castable level.")) return;
		context.Check(Spell.LevelCount == 1 && Spell.ManaCost(Level) == 0,
			"assign the monster's own spell: one level that costs no mana, never a hero spell.");
		context.Check(Definition != null, "assign a Cast or a spell with its own Cast attack definition.");
	}
}
