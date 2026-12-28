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
	[Export] public bool RollFoodContamination { get; set; }
}