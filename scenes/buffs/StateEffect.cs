using Godot;

/// <summary>The states a <see cref="StateEffect"/> puts an actor in; each has one rule, whatever look shows it.</summary>
public enum ActorState
{
	/// <summary>Moves at half speed (<see cref="SlowStatusComponent"/>).</summary>
	Slowed,
	/// <summary>Cannot act, and is Vulnerable (<see cref="FrozenStatusComponent"/>).</summary>
	Stunned,
	/// <summary>Takes +50% from every hit (<see cref="StateEffect.VulnerableDamageScale"/>).</summary>
	Vulnerable,
	/// <summary>
	/// Remembers no ground: the hero's map of the floor is lost and stays away, and the fog closes again over every room
	/// they leave (<see cref="FloorDiscovery.HeroIsForgetful"/>). A monster forgets its target and searches where it last stood
	/// (<see cref="EnemyBase.IsForgetful"/>).
	/// </summary>
	Forgetful,
	/// <summary>
	/// Staggers instead of walking straight (<see cref="ConfusionComponent"/>); a monster also neither attacks nor defends
	/// (<see cref="EnemyBehaviorComponent.IsDisoriented"/>).
	/// </summary>
	Confused,
	/// <summary>Unseen (<see cref="InvisibilityComponent"/>).</summary>
	Invisible,
	/// <summary>Fights for the hero (<see cref="EnemyBase.IsPossessed"/>).</summary>
	Possessed,
	/// <summary>Cannot move or dodge, but turns, attacks, guards and uses items (<see cref="SlowStatusComponent"/>).</summary>
	Rooted,
	/// <summary>
	/// Senses every monster on the floor: their silhouettes show through walls and fog, and the floor map marks them
	/// (<see cref="FloorDiscovery.HeroSensesMonsters"/>).
	/// </summary>
	MindVision,
	/// <summary>Hits neither interrupt, stagger nor push it (<see cref="ActorActionGateComponent.IsSteadfast"/>); they still hurt.</summary>
	Steadfast,
	/// <summary>
	/// Too frightened to fight: a monster stops where it stands and neither attacks nor defends
	/// (<see cref="EnemyBehaviorComponent.IsCowering"/>). It takes no extra damage for it.
	/// </summary>
	Cowering,
}

/// <summary>
/// Puts its target in one <see cref="ActorState"/> while it lasts. Frozen, webbed, petrified, paralyzed and goo-bound are
/// looks of one Stunned; chilled and goo of one Slowed: the look tells where it came from, the state what it does.
/// </summary>
[Tool]
[GlobalClass]
public partial class StateEffect : LastingEffect
{
	/// <summary>
	/// The one damage bonus: a Vulnerable target takes this times every hit, never more. Stunned, staggered, struck from
	/// behind or unaware counts as Vulnerable too (<see cref="HurtBoxComponent"/>).
	/// </summary>
	public const float VulnerableDamageScale = 1.5f;

	[Export] public ActorState State { get; set; }

	public override bool IsValid => base.IsValid && System.Enum.IsDefined(State);

	/// <summary>
	/// Whether the state takes its target out of the fight: Stunned stops it acting, Confused sends it astray, Possessed
	/// turns it on its own side, Forgetful makes it lose its target.
	/// </summary>
	public bool Incapacitates => State is ActorState.Stunned or ActorState.Confused or ActorState.Possessed or ActorState.Forgetful;

	/// <summary>
	/// Refused on a target that shrugs off incapacitation (<see cref="IBuffTarget.ResistsIncapacitation"/>) or fear
	/// (<see cref="IBuffTarget.ResistsFear"/>); the hit still lands.
	/// </summary>
	public override bool CanApplyTo(IBuffTarget target) =>
		base.CanApplyTo(target) && !(Incapacitates && target?.ResistsIncapacitation == true)
			&& !(State == ActorState.Cowering && target?.ResistsFear == true);

	public override LastingEffectSaveData CaptureSaveData(ActiveBuff activation, int level) => new SaveData(State);

	/// <summary>A save's state effect: the state it puts its target in.</summary>
	public sealed record SaveData(ActorState State) : LastingEffectSaveData
	{
		public override LastingEffect CreateEffect() => new StateEffect { State = State };
	}

	public override string Describe(int level = 0, int hits = 1, float powerScale = 1f) => State == ActorState.Vulnerable
		? SpellLevels.Marks(AmountAt(level), Verb("Marks"))
		: ForSeconds(State switch { ActorState.Slowed => "Slows", ActorState.Stunned => "Stuns", ActorState.Forgetful => "Wipes the map and your memory of every room you leave",
			ActorState.Confused => "Confuses", ActorState.Possessed => "Possesses", ActorState.Rooted => "Roots",
			ActorState.Cowering => "Scares monsters",
			ActorState.MindVision => "Senses every monster on the floor",
			ActorState.Steadfast => "Keeps hits from interrupting or staggering you", _ => "Turns invisible" }, level, powerScale);
}
