using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// One floor's draw of the rooms placed on it (<see cref="RoomDefinition.Placements"/>): its headline room and the
/// ordinary rooms on offer, for the floor's <see cref="FloorPlace"/> (its number, motifs and descent look). Drawn from the
/// run seed alone, so every floor and every layout attempt of a run agree on it. A floor no ordinary placement reaches,
/// such as a realm nothing is placed in or a run whose chances left it bare, offers every room of its look.
/// </summary>
public sealed class RealmFloor
{
	private readonly Dictionary<RoomDefinition, float> _ordinary;
	private readonly WorldTag _realm;

	/// <summary>One placement of a catalog room, with the key its run draw uses.</summary>
	private sealed record Candidate(RoomDefinition Room, PlacementProfile Placement, string Key);

	public Realm Realm { get; }
	/// <summary>The floor within the realm, from 1.</summary>
	public int Number { get; }
	/// <summary>The motifs this floor carries in this run.</summary>
	public IReadOnlySet<WorldTag> Motifs { get; }
	/// <summary>The special room the layout places before its others; null on shop and gatekeeper floors.</summary>
	public RoomDefinition Headline { get; }
	/// <summary>The ordinary rooms placed on this floor in this run; null when none is, and the floor offers its whole look.</summary>
	public IReadOnlyList<RoomDefinition> Rooms { get; }
	public bool IsScheduled => Rooms != null;
	/// <summary>
	/// The look this floor's descent room is built in when it differs from the realm's: on a realm's last floor, the look
	/// of the realm below, so the stairs open into the next realm and both ends of them match. Null otherwise.
	/// </summary>
	public WorldTag DescentLook { get; }
	/// <summary>The motifs the descent room carries with <see cref="DescentLook"/> (<see cref="FloorPlace.DescentMotifs"/>).</summary>
	public IReadOnlySet<WorldTag> DescentMotifs { get; }

	private RealmFloor(FloorPlace place, RoomDefinition headline, Dictionary<RoomDefinition, float> ordinary)
	{
		Realm = place.Realm;
		_realm = place.Realm.Tag;
		Number = place.Floor;
		Motifs = place.Motifs;
		DescentLook = place.DescentLook;
		DescentMotifs = place.DescentMotifs;
		Headline = headline;
		_ordinary = ordinary;
		Rooms = ordinary?.Keys.ToList();
	}

	/// <summary>
	/// The rooms of <paramref name="catalog"/> placed on the floor at <paramref name="place"/>. Floors that
	/// <paramref name="reserved"/> names (by number) are headlined by their shop or gatekeeper and get no room; the
	/// headline draw reads every floor of the realm through <paramref name="atlas"/>.
	/// </summary>
	public static RealmFloor Create(WorldAtlas atlas, FloorPlace place, IReadOnlyList<RoomDefinition> catalog, Func<int, bool> reserved)
	{
		var ordinary = new Dictionary<RoomDefinition, float>();
		foreach (var (room, placement, key) in Placements(catalog).Where(candidate => !candidate.Placement.Headline))
			if (placement.Admits(place, key)) ordinary[room] = Math.Max(ordinary.GetValueOrDefault(room), placement.Weight);
		var headline = Headlines(atlas, place, catalog, reserved).GetValueOrDefault(place.Floor);
		return new RealmFloor(place, headline, ordinary.Count > 0 ? ordinary : null);
	}

	/// <summary>Every placement of the catalog, in catalog order, with its room and draw key.</summary>
	private static IEnumerable<Candidate> Placements(IReadOnlyList<RoomDefinition> catalog) =>
		catalog.Where(room => room != null)
			.SelectMany(room => room.Placements.Select((placement, index) => new Candidate(room, placement, room.PlacementKey(index))))
			.Where(candidate => candidate.Placement != null);

	/// <summary>
	/// The run's headline room for each open floor of the realm: every floor not reserved draws one weighted candidate
	/// placed on it, and a room headlines at most once. The most constrained floors draw first, so a narrow window is not
	/// starved by a wide candidate another floor already took. Each floor draws from its own stream.
	/// </summary>
	private static Dictionary<int, RoomDefinition> Headlines(WorldAtlas atlas, FloorPlace place, IReadOnlyList<RoomDefinition> catalog,
		Func<int, bool> reserved)
	{
		var realm = place.Realm;
		var candidates = Placements(catalog).Where(candidate => candidate.Placement.Headline).ToList();
		var headlines = new Dictionary<int, RoomDefinition>();
		if (candidates.Count == 0) return headlines;
		var places = Enumerable.Range(1, realm.FloorCount).ToDictionary(floor => floor,
			floor => floor == place.Floor ? place : atlas.Place(atlas.DepthOf(realm, floor), place.RunSeed));
		var floors = places.Keys.Where(floor => reserved?.Invoke(floor) != true)
			.OrderBy(floor => candidates.Count(candidate => candidate.Placement.Admits(places[floor], candidate.Key))).ThenBy(floor => floor);
		foreach (int floor in floors)
		{
			var eligible = candidates.Where(candidate => candidate.Placement.Admits(places[floor], candidate.Key) && !headlines.ContainsValue(candidate.Room)).ToList();
			if (eligible.Count == 0) continue;
			using var rng = GenerationRandom.Create(place.RunSeed, GenerationRandom.RealmContent, $"{realm.Id}:headline:{floor}");
			headlines[floor] = Weighted.Pick(eligible, candidate => candidate.Placement.Weight, rng).Room;
		}
		return headlines;
	}

	/// <summary>
	/// Whether the floor offers <paramref name="definition"/> to its layout: an ordinary room placed here, or a room no
	/// placement puts in this realm (a floor plan's own room). The headline is placed on purpose, never drawn.
	/// </summary>
	public bool Offers(RoomDefinition definition)
	{
		if (!IsScheduled) return true;
		if (definition == Headline) return false;
		return _ordinary.ContainsKey(definition) || !definition.Placements.Any(placement => placement != null && PlacesIn(placement));
	}

	/// <summary>Whether <paramref name="placement"/> can put its room in this floor's realm: it requires no realm, or this one.</summary>
	private bool PlacesIn(PlacementProfile placement)
	{
		var realms = placement.Requires.Where(tag => tag?.Kind == WorldTagKind.Realm).ToArray();
		return realms.Length == 0 || realms.Contains(_realm);
	}

	/// <summary>The placement's weight multiplier for <paramref name="definition"/> on this floor.</summary>
	public float WeightOf(RoomDefinition definition) => _ordinary != null && _ordinary.TryGetValue(definition, out float weight) ? weight : 1f;
}