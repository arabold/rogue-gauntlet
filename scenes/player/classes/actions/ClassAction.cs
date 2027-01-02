using Godot;

/// <summary>
/// A class's own move on L, the same whatever its hands hold: a shared, stateless definition a <see cref="CharacterClass"/>
/// authors. It costs no mana; the hero's <see cref="ClassActionComponent"/> keeps its recharge.
/// </summary>
[Tool]
[GlobalClass]
public abstract partial class ClassAction : Resource
{
	[Export] public string DisplayName { get; set; } = "";
	/// <summary>What the move does, in one short sentence without numbers.</summary>
	[Export(PropertyHint.MultilineText)] public string Description { get; set; } = "";
	/// <summary>The gold glyph of its action button.</summary>
	[Export] public Texture2D Glyph { get; set; }
	/// <summary>Seconds from the end of the move until it is ready again.</summary>
	[Export(PropertyHint.Range, "0,60,0.5,suffix:s")] public float Recharge { get; set; } = 10f;
	/// <summary>Seconds the move takes; its animation clip stretches to fit.</summary>
	[Export(PropertyHint.Range, "0.1,3,0.05,suffix:s")] public float Duration { get; set; } = 0.6f;

	/// <summary>What the move's hits and casts are credited to (<see cref="DamageCredit.MeansId"/>), so it is told from weapons and crystal spells.</summary>
	public virtual string MeansId => ResourcePath;

	/// <summary>
	/// The hero level at which each stage of the move begins, rising from 1. A stage is the spell level the move acts at;
	/// it follows from the hero's level alone, so nothing is chosen or saved.
	/// </summary>
	[Export] public int[] StageLevels { get; set; } = [1];

	/// <summary>What each stage brings, in a few words without numbers, for the Hero page's Skill path.</summary>
	[Export] public string[] StageTitles { get; set; } = [];

	/// <summary>What the player reads as each stage after the first begins.</summary>
	[Export] public string[] UpgradeLines { get; set; } = [];

	/// <summary>The move's stage, from 1, for a hero of <paramref name="heroLevel"/>.</summary>
	public int StageAt(int heroLevel)
	{
		int stage = 1;
		while (stage < (StageLevels?.Length ?? 0) && heroLevel >= StageLevels[stage]) stage++;
		return stage;
	}

	/// <summary>The line announcing the stage that begins at exactly <paramref name="heroLevel"/>; none at any other level.</summary>
	public string UpgradeLineAt(int heroLevel)
	{
		int stage = StageAt(heroLevel);
		return stage > 1 && StageLevels[stage - 1] == heroLevel && stage - 2 < (UpgradeLines?.Length ?? 0) ? UpgradeLines[stage - 2] : null;
	}

	/// <summary>Metres within which the move catches monsters at <paramref name="stage"/>; 0 for one that only strengthens the hero.</summary>
	public virtual float ReachAt(int stage) => 0;

	/// <summary>Validates and captures the move; mutates nothing.</summary>
	public abstract bool TryPrepare(Player player, out PreparedAttack attack);

	/// <summary>Starts a prepared move; false leaves the recharge unspent.</summary>
	public abstract bool StartPrepared(Player player, PreparedAttack attack, ActorActionLease lease);
}