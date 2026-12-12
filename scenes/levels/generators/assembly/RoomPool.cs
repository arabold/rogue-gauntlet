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
	/// <summary>The floor whose realm schedule this view follows; null on views that offer every definition.</summary>
	public RealmFloor Floor { get; private init; }

	/// <summary>Every definition the pool assembles: ordinary rooms, then entrances, exits and gauntlets.</summary>
	public RoomDefinition[] AllDefinitions => [.. Rooms, .. Entrances, .. Exits, .. Gauntlets];

	public RoomPool ForLook(WorldTag look) => new()
	{
		Look = look, Entrances = In(Entrances, look), Exits = In(Exits, look), Rooms = In(Rooms, look),
		Gauntlets = In(Gauntlets, look),
	};

	private static RoomDefinition[] In(RoomDefinition[] definitions, WorldTag look) =>
		definitions.Where(def => def == null || def.SupportsLook(look)).ToArray();

	/// <summary>
	/// This view for one floor: the ordinary rooms its realm schedules there (all of this view's when the realm schedules
	/// none), the floor's say over which rooms a layout or room group may draw (<see cref="RealmFloor.Offers"/>), the
	/// one <paramref name="gauntlet"/> the run schedules there (none without), and on a floor that descends into another
	/// look (<see cref="FloorPlace.DescentLook"/>) only the exits built in it. Throws when no exit is: a descent never
	/// quietly keeps the floor's own look.
	/// </summary>
	public RoomPool ForFloor(RealmFloor floor, RoomDefinition gauntlet = null)
	{
		var descent = floor?.Place.DescentLook;
		var exits = descent == null ? Exits : In(Exits, descent);
		if (descent != null && Exits.Any(def => def != null) && !exits.Any(def => def != null))
			throw new InvalidOperationException($"Room pool: no exit room is built in the {descent} look, which realm {floor.Place.Realm.Id}'s last floor descends into.");
		return new()
		{
			Look = Look, Floor = floor, Entrances = Entrances, Exits = exits,
			Rooms = floor?.IsScheduled == true ? [.. floor.Rooms] : Rooms,
			Gauntlets = gauntlet == null ? [] : [gauntlet],
		};
	}

	/// <summary>
	/// The look <paramref name="definition"/> is built in on this view: an exit on a floor that descends into another
	/// look takes that look, anything else this view's look (null on the authored pool, which takes every style).
	/// Layouts never name it, so every room of a floor builds in the look its pool resolves.
	/// </summary>
	public WorldTag LookOf(RoomDefinition definition) => Descends(definition) ? Floor.Place.DescentLook : Look;

	/// <summary>The motifs <paramref name="definition"/> builds with: the descent room takes the floor below's with its
	/// look (<see cref="FloorPlace.DescentMotifs"/>), anything else this floor's; null without a floor (previews).</summary>
	public IReadOnlySet<WorldTag> MotifsOf(RoomDefinition definition) => Descends(definition) ? Floor.Place.DescentMotifs : Floor?.Place.Motifs;

	private bool Descends(RoomDefinition definition) => Floor?.Place.DescentLook != null && Exits.Contains(definition);

	/// <summary>This view's look when <paramref name="definition"/> is built in another, so it prefers the styles this
	/// floor does not use (<see cref="RoomAssemblyOptions.Contrast"/>); null when it builds in the floor's own.</summary>
	public WorldTag ContrastOf(RoomDefinition definition) => Equals(LookOf(definition), Look) ? null : Look;

	/// <summary>Whether this view offers <paramref name="definition"/>: it suits the look it is built in and its floor offers it.</summary>
	public bool Offers(RoomDefinition definition) =>
		definition != null && definition.SupportsLook(LookOf(definition)) && Floor?.Offers(definition) != false;

	/// <summary>The draw weight of <paramref name="definition"/> here: its own, scaled by the floor's realm schedule.</summary>
	public float WeightOf(RoomDefinition definition) => definition.Weight * (Floor?.WeightOf(definition) ?? 1f);

	/// <summary>
	/// The definitions this floor offers that have not reached their <see cref="RoomDefinition.MaxPerFloor"/>, counting
	/// uses with <paramref name="getUses"/> (no limit without it).
	/// </summary>
	public List<T> Available<T>(IEnumerable<T> definitions, Func<RoomDefinition, int> getUses = null) where T : RoomDefinition =>
		definitions.Where(def => Offers(def) && (def.MaxPerFloor <= 0 || getUses == null || getUses(def) < def.MaxPerFloor)).ToList();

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
		var resolved = options ?? new RoomAssemblyOptions();
		// The look and motifs the pool resolves for the definition apply unless the caller names its own.
		if (resolved.Look == null) resolved = resolved with { Look = LookOf(definition), Contrast = ContrastOf(definition) };
		if (resolved.Motifs == null) resolved = resolved with { Motifs = MotifsOf(definition) };
		var cluster = RoomAssembler.AssembleCluster(definition, seed, resolved, this);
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
		if (options?.MinDoorways is int required)
		{
			definitions = [.. definitions.Where(def => def is not RoomType type || type.MaxDoorways >= required)];
			if (definitions.Length == 0) throw new RoomFitException($"No {slot} supports {required} required doorways.");
		}
		var offered = Available(definitions, getUses);
		if (offered.Count == 0) offered = [.. definitions];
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