using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// One pack of monsters that spawn together in one room, and where it belongs: a placement per realm or role it appears
/// in (<see cref="PlacementProfile"/>), so a monster shared by several realms is one pack placed in each, and no realm
/// lists its packs. What it costs a floor's budget follows from its members' threat levels (<see cref="EncounterCatalog.Cost"/>).
/// The <see cref="EncounterCatalog"/> lists every pack.
/// </summary>
[Tool, GlobalClass]
public partial class MonsterPack : Resource
{
	/// <summary>Stable name; run draws of its placements are keyed by it.</summary>
	[Export] public string Id { get; set; } = "";
	/// <summary>The pack's monster scenes, one entry per monster; repeat a scene for several of it.</summary>
	[Export(PropertyHint.TypeString, "4/13:*.tscn")] public string[] Members { get; set; } = [];
	/// <summary>Where the pack spawns and how often; placements with an afterwards weight keep it returning deeper down.</summary>
	[Export] public PlacementProfile[] Placements { get; set; } = [];

	/// <summary>The run-draw key of the placement at <paramref name="index"/>.</summary>
	public string PlacementKey(int index) => $"pack:{Id}#{index}";

	public string[] Validate()
	{
		var errors = new List<string>();
		if (string.IsNullOrWhiteSpace(Id)) errors.Add("Monster pack: assign a stable ID.");
		if (Members is not { Length: > 0 }) errors.Add($"Monster pack {Id}: list its members.");
		if (Placements.Length == 0 || Placements.Any(placement => placement == null)) errors.Add($"Monster pack {Id}: give it placements without empty entries.");
		if (Placements.Any(placement => placement?.Headline == true)) errors.Add($"Monster pack {Id}: headlines are rooms; clear Headline on its placements.");
		errors.AddRange(Placements.Where(placement => placement != null).SelectMany(placement => placement.Validate($"Monster pack {Id}")));
		return errors.ToArray();
	}
}