using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Assembles every room or room-group from weighted <see cref="RoomDefinition"/>s: entrances, exits and trap gauntlets
/// from their own pools, every other slot from <see cref="Rooms"/>. Each definition gets its own seed from the
/// layout stream. The authored pool is the catalog of every realm's definitions; <see cref="ForLook"/> narrows it to
/// one look and <see cref="ForFloor"/> to the rooms placed on one floor.
/// </summary>
[Tool]
[GlobalClass]
public partial class RoomPool : Resource
{
	/// <summary>Weighted room definitions for the level entrance, each carrying up-stairs.</summary>
	[Export] public RoomDefinition[] Entrances { get; set; } = [];
	/// <summary>Weighted room definitions for the level exit, each carrying down-stairs.</summary>
	[Export] public RoomDefinition[] Exits { get; set; } = [];
	/// <summary>Weighted room definitions for every other slot: on the authored pool, every room that exists.</summary>
	[Export] public RoomDefinition[] Rooms { get; set; } = [];
	/// <summary>
	/// Trap gauntlets, which only a group's gauntlet slot draws (<see cref="RoomPoolSlot.Gauntlet"/>), on the floors the
	/// run schedules them (<see cref="GauntletProfile"/>). Kept apart from <see cref="Rooms"/>, which any layout may draw.
	/// </summary>
	[Export] public RoomDefinition[] Gauntlets { get; set; } = [];

	/// <summary>The look this view assembles for; null on the authored pool.</summary>
	public WorldTag Look { get; private init; }
	/// <summary>The room of the view's realm that a group's gatekeeper slot draws (<see cref="Realm.GatekeeperRoom"/>); null on the authored pool.</summary>
	public RoomDefinition Gatekeeper { get; private init; }
	/// <summary>The floor whose realm schedule this view follows; null on views that offer every definition.</summary>
	public RealmFloor Floor { get; private init; }

	/// <summary>Every definition the pool assembles: ordinary rooms, then entrances, exits, gauntlets and the realm's gatekeeper room.</summary>
	public RoomDefinition[] AllDefinitions => [.. Rooms, .. Entrances, .. Exits, .. Gauntlets, .. Gatekeeper == null ? [] : new[] { Gatekeeper }];

	/// <summary>The view of <paramref name="realm"/>'s look that knows its gatekeeper's room.</summary>
	public RoomPool ForRealm(Realm realm) => ForLook(realm?.Look, realm?.GatekeeperRoom);

	public RoomPool ForLook(WorldTag look) => ForLook(look, null);

	private RoomPool ForLook(WorldTag look, RoomDefinition gatekeeper) => new()
	{
		Look = look, Entrances = In(Entrances, look), Exits = In(Exits, look), Rooms = In(Rooms, look),
		Gauntlets = In(Gauntlets, look), Gatekeeper = gatekeeper,
	};

	private static RoomDefinition[] In(RoomDefinition[] definitions, WorldTag look) =>
		definitions.Where(def => def == null || def.SupportsLook(look)).ToArray();

	/// <summary>
	/// This view for one floor: the ordinary rooms its realm schedules there (all of this view's when the realm schedules
	/// none), the floor's say over which rooms a layout or room group may draw (<see cref="RealmFloor.Offers"/>) and the
	/// one <paramref name="gauntlet"/> the run schedules there (none without).
	/// </summary>
	public RoomPool ForFloor(RealmFloor floor, RoomDefinition gauntlet = null) => new()
	{
		Look = Look, Floor = floor, Entrances = Entrances, Exits = Exits,
		Rooms = floor?.IsScheduled == true ? [.. floor.Rooms] : Rooms,
		Gauntlets = gauntlet == null ? [] : [gauntlet], Gatekeeper = Gatekeeper,
	};

	/// <summary>
	/// <paramref name="options"/> with what this view knows of <paramref name="definition"/>: the look and motifs of its
	/// floor unless the caller names its own, and for an entrance or exit the realm its stairs lead to.
	/// </summary>
	public RoomAssemblyOptions Resolve(RoomDefinition definition, RoomAssemblyOptions options)
	{
		var resolved = options with { Look = options.Look ?? Look, Motifs = options.Motifs ?? Floor?.Place.Motifs };
		if (Floor?.Place is not { } place) return resolved;
		if (Entrances.Contains(definition)) return resolved.WithStairs(place.Realm, place.Above, down: false);
		return Exits.Contains(definition) ? resolved.WithStairs(place.Realm, place.Below, down: true) : resolved;
	}

	/// <summary>Whether this view offers <paramref name="definition"/>: it suits the view's look and its floor offers it.</summary>
	public bool Offers(RoomDefinition definition) =>
		definition != null && definition.SupportsLook(Look) && Floor?.Offers(definition) != false;

	/// <summary>The draw weight of <paramref name="definition"/> here: its own, scaled by the floor's realm schedule.</summary>
	public float WeightOf(RoomDefinition definition) => definition.Weight * (Floor?.WeightOf(definition) ?? 1f);

	/// <summary>
	/// The definitions this floor offers that have not reached their <see cref="RoomDefinition.MaxPerFloor"/>, counting
	/// uses with <paramref name="getUses"/> (no limit without it).
	/// </summary>
	public List<T> Available<T>(IEnumerable<T> definitions, Func<RoomDefinition, int> getUses = null) where T : RoomDefinition =>
		definitions.Where(def => Offers(def) && (getUses == null || def.MaxPerFloor <= 0 || getUses(def) < def.MaxPerFloor)).ToList();

	public RoomCluster CreateEntrance(RandomNumberGenerator rng, RoomAssemblyOptions options = null) =>
		Assemble(Entrances, "entrance", rng, options: options);

	public RoomCluster CreateExit(RandomNumberGenerator rng, RoomAssemblyOptions options = null) =>
		Assemble(Exits, "exit", rng, options: options);

	public RoomCluster CreateStandardRoom(RandomNumberGenerator rng, Func<RoomDefinition, int> getUses = null, RoomAssemblyOptions options = null) =>
		Assemble(Rooms, "room", rng, getUses, options);

	/// <summary>Lets the active layout release unplaced clusters if a later room fails to assemble.</summary>
	internal event Action<RoomCluster> ClusterCreated;

	/// <summary>Assembles an explicit <paramref name="definition"/> in this pool's realm context.</summary>
	public RoomCluster CreateFrom(RoomDefinition definition, RandomNumberGenerator rng, RoomAssemblyOptions options = null)
	{
		ArgumentNullException.ThrowIfNull(definition);
		ulong seed = ((ulong)rng.Randi() << 32) | rng.Randi();
		var cluster = RoomAssembler.AssembleCluster(definition, seed, Resolve(definition, options ?? new RoomAssemblyOptions()), this);
		ClusterCreated?.Invoke(cluster);
		return cluster;
	}

	/// <summary>A random slot may try another eligible definition on a failed fit. Explicit requests and authoring errors stay strict.</summary>
	private RoomCluster Assemble(
		RoomDefinition[] definitions,
		string slot,
		RandomNumberGenerator rng,
		Func<RoomDefinition, int> getUses = null,
		RoomAssemblyOptions options = null)
	{
		if (definitions.Length == 0 || definitions.Any(def => def == null))
			throw new InvalidOperationException($"Room pool: assign every {slot} entry{(Look == null ? "" : $" for the {Look} look")}.");
		// A branch can require more doors than a narrow room can support. Apply that
		// constraint before the soft per-floor limits, so relaxing a cap never loses it.
		var minimum = options?.MinDoorways;
		var candidates = minimum.HasValue
			? definitions.Where(def => def.SupportsDoorways(minimum))
			: definitions;
		var offered = Available(candidates, getUses);
		// A floor of many rooms uses every limit up. Rooms made to stand once still do while another can take their place.
		if (offered.Count == 0) offered = [.. candidates.Where(def => def.MaxPerFloor != 1)];
		if (offered.Count == 0) offered = [.. candidates];
		if (offered.Count == 0) throw new RoomFitException($"No {slot} supports {minimum} required doorways.");
		while (true)
		{
			var definition = getUses == null
				? Weighted.Pick(offered, WeightOf, rng)
				: Weighted.PickBalanced(offered, WeightOf, getUses, rng);
			try
			{
				return CreateFrom(definition, rng, options);
			}
			catch (RoomFitException) when (offered.Count > 1)
			{
				offered.Remove(definition);
			}
		}
	}
}