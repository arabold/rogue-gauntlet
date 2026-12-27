using Godot;

/// <summary>
/// Something a run should not go without for long. Each floor brings it by chance, and every floor that does not raises
/// the chance on the next, until one does and the chance starts over.
/// </summary>
[Tool, GlobalClass]
public partial class LootPityNeed : Resource
{
	/// <summary>Keys the need's random streams; stable and unique within its profile.</summary>
	[Export] public string Id { get; set; } = "";
	/// <summary>The chance on the run's first floor and on the floor after a find.</summary>
	[Export(PropertyHint.Range, "0,1,0.05")] public float StartChance { get; set; } = 0.2f;
	/// <summary>What each floor without a find adds to the next floor's chance.</summary>
	[Export(PropertyHint.Range, "0,1,0.05")] public float ChancePerMiss { get; set; } = 0.2f;
	/// <summary>What the finds are, dealt from a shuffled bag: each comes once before any repeats.</summary>
	[Export] public LootPityPick[] Picks { get; set; } = [];

	public float ChanceAfter(int misses) => StartChance + ChancePerMiss * misses;
}
