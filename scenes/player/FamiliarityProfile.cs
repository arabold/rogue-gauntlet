using Godot;

/// <summary>
/// How much use makes a worn item familiar enough to show its numbers (<see cref="EquipableItem.Familiarity"/>): about one
/// floor of fighting for each kind of gear.
/// </summary>
[GlobalClass]
public partial class FamiliarityProfile : Resource
{
	/// <summary>Hits a weapon lands to learn its numbers.</summary>
	[Export(PropertyHint.Range, "1,500,1")] public int HitsToLearn { get; set; } = 40;
	/// <summary>Blows its wearer takes for armor or a shield to learn its numbers.</summary>
	[Export(PropertyHint.Range, "1,500,1")] public int BlowsToLearn { get; set; } = 12;
	/// <summary>Seconds of game time jewelry is worn to learn its numbers.</summary>
	[Export(PropertyHint.Range, "1,3600,1,suffix:s")] public float SecondsToLearn { get; set; } = 240f;
}