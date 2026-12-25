using Godot;

/// <summary>
/// Encircle holds a spread ring position around a target whose attack slots are all taken. Flank moves to the monster's
/// ring point before it closes in (<see cref="FlankStrategy"/>). Both are ring goals: the host moves the monster to its
/// point on the target's ring. Hover never holds still: the monster darts to a fresh point around the target every
/// burst (<see cref="ErraticFlightStrategy"/>).
/// </summary>
public enum EnemyMovementGoal { Hold, Approach, Retreat, Encircle, Flank, Hover }

/// <summary>
/// A decision, not a locomotion operation; the host applies navigation and action restrictions. Offensive actions start
/// only while <see cref="AllowAttack"/> is set; support actions start either way. An approach ends within
/// <see cref="DesiredDistance"/> of the target, or at the primary action's reach when it is 0. For the ring goals,
/// <see cref="DesiredDistance"/> is the ring's radius, <see cref="Arc"/> the degrees behind the target that ring points
/// spread over (<see cref="AttackSlotsComponent.GetRingBearing"/>) and <see cref="OrbitStep"/> the most degrees the
/// monster swings around the target per ring point, so it circles the target instead of crossing it. A hover darts to a
/// point <see cref="DesiredDistance"/> from the target, swung up to <see cref="OrbitStep"/> degrees either way, and
/// picks the next after about <see cref="Burst"/> seconds or on arrival.
/// </summary>
public readonly record struct EnemyMovementIntent(EnemyMovementGoal Goal, bool AllowAttack, float DesiredDistance = 0,
	float Arc = 360, float OrbitStep = 180, float Burst = 0);

/// <summary>Shared positioning policy; no per-actor state belongs on a Resource.</summary>
[Tool]
[GlobalClass]
public abstract partial class EnemyMovementStrategy : Resource
{
	/// <summary>The positioning decision; the host asks it only when <see cref="Preempt"/> returned null.</summary>
	public abstract EnemyMovementIntent Evaluate(EnemyContext context);

	/// <summary>
	/// A movement that outranks the profile's low-health retreat and flank, such as a thief running off with its loot
	/// (<see cref="RetreatWhileStrategy"/>); null leaves the decision to them and <see cref="Evaluate"/>. The host asks
	/// this first, and a strategy that wraps a pattern passes the pattern's through.
	/// </summary>
	public virtual EnemyMovementIntent? Preempt(EnemyContext context) => null;

	/// <summary>
	/// Whether the actor can get at <paramref name="target"/>, which keeps it pursuing: by walking there along its chase
	/// field (door-aware, size-aware), unless the strategy never moves. <paramref name="whenUnknown"/> answers while
	/// that field is still being built.
	/// </summary>
	public virtual bool CanReach(EnemyContext context, Node3D target, bool whenUnknown) =>
		context.Navigation.CanReach(target, whenUnknown);

	/// <summary>Lets stateful tactics react to a committed attack without coupling the host to a strategy type.</summary>
	public virtual void AttackAccepted(EnemyContext context, AttackIdentity identity) { }

	/// <summary>Authoring problems against the combat profile this strategy positions for.</summary>
	public virtual void Validate(MonsterValidationContext context, EnemyCombatProfile combat) { }

	/// <summary>Strategies that close to melee need an offensive action to close for.</summary>
	protected static void RequirePrimary(MonsterValidationContext context, EnemyCombatProfile combat) =>
		context.Check(combat.PrimaryOffense != null, "MovementStrategy: list an offensive attack or spell; the first one sets the engagement range.");
}
