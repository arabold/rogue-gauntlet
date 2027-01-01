using Godot;

/// <summary>
/// A realm's own special encounters (<see cref="Realm.Encounters"/>): the nest on its second floor, the gatekeeper on
/// its last and the mimic its chests may hide. Ordinary packs are not the realm's: they come from the
/// <see cref="EncounterCatalog"/> by their placements.
/// </summary>
[Tool, GlobalClass]
public partial class RealmEncounterProfile : Resource
{
	/// <summary>Realm floor whose first two encounter slots become destructible nests.</summary>
	public const int NestFloor = 2;

	[Export] public PackedScene NestScene { get; set; }
	/// <summary>
	/// Whether the realm ends on a gatekeeper. A realm without one builds its last floor like any other; one with a
	/// gatekeeper whose scene is missing reports it and leaves the gatekeeper's room open.
	/// </summary>
	[Export] public bool HasGatekeeper { get; set; } = true;
	[Export] public PackedScene GatekeeperScene { get; set; }
	[Export] public LargeActorFitProfile GatekeeperFit { get; set; }
	[Export] public string GatekeeperName { get; set; } = "Gatekeeper";
	/// <summary>How the gatekeeper's fight lights its realm; without one, the world's <see cref="WorldLighting.DefaultBattleLook"/>.</summary>
	[Export] public BattleLook BattleLook { get; set; }
	/// <summary>The monster a placed chest may turn out to be; without one every chest is a chest.</summary>
	[Export] public PackedScene MimicScene { get; set; }
	/// <summary>Chance that each chest placed on the realm's floors is a mimic, rolled per chest on its own seeded stream.</summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float MimicChance { get; set; }

	/// <summary>
	/// Whether <paramref name="place"/> holds the realm's gatekeeper: its last floor, when it has one. The floors the
	/// deepest realm carries on to below its last are ordinary.
	/// </summary>
	public bool IsGatekeeperFloor(FloorPlace place) => HasGatekeeper && place.Depth == place.Atlas.LastDepthOf(place.Realm);
}