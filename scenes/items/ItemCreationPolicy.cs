using Godot;

/// <summary>Inspector-authored creation rules. Null/fixed policies never roll gameplay state.</summary>
[Tool]
[GlobalClass]
public partial class ItemCreationPolicy : Resource
{
	[Export] public bool RollEquipment { get; set; }
	/// <summary>Quality odds by depth, base-stat bands and affix counts; required when equipment rolls.</summary>
	[Export] public QualityLadder QualityLadder { get; set; }
	[Export(PropertyHint.Range, "0,1,0.01")] public float OrdinaryCurseChance { get; set; }
	[Export(PropertyHint.Range, "0,1,0.01")] public float BargainChance { get; set; }
	[Export] public int BargainFromTier { get; set; } = 2;
	[Export] public CurseProfile[] CurseProfiles { get; set; } = [];

	public bool RollsCurses => OrdinaryCurseChance != 0 || BargainChance != 0;
	/// <summary>Whether a reward under this policy may be <paramref name="item"/>: one without curses to give, such as a
	/// gatekeeper's or a nest's, never yields a piece that is always cursed.</summary>
	public bool Allows(Item item) => CurseProfiles.Length > 0 || item is not EquipableItem { AlwaysCursed: true };
	[Export] public bool RollFoodContamination { get; set; }
}