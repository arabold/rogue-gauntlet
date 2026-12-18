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

	/// <summary>Field notes revealed on first sight. Matchups come from the combat resistances below.</summary>
	[Export(PropertyHint.MultilineText)] public string BestiaryDescription { get; set; } = "";
	[Export] public Texture2D BestiaryPortrait { get; set; }

	/// <summary>Load the equipped scene only on selection. A PackedScene reference here would form a dependency cycle.</summary>
	[Export(PropertyHint.File, "*.tscn")] public string BestiaryScene { get; set; } = "";
	/// <summary>Camera-local center (X, Y) and orthographic height (Z) enclosing idle and attack poses.</summary>
	[Export] public Vector3 BestiaryFrame { get; set; } = new(0, 1, 3);

	[ExportGroup("Balance")]
	/// <summary>The combat role the balance model sizes this monster's stats for.</summary>
	[Export] public MonsterArchetype Archetype { get; set; }
	/// <summary>
	/// The dungeon depth the <see cref="Archetype"/>'s stats are sized for. The pair is the balance model's authoring
	/// input: <c>simulate.py derive</c> writes the health, armor, speed and attack values from it, and
	/// <c>simulate.py audit</c> reports values that drifted.
	/// </summary>
	[Export(PropertyHint.Range, "1,30,0.5,or_greater")] public float BalanceDepth { get; set; } = 1;
	/// <summary>
	/// The monster's share of its <see cref="Archetype"/>'s pace, a balance input like <see cref="BalanceDepth"/>:
	/// <c>simulate.py derive</c> writes <see cref="MoveSpeed"/> as the archetype's speed times this and counts that speed
	/// in the threat level, so a slow blob costs less than a fodder skeleton sized for the same depth. Zero roots it in
	/// place (a tentacle in its pool), which a hero can simply keep away from.
	/// </summary>
	[Export(PropertyHint.Range, "0,2,0.05")] public float SpeedScale { get; set; } = 1;
	/// <summary>
	/// The depth at which this monster is exactly one standard fight, computed by the balance model from the stats and
	/// written by <c>simulate.py derive</c>; read-only in the Inspector. A brute sized for a depth is a harder fight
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
	/// <summary>Where floors place it. A water monster lurks alone, so its packs hold only it.</summary>
	[Export] public MonsterHabitat Habitat { get; set; }
	/// <summary>Optional room and weight preferences for ordinary land packs.</summary>
	[Export] public MonsterSpawnProfile SpawnProfile { get; set; }
	/// <summary>
	/// Monster scenes that spawn around this monster wherever a floor places it, in a pack or as a gatekeeper: fixed company
	/// that follows a leader everywhere, one entry per monster. In a pack they count in its cost, its slots and each
	/// monster's <see cref="MaximumPerFloor"/>; summons and the debug tools spawn the monster alone, and an escort's own
	/// escort is ignored. A water monster lurks alone and takes none.
	/// </summary>
	[Export(PropertyHint.TypeString, "4/13:*.tscn")] public string[] Escort { get; set; } = [];

	[ExportGroup("Stats")]
	[Export(PropertyHint.Range, "1,10000,1,or_greater")] public float MaxHealth { get; set; } = 10;
	[Export(PropertyHint.Range, "0,20,0.1,or_greater")] public float MoveSpeed { get; set; } = 3.2f;
	/// <summary>Base damage reduction before buffs; the hurtbox rolls it against every physical hit (elemental damage passes armor).</summary>
	[Export(PropertyHint.Range, "0,100,0.5,or_greater")] public float Armor { get; set; }
	/// <summary>
	/// A monster resists what it is (<see cref="ResistanceRules"/>), from −100% (double damage and doses) to 100%
	/// (immune): a fiery imp fire +0.5 and water −0.5, the fire demon fire 100%. The monster review sets each.
	/// </summary>
	[Export(PropertyHint.Range, "-1,1,0.05")] public float FireResistance { get; set; }
	[Export(PropertyHint.Range, "-1,1,0.05")] public float EarthResistance { get; set; }
	[Export(PropertyHint.Range, "-1,1,0.05")] public float AirResistance { get; set; }
	[Export(PropertyHint.Range, "-1,1,0.05")] public float WaterResistance { get; set; }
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
		_ => 0,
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
		context.Check(MonsterValidationContext.IsNonnegative(SpeedScale), "Definition.SpeedScale: must be nonnegative and finite.");
		context.Check(MaximumPerFloor >= 0, "Definition.MaximumPerFloor: must be 0 (unlimited) or more.");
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
		if (context.Check(Behavior != null, "Definition.Behavior: assign a behavior Resource."))
			using (context.Scope("Behavior")) Behavior.Validate(context);
	}
}
