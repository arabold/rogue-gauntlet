using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>How strictly a pack keeps to the rooms its members' spawn profiles (<see cref="MonsterSpawnProfile"/>) name.</summary>
public enum PackResidence
{
	/// <summary>Takes a free room its members prefer at their profile's chance, and is drawn less on floors without one.</summary>
	Prefers,
	/// <summary>Ignores its members' profiles and stands anywhere.</summary>
	Roams,
	/// <summary>
	/// Spawns only as the resident of a lair, a room carrying a tag every profiled member prefers, and never joins the
	/// ordinary draw; a floor without such a room never draws it. Its room takes no other pack.
	/// </summary>
	Resides,
}

/// <summary>
/// One pack of monsters that spawn together in one room, and where it belongs: a placement per realm or role it appears
/// in (<see cref="PlacementProfile"/>), so a monster shared by several realms is one pack placed in each, and no realm
/// lists its packs. What it costs a floor's budget follows from its <see cref="ThreatLevel"/>.
/// The <see cref="EncounterCatalog"/> lists every pack.
/// </summary>
[Tool, GlobalClass]
public partial class MonsterPack : Resource
{
	/// <summary>Stable name; run draws of its placements are keyed by it.</summary>
	[Export] public string Id { get; set; } = "";
	/// <summary>The pack's monster scenes, one entry per monster; repeat a scene for several of it.</summary>
	[Export(PropertyHint.TypeString, "4/13:*.tscn")] public string[] Members { get; set; } = [];
	/// <summary>
	/// The depth at which fighting the whole pack, escorts included, is exactly one standard fight, on the scale of
	/// <see cref="MonsterDefinition.ThreatLevel"/>: measured in the combat arena and written by the balance model
	/// (<c>simulate.py measure</c>, then <c>derive --only threat</c>); read-only in the Inspector.
	/// </summary>
	[Export(PropertyHint.Range, "-20,40,0.01,or_greater,or_less")] public float ThreatLevel { get; set; } = 1;
	/// <summary>Optional disguised variant every member spawns as: a lone or paired sentry, or a four-guard aisle, in a room or else along a path.</summary>
	[Export(PropertyHint.File, "*.tscn")] public string AmbushScene { get; set; } = "";
	/// <summary>
	/// Optional buried variant (<see cref="AmbushComponent.Buried"/>) of one of the members: the members of its kind lie
	/// beside neighbouring graves of the pack's room and rise together when the hero comes close to any of them. Members
	/// beyond the free graves are left out; in a room without any grave the whole pack stands.
	/// </summary>
	[Export(PropertyHint.File, "*.tscn")] public string BuriedScene { get; set; } = "";
	/// <summary>
	/// Optional nest (<see cref="HatchingNest"/>) the whole pack waits in, all members alike. The pack costs its members; the
	/// nest hatches as many, one more or one fewer. Without a clear spot for it they stand in the open.
	/// </summary>
	[Export(PropertyHint.File, "*.tscn")] public string NestScene { get; set; } = "";
	/// <summary>Where the pack spawns and how often; placements with an afterwards weight keep it returning deeper down.</summary>
	[Export] public PlacementProfile[] Placements { get; set; } = [];
	/// <summary>
	/// Whether the pack returns however far its threat lies below the floor (<see cref="EncounterCatalog.ReturningReach"/>):
	/// for thieves, whose danger is what they take, not how they fight.
	/// </summary>
	[Export] public bool AlwaysReturns { get; set; }
	/// <summary>How strictly the pack keeps to its members' preferred rooms.</summary>
	[Export] public PackResidence Residence { get; set; }

	/// <summary>The run-draw key of the placement at <paramref name="index"/>.</summary>
	public string PlacementKey(int index) => $"pack:{Id}#{index}";

	/// <summary>The balance model owns <see cref="ThreatLevel"/>, so the Inspector shows it without letting it be edited.</summary>
	public override void _ValidateProperty(Godot.Collections.Dictionary property)
	{
		if (property["name"].AsStringName() == PropertyName.ThreatLevel)
			property["usage"] = (int)(property["usage"].As<PropertyUsageFlags>() | PropertyUsageFlags.ReadOnly);
	}

	public string[] Validate()
	{
		var errors = new List<string>();
		if (string.IsNullOrWhiteSpace(Id)) errors.Add("Monster pack: assign a stable ID.");
		if (Members is not { Length: > 0 }) errors.Add($"Monster pack {Id}: list its members.");
		if (!string.IsNullOrEmpty(AmbushScene) && (Members?.Length is not (1 or 2 or 4) || Members.Distinct().Count() != 1))
			errors.Add($"Monster pack {Id}: an ambush requires one, two or four identical guards.");
		if (!string.IsNullOrEmpty(NestScene) && (Members?.Distinct().Count() != 1 || !string.IsNullOrEmpty(AmbushScene) || !string.IsNullOrEmpty(BuriedScene)))
			errors.Add($"Monster pack {Id}: a nest holds one kind of monster, neither disguised nor buried.");
		if (Placements.Length == 0 || Placements.Any(placement => placement == null)) errors.Add($"Monster pack {Id}: give it placements without empty entries.");
		if (Placements.Any(placement => placement != null && placement.Role != RoomRole.Ordinary)) errors.Add($"Monster pack {Id}: only rooms are headlines, rare or dens; make its placements ordinary.");
		errors.AddRange(Placements.Where(placement => placement != null).SelectMany(placement => placement.Validate($"Monster pack {Id}")));
		return errors.ToArray();
	}
}