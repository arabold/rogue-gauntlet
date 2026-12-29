using Godot;

/// <summary>
/// Closes the gap to a target that got away: a burst along the chase route that deals no damage. It starts while the
/// monster approaches a target that is far off (<see cref="StartDistance"/>) or that slipped out of sight
/// (<see cref="LostSightDelay"/>), so running circles around a column no longer shakes a pursuer.
/// </summary>
/// <remarks>
/// It is a movement rather than an attack: it takes no attack slot and never sets the engagement range. Tactics that
/// hold, wait for a slot, flank or retreat are no approach, so it never starts then (<see cref="EnemyContext.IsPursuing"/>).
/// </remarks>
[Tool]
[GlobalClass]
public partial class MonsterPursuitAction : MonsterAction
{
	[ExportGroup("Pursuit")]
	/// <summary>Plays as it breaks into the dash or takes off.</summary>
	[Export] public SoundCueProfile TravelCue { get; set; }
	[Export(PropertyHint.Range, "1,20,0.5,suffix:m/s")] public float Speed { get; set; } = 10;
	/// <summary>Distance from which it starts against a target in sight; 0 starts it only against one out of sight.</summary>
	[Export(PropertyHint.Range, "0,30,0.5,suffix:m")] public float StartDistance { get; set; } = 7;
	/// <summary>
	/// About how long the monster chases on foot before it bursts forward; each chase varies it, so a pack does not dash
	/// as one.
	/// </summary>
	[Export(PropertyHint.Range, "0,10,0.1,suffix:s")] public float ChaseDelay { get; set; } = 1;
	/// <summary>Time without sight after which it starts however near the target is.</summary>
	[Export(PropertyHint.Range, "0,10,0.1,suffix:s")] public float LostSightDelay { get; set; } = .6f;
	/// <summary>
	/// It ends this close to a target in sight when no weapon attack is ready; one that is ready ends it from its own
	/// range, so a dash flows into a pounce or a blow. Keep it within the reach of the ordinary attack.
	/// </summary>
	[Export(PropertyHint.Range, "0.5,10,0.1,suffix:m")] public float StopDistance { get; set; } = 3;
	/// <summary>Longest way it covers in sight of the target; the way round corners is free. 0 goes on while it gets nearer, until it arrives.</summary>
	[Export(PropertyHint.Range, "0,40,0.5,suffix:m")] public float MaximumDistance { get; set; } = 8;
	/// <summary>Travel through the air, over low solids, water and pits a walker has to go round. No hit stops a flight.</summary>
	[Export] public bool Flies { get; set; }
	/// <summary>Pose held while it lasts, frozen at <see cref="ClipTime"/>; empty runs with the ordinary locomotion.</summary>
	[Export] public StringName Clip { get; set; } = "";
	[Export(PropertyHint.Range, "0,5,0.01,suffix:s")] public float ClipTime { get; set; }

	public MonsterPursuitAction() => MaximumRange = 60;

	public override bool IsOffensive => false;

	/// <summary>A target out of sight is what a pursuit is for.</summary>
	protected override MonsterTargetSelector CreateDefaultTarget() => new HostileTargetSelector { RequireLineOfSight = false };

	public override bool IsAvailable(EnemyContext context) => context.IsPursuing && context.Actor.ActionGate != null
		&& context.Navigation?.IsAvailable == true && !context.Movement.IsRooted && context.Actor.BuffController?.PreventsDash != true;

	public override bool IsUsefulOn(EnemyContext context, Node3D target)
	{
		// Measured while the chase on foot lasts, so the first flight need not wait for it.
		if (Flies) context.Navigation.Prepare(NavigationLayer.Air);
		float patience = context.PursuitPatience;
		bool lost = context.SecondsWithoutSight > 0 && context.SecondsWithoutSight >= LostSightDelay * patience;
		bool far = StartDistance > 0 && context.HorizontalTargetDistance >= StartDistance && context.SecondsPursuing >= ChaseDelay * patience;
		return (lost || far) && (!Flies || context.Navigation.CanReachOn(NavigationLayer.Air, target));
	}

	public override bool Reaches(EnemyContext context, Node3D target, bool whenUnknown) =>
		Flies && context.Navigation.CanReachOn(NavigationLayer.Air, target, whenUnknown);

	public override ActorActionRequestResult TryStart(EnemyContext context, Node3D target, out MonsterActionRun run)
	{
		run = null;
		var pursuit = new MonsterPursuitRun(this, target, context.Actor);
		var result = context.Actor.ActionGate.TryAcquire(ActorActionKind.Dash, ActorActionPhase.Active, pursuit.Interrupted, out var lease);
		if (result != ActorActionRequestResult.Success) return result;
		pursuit.Begin(lease, context);
		run = pursuit;
		return ActorActionRequestResult.Success;
	}

	public override void Validate(MonsterValidationContext context)
	{
		base.Validate(context);
		context.Check(EffectiveTarget is HostileTargetSelector { RequireLineOfSight: false }, "a pursuit needs a HostileTargetSelector without RequireLineOfSight.");
		context.Check(MonsterValidationContext.IsPositive(Speed) && MonsterValidationContext.IsPositive(StopDistance)
			&& MonsterValidationContext.IsNonnegative(StartDistance) && MonsterValidationContext.IsNonnegative(MaximumDistance)
			&& (StartDistance == 0 || StartDistance > StopDistance), "a pursuit needs a positive Speed and StopDistance < StartDistance.");
		context.CheckWiring(context.ActionGate != null, "a pursuit needs the actor's action gate.");
	}
}
