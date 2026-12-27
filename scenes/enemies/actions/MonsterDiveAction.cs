using System.Linq;
using Godot;

/// <summary>
/// Goes back into hiding to strike again from somewhere else: the actor sinks away (its <see cref="AmbushComponent"/>'s
/// wake clip, backwards) and, unless a hit staggers it first, lies in wait at another of its
/// <see cref="AmbushComponent.LurkSites"/>. It deals no damage, so it is evasive and needs no target: a hero who walked
/// off is stalked along the bank.
/// </summary>
[Tool]
[GlobalClass]
public partial class MonsterDiveAction : MonsterAction
{
	/// <summary>A new site lies at least this far from the old one, so it never just bobs in place.</summary>
	private const float MinimumMove = 1;
	/// <summary>How many sites compete: the farthest from the hero in flight, else the nearest when none is in striking distance.</summary>
	private const int CompetingSites = 3;

	[ExportGroup("Dive")]
	/// <summary>Seconds the actor fights in the open before it may dive.</summary>
	[Export(PropertyHint.Range, "0,30,0.5,suffix:s")] public float MinimumHuntingTime { get; set; } = 4;
	/// <summary>
	/// Gets away from the hero instead of stalking them: it comes up far off and ambushes them again once they come near.
	/// Pair it with a <see cref="HealthBelowCondition"/> for a badly hurt monster.
	/// </summary>
	[Export] public bool Flees { get; set; }
	/// <summary>Speed of the unseen way to the new spot.</summary>
	[Export(PropertyHint.Range, "0.5,20,0.5,suffix:m/s")] public float TravelSpeed { get; set; } = 4;
	/// <summary>Shortest wait at the new spot, its tell showing, before the hero's approach can wake it.</summary>
	[Export(PropertyHint.Range, "0,10,0.1,suffix:s")] public float MinimumPatience { get; set; } = .8f;
	[Export(PropertyHint.Range, "0,10,0.1,suffix:s")] public float MaximumPatience { get; set; } = 2.5f;

	public override bool IsOffensive => false;

	public override bool IsAvailable(EnemyContext context) => context.Actor is { IsPossessed: false, ActionGate: not null, AmbushComponent: { } ambush }
		&& ambush.HuntingSeconds >= MinimumHuntingTime;

	public override ActorActionRequestResult TryStart(EnemyContext context, Node3D target, out MonsterActionRun run)
	{
		run = null;
		var dive = new MonsterDiveRun(this, target, context.Actor);
		var result = context.Actor.ActionGate.TryAcquire(ActorActionKind.Dash, ActorActionPhase.Active, dive.Interrupted, out var lease);
		if (result != ActorActionRequestResult.Success) return result;
		dive.Begin(lease);
		run = dive;
		return ActorActionRequestResult.Success;
	}

	/// <summary>
	/// Where the actor comes up next: at random among the sites it can strike the hero from, else among the nearest to
	/// them; in flight, among the farthest. A site another lurker holds is out. Without a free one it stays where it sank.
	/// </summary>
	public Transform3D PickSite(EnemyContext context)
	{
		var ambush = context.Actor.AmbushComponent;
		Vector3 from = context.Actor.GlobalPosition;
		Vector3 hero = ambush.ClosestPlayer()?.GlobalPosition ?? from;
		var sites = ambush.LurkSites.Where(site => site.Origin.HorizontalDistanceTo(from) >= MinimumMove && !ambush.IsTaken(site.Origin))
			.OrderBy(site => site.Origin.HorizontalDistanceTo(hero) * (Flees ? -1 : 1)).ToList();
		if (sites.Count == 0) return context.Actor.GlobalTransform with { Basis = Basis.LookingAt(context.Movement.LookAtDirection) };
		int choices = Flees ? 0 : sites.Count(site => site.Origin.HorizontalDistanceTo(hero) <= ambush.WakeRadius);
		if (choices == 0) choices = Mathf.Min(CompetingSites, sites.Count);
		return sites[Mathf.Min((int)context.RandomRange(0, choices), choices - 1)];
	}

	public override void Validate(MonsterValidationContext context)
	{
		base.Validate(context);
		context.Check(EffectiveTarget.Intent == SpellTargetIntent.Self, "a dive needs no hostile: target the actor itself.");
		context.Check(MonsterValidationContext.IsNonnegative(MinimumHuntingTime) && MonsterValidationContext.IsPositive(TravelSpeed)
			&& MonsterValidationContext.IsNonnegative(MinimumPatience) && MaximumPatience >= MinimumPatience,
			"a dive needs a nonnegative MinimumHuntingTime, a positive TravelSpeed and 0 <= MinimumPatience <= MaximumPatience.");
		context.CheckWiring(context.ActionGate != null, "a dive needs the actor's action gate.");
		var ambush = MonsterValidationContext.Object<Node>(context.Actor, "AmbushComponent");
		context.CheckWiring(ambush != null, "a dive needs the actor's AmbushComponent.");
		if (ambush != null)
			context.CheckWiring(!ambush.Get("DormantClip").AsStringName().IsEmpty && !ambush.Get("Buried").AsBool() && ambush.Get("Disguise").AsGodotObject() == null,
				"a dive hides the actor in its AmbushComponent's DormantClip: assign one, without a Disguise or burial.");
	}
}