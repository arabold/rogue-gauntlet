using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Assembles every room or room-group from weighted <see cref="RoomDefinition"/>s: entrances, exits and trap gauntlets
/// from their own pools, every other slot from <see cref="Rooms"/>. Each definition gets its own seed from the
/// layout stream. The authored pool is the catalog of every realm's definitions; <see cref="ForRealm"/> narrows it to
/// one theme and <see cref="ForFloor"/> to the rooms one floor's realm schedule offers.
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

	/// <summary>The realm theme this view assembles for; null on the authored pool.</summary>
	public string RealmId { get; private init; }
	/// <summary>The floor whose realm schedule this view follows; null on views that offer every definition.</summary>
	public RealmFloor Floor { get; private init; }

	/// <summary>Every definition the pool assembles: ordinary rooms, then entrances, exits and gauntlets.</summary>
	public RoomDefinition[] AllDefinitions => [.. Rooms, .. Entrances, .. Exits, .. Gauntlets];

	public RoomPool ForRealm(string realm) => new()
	{
		RealmId = realm, Entrances = In(Entrances, realm), Exits = In(Exits, realm), Rooms = In(Rooms, realm),
		Gauntlets = In(Gauntlets, realm),
	};

	private static RoomDefinition[] In(RoomDefinition[] definitions, string realm) =>
		definitions.Where(def => def == null || def.SupportsRealm(realm)).ToArray();

	/// <summary>
	/// This view for one floor: the ordinary rooms its realm schedules there (all of this view's when the realm schedules
	/// none), the floor's say over which rooms a layout or room group may draw (<see cref="RealmFloor.Offers"/>), the
	/// one <paramref name="gauntlet"/> the run schedules there (none without), and on a floor that descends into another
	/// look (<see cref="RealmFloor.DescentTheme"/>) only the exits built in it. Throws when no exit is: a descent never
	/// quietly keeps the floor's own look.
	/// </summary>
	public RoomPool ForFloor(RealmFloor floor, RoomDefinition gauntlet = null)
	{
		string descent = floor?.DescentTheme;
		var exits = descent == null ? Exits : Exits.Where(def => def == null || def.SupportsRealm(descent)).ToArray();
		if (descent != null && Exits.Any(def => def != null) && !exits.Any(def => def != null))
			throw new InvalidOperationException($"Room pool: no exit room is built in the '{descent}' theme, which realm {floor.Realm.Id}'s last floor descends into.");
		return new()
		{
			RealmId = RealmId, Floor = floor, Entrances = Entrances, Exits = exits,
			Rooms = floor?.IsScheduled == true ? [.. floor.Rooms] : Rooms,
			Gauntlets = gauntlet == null ? [] : [gauntlet],
		};
	}

	/// <summary>
	/// The theme <paramref name="definition"/> is built in on this view: an exit on a floor that descends into another
	/// look takes that look, anything else this view's theme (null on the authored pool, which takes every style).
	/// Layouts never name it, so every room of a floor builds in the look its pool resolves.
	/// </summary>
	public string ThemeOf(RoomDefinition definition) =>
		Floor?.DescentTheme is { } descent && Exits.Contains(definition) ? descent : RealmId;

	/// <summary>This view's theme when <paramref name="definition"/> is built in another look, so it prefers the styles
	/// this floor does not use (<see cref="RoomAssemblyOptions.Contrast"/>); null when it builds in the floor's own.</summary>
	public string ContrastOf(RoomDefinition definition) => ThemeOf(definition) != RealmId ? RealmId : null;

	/// <summary>Whether this view offers <paramref name="definition"/>: it suits the theme it is built in and its floor offers it.</summary>
	public bool Offers(RoomDefinition definition) =>
		definition != null && definition.SupportsRealm(ThemeOf(definition)) && Floor?.Offers(definition) != false;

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

	/// <summary>Assembles an explicit <paramref name="definition"/> in this pool's realm context.</summary>
	public RoomCluster CreateFrom(RoomDefinition definition, RandomNumberGenerator rng, RoomAssemblyOptions options = null)
	{
		ArgumentNullException.ThrowIfNull(definition);
		ulong seed = ((ulong)rng.Randi() << 32) | rng.Randi();
		var resolved = options ?? new RoomAssemblyOptions();
		// The theme the pool resolves for the definition and its floor's motifs apply unless the caller names its own.
		if (resolved.Realm == null) resolved = resolved with { Realm = ThemeOf(definition), Contrast = ContrastOf(definition) };
		if (resolved.Motifs == null && Floor != null) resolved = resolved with { Motifs = Floor.Motifs };
		return RoomAssembler.AssembleCluster(definition, seed, resolved, this);
	}

	/// <summary>A selected definition must succeed: substituting another room would hide broken authoring.</summary>
	private RoomCluster Assemble(
		RoomDefinition[] definitions,
		string slot,
		RandomNumberGenerator rng,
		Func<RoomDefinition, int> getUses = null,
		RoomAssemblyOptions options = null)
	{
		if (definitions.Length == 0 || definitions.Any(def => def == null))
			throw new InvalidOperationException($"Room pool: assign every {slot} entry{(RealmId == null ? "" : $" for realm '{RealmId}'")}.");
		// Per-floor limits narrow the choice; a slot never goes unfilled because of them.
		var offered = Available(definitions, getUses);
		if (offered.Count == 0) offered = [.. definitions];
		var definition = getUses == null
			? Weighted.Pick(offered, WeightOf, rng)
			: Weighted.PickBalanced(offered, WeightOf, getUses, rng);
		return CreateFrom(definition, rng, options);
	}
}
