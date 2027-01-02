using System.Linq;
using Godot;

/// <summary>Where a floor places a monster.</summary>
public enum MonsterHabitat
{
	/// <summary>On walkable floor, in a room's open tiles.</summary>
	Floor,
	/// <summary>In a pool, beside a bank it can reach the hero from; floors without water never draw it.</summary>
	Water,
}

/// <summary>Shared monster defaults. Scenes compose capabilities; components own live state.</summary>
[Tool]
[GlobalClass]
public partial class MonsterDefinition : Resource
{
	[Export] public string Id { get; set; } = "";
	[Export] public string DisplayName { get; set; } = "";
	/// <summary>
	/// The <see cref="Id"/> of the monster this is a variant of, summoned or bred in a den. It carries that monster's name, and sighting it
	/// fills that monster's bestiary page: players meet one kind of creature, however it got there. Empty for a monster
	/// with a page of its own.
	/// </summary>
	[Export] public string VariantOf { get; set; } = "";
	/// <summary>The name for tools and combat traces, which keep a variant apart from its monster; players see <see cref="DisplayName"/>.</summary>
	public string DebugName => string.IsNullOrEmpty(VariantOf) ? DisplayName : $"{DisplayName} ({Id})";
	/// <summary>The journal's ID for a sighting of this monster.</summary>
	public string BestiaryId => string.IsNullOrEmpty(VariantOf) ? Id : VariantOf;

	[ExportGroup("Sound")]
	/// <summary>Its body, or spirit, giving out. What it sounds like as it attacks belongs to its actions.</summary>
	[Export] public SoundCueProfile DeathCue { get; set; }
	/// <summary>Its own footfall, whatever the floor: plate, claws, bare bone. Unassigned, it walks silently.</summary>
	[Export] public SoundCueProfile FootstepCue { get; set; }
	/// <summary>How far one step carries it; longer for longer legs.</summary>
	[Export(PropertyHint.Range, "0.4,4,0.05,suffix:m")] public float StepDistance { get; set; } = 1.6f;
	/// <summary>Optional theme for this monster when it seals a gatekeeper room.</summary>
	[Export] public MusicProfile BossMusic { get; set; }

	[ExportGroup("Balance")]
	/// <summary>Whether its body may be raised, by Restless Dead or the Evil Sorceress. Disable for enemies that can produce additional actors or rewards.</summary>
	[Export] public bool CanRise { get; set; } = true;
	/// <summary>The combat role the balance model sizes this monster's stats for.</summary>
	[Export] public MonsterArchetype Archetype { get; set; }
	/// <summary>
	/// The dungeon depth the <see cref="Archetype"/>'s stats are sized for. The pair is the balance model's authoring
	/// input: <c>simulate.py derive</c> writes the health, armor and damage from it, and <c>simulate.py audit</c> reports
	/// values that drifted. Speeds and attack timings are authored by hand.
	/// </summary>
	[Export(PropertyHint.Range, "1,30,0.5,or_greater")] public float BalanceDepth { get; set; } = 1;
	/// <summary>
	/// The depth at which this monster, met alone, is exactly one standard fight; its experience follows from it. Measured
	/// in the combat arena and written by the balance model (<c>simulate.py measure</c>, then
	/// <c>derive --only threat</c>); read-only in the Inspector. A brute sized for a depth is a harder fight
	/// there, so its threat level is above its <see cref="BalanceDepth"/>; a lone swarmer is far easier, so its level
	/// can fall below 1 or even 0 (the scale is logarithmic in fight cost).
	/// </summary>
	[Export(PropertyHint.Range, "-20,40,0.01,or_greater")] public float ThreatLevel { get; set; } = 1;

	[ExportGroup("Encounters")]
	/// <summary>
	/// Most of this monster one floor's packs may hold, so a special monster stays rare instead of filling a floor: once
	/// a floor holds this many, its realm draws no more packs with it. 0 leaves it unlimited.
	/// </summary>
	[Export(PropertyHint.Range, "0,32")] public int MaximumPerFloor { get; set; }
	/// <summary>
	/// Most floors of one run whose packs may hold this monster, so a loner or a thief stays an event: each run deals that
	/// many of the floors its packs can appear on, and the others never draw a pack with it. Together with a
	/// <see cref="MaximumPerFloor"/> of 1 it is the most a run can hold. 0 leaves it unlimited.
	/// </summary>
	[Export(PropertyHint.Range, "0,25")] public int FloorsPerRun { get; set; }
	/// <summary>Where floors place it. A water monster lurks alone, so its packs hold only it.</summary>
	[Export] public MonsterHabitat Habitat { get; set; }
	/// <summary>Optional room and weight preferences for ordinary land packs.</summary>
	[Export] public MonsterSpawnProfile SpawnProfile { get; set; }
	/// <summary>
	/// Monster scenes that spawn around this monster wherever a floor places it, in a pack or as a gatekeeper: fixed company
	/// that follows a leader everywhere, one entry per monster. In a pack they count in its threat level, its slots and each
	/// monster's <see cref="MaximumPerFloor"/>; summons and the debug tools spawn the monster alone, and an escort's own
	/// escort is ignored. Around a gatekeeper, water monsters lurk in the pools of its room and disguised ones flank the way
	/// to it. A water monster lurks alone and takes none.
	/// </summary>
	[Export(PropertyHint.TypeString, "4/13:*.tscn")] public string[] Escort { get; set; } = [];

	[ExportGroup("Stats")]
	[Export(PropertyHint.Range, "1,10000,1,or_greater")] public float MaxHealth { get; set; } = 50;
	/// <summary>Metres per second when chasing; 0 roots it in place (a tentacle in its pool).</summary>
	[Export(PropertyHint.Range, "0,20,0.1,or_greater")] public float MoveSpeed { get; set; } = 3.2f;
	/// <summary>Base damage reduction before buffs; the hurtbox rolls it against every physical hit (elemental damage passes armor).</summary>
	[Export(PropertyHint.Range, "0,500,0.5,or_greater")] public float Armor { get; set; }
	/// <summary>
	/// A monster resists what it is (<see cref="ResistanceRules"/>), from −100% (double damage and doses) to 100%
	/// (immune): a fiery imp fire +0.5 and water −0.5, the fire demon fire 100%. The monster review sets each.
	/// </summary>
	[Export(PropertyHint.Range, "-1,1,0.05")] public float FireResistance { get; set; }
	[Export(PropertyHint.Range, "-1,1,0.05")] public float EarthResistance { get; set; }
	[Export(PropertyHint.Range, "-1,1,0.05")] public float AirResistance { get; set; }
	[Export(PropertyHint.Range, "-1,1,0.05")] public float WaterResistance { get; set; }
	/// <summary>The dead and things of stone are immune (1); spiders, snakes and slimes resist half.</summary>
	[Export(PropertyHint.Range, "-1,1,0.05")] public float PoisonResistance { get; set; }
	/// <summary>
	/// States nothing can put this monster in, for what it is: the dead and demons know no fear, a mindless slime has no wits
	/// to confuse. What its <see cref="Archetype"/> already shrugs off need not be listed (<see cref="IsImmuneTo"/>).
	/// </summary>
	[Export] public Godot.Collections.Array<ActorState> Immunities { get; set; } = [];
	/// <summary>What the monster drops on death and how often.</summary>
	[Export] public LootDropProfile Loot { get; set; }
	[Export] public EnemyBehaviorProfile Behavior { get; set; }

	/// <summary>The authored resistance to <paramref name="element"/>; physical damage and arcane have none.</summary>
	public float Resistance(DamageElement element) => element switch
	{
		DamageElement.Fire => FireResistance,
		DamageElement.Earth => EarthResistance,
		DamageElement.Air => AirResistance,
		DamageElement.Water => WaterResistance,
		DamageElement.Poison => PoisonResistance,
		_ => 0,
	};

	/// <summary>
	/// Whether nothing can put it in <paramref name="state"/>: one of its <see cref="Immunities"/>, or its role's. A boss is
	/// the fight, so nothing takes it out of it, and neither a boss nor a brute ever cowers.
	/// </summary>
	public bool IsImmuneTo(ActorState state) => Immunities?.Contains(state) == true || Archetype switch
	{
		MonsterArchetype.Boss => state == ActorState.Cowering || StateEffect.Incapacitates(state),
		MonsterArchetype.Brute => state == ActorState.Cowering,
		_ => false,
	};

	/// <summary>The balance model owns <see cref="ThreatLevel"/>, so the Inspector shows it without letting it be edited.</summary>
	public override void _ValidateProperty(Godot.Collections.Dictionary property)
	{
		if (property["name"].AsStringName() == PropertyName.ThreatLevel)
			property["usage"] = (int)(property["usage"].As<PropertyUsageFlags>() | PropertyUsageFlags.ReadOnly);
	}

	public void Validate(MonsterValidationContext context)
	{
		context.Check(!string.IsNullOrWhiteSpace(Id), "Definition.Id: enter a stable monster ID.");
		context.Check(!string.IsNullOrWhiteSpace(DisplayName), "Definition.DisplayName: enter a display name.");
		context.Check(MonsterValidationContext.IsPositive(BalanceDepth), "Definition.BalanceDepth: must be positive and finite.");
		context.Check(MaximumPerFloor >= 0, "Definition.MaximumPerFloor: must be 0 (unlimited) or more.");
		context.Check(FloorsPerRun >= 0, "Definition.FloorsPerRun: must be 0 (unlimited) or more.");
		if (context.Check(Escort != null, "Definition.Escort: use an empty list for no escort."))
		{
			context.Check(Escort.All(path => !string.IsNullOrWhiteSpace(path)), "Definition.Escort: remove empty entries.");
			context.Check(Escort.Length == 0 || Habitat != MonsterHabitat.Water, "Definition.Escort: a water monster lurks alone; clear its escort.");
		}
		if (SpawnProfile != null)
			using (context.Scope("SpawnProfile")) SpawnProfile.Validate(context);
		context.Check(MonsterValidationContext.IsPositive(MaxHealth), "Definition.MaxHealth: must be positive and finite.");
		context.Check(MonsterValidationContext.IsNonnegative(MoveSpeed), "Definition.MoveSpeed: must be nonnegative and finite.");
		context.Check(MonsterValidationContext.IsNonnegative(Armor), "Definition.Armor: must be nonnegative and finite.");
		foreach (var element in ResistanceRules.Elements)
			context.Check(Resistance(element) is >= ResistanceRules.Floor and <= ResistanceRules.Immune,
				$"Definition.{element}Resistance: must lie within {ResistanceRules.Floor:P0} and {ResistanceRules.Immune:P0}.");
		if (context.Check(Immunities != null, "Definition.Immunities: use an empty list for no immunity."))
			context.Check(Immunities.All(state => System.Enum.IsDefined(state)) && Immunities.Distinct().Count() == Immunities.Count,
				"Definition.Immunities: list each state once.");
		if (context.Check(Behavior != null, "Definition.Behavior: assign a behavior Resource."))
			using (context.Scope("Behavior")) Behavior.Validate(context);
	}
}