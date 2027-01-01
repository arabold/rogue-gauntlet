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

	/// <summary>One placement of a catalog room, with the key its run draw uses.</summary>
	internal sealed record Candidate(RoomDefinition Room, PlacementProfile Placement, string Key);

	/// <summary>Where the floor lies: its realm, number, motifs and descent look.</summary>
	public FloorPlace Place { get; }
	/// <summary>The special room the layout places before its others; null on shop and gatekeeper floors.</summary>
	public RoomDefinition Headline { get; }
	/// <summary>The rare room or den the run put on this floor (<see cref="RunRoomSchedule"/>), beside the headline; null on most.</summary>
	public RoomDefinition RunRoom { get; }
	/// <summary>The ordinary rooms placed on this floor in this run; null when none is, and the floor offers its whole look.</summary>
	public IReadOnlyList<RoomDefinition> Rooms { get; }
	public bool IsScheduled => Rooms != null;

	private RealmFloor(FloorPlace place, RoomDefinition headline, RoomDefinition runRoom, Dictionary<RoomDefinition, float> ordinary)
	{
		Place = place;
		Headline = headline;
		RunRoom = runRoom;
		_ordinary = ordinary;
		Rooms = ordinary?.Keys.ToList();
	}

	/// <summary>
	/// The rooms of <paramref name="catalog"/> placed on the floor at <paramref name="place"/>. Floors that
	/// <paramref name="reserved"/> names (by number) are headlined by their shop or gatekeeper and get no room; the
	/// headline draw reads every floor of the realm. <paramref name="runRoom"/> is the rare room or den the run drew for this floor.
	/// </summary>
	public static RealmFloor Create(FloorPlace place, IReadOnlyList<RoomDefinition> catalog, Func<int, bool> reserved, RoomDefinition runRoom = null)
	{
		var candidates = Placements(catalog).Where(candidate => candidate.Room.SupportsLook(place.Realm.Look)).ToList();
		var ordinary = new Dictionary<RoomDefinition, float>();
		// The rooms this run has come first, then the ones it came closest to having until the floor offers enough kinds.
		foreach (var (room, placement, rarity) in candidates.Where(candidate => candidate.Placement.Role == RoomRole.Ordinary
				&& candidate.Placement.RunChance > 0 && candidate.Placement.Fits(place.Tags, place.Floor, place.Realm.FloorCount))
			.Select(candidate => (candidate.Room, candidate.Placement, Rarity: candidate.Placement.Rarity(place.RunSeed, candidate.Key)))
			.OrderBy(candidate => Math.Max(1f, candidate.Rarity)))
			if ((rarity < 1f || (ordinary.Count > 0 && ordinary.Count < place.Realm.MinimumRoomTypes))
				&& ordinary.GetValueOrDefault(room) < placement.Weight)
				ordinary[room] = placement.Weight;
		var headline = Headlines(place, candidates.Where(candidate => candidate.Placement.Role == RoomRole.Headline).ToList(), reserved).GetValueOrDefault(place.Floor);
		return new RealmFloor(place, headline, runRoom, ordinary.Count > 0 ? ordinary : null);
	}

	/// <summary>Every placement of the catalog, in catalog order, with its room and draw key.</summary>
	internal static IEnumerable<Candidate> Placements(IReadOnlyList<RoomDefinition> catalog) =>
		catalog.Where(room => room != null)
			.SelectMany(room => room.Placements.Select((placement, index) => new Candidate(room, placement, room.PlacementKey(index))))
			.Where(candidate => candidate.Placement != null);

	/// <summary>
	/// The run's headline room for each open floor of the realm: every floor not reserved draws one weighted candidate
	/// placed on it, and a room headlines at most once. The most constrained floors draw first, so a narrow window is not
	/// starved by a wide candidate another floor already took. Each floor draws from its own stream.
	/// </summary>
	private static Dictionary<int, RoomDefinition> Headlines(FloorPlace place, List<Candidate> candidates, Func<int, bool> reserved)
	{
		var realm = place.Realm;
		var headlines = new Dictionary<int, RoomDefinition>();
		if (candidates.Count == 0) return headlines;
		var places = place.Atlas.PlacesOf(realm, place.RunSeed);
		var admitted = Enumerable.Range(1, realm.FloorCount).Where(floor => reserved?.Invoke(floor) != true)
			.ToDictionary(floor => floor, floor => candidates.Where(candidate => candidate.Placement.Admits(places[floor], candidate.Key)).ToList());
		foreach (int floor in admitted.Keys.OrderBy(floor => admitted[floor].Count).ThenBy(floor => floor))
		{
			var eligible = admitted[floor].Where(candidate => !headlines.ContainsValue(candidate.Room)).ToList();
			if (eligible.Count == 0) continue;
			using var rng = GenerationRandom.Create(place.RunSeed, GenerationRandom.RealmContent, $"{realm.Id}:headline:{floor}");
			headlines[floor] = Weighted.Pick(eligible, candidate => candidate.Placement.Weight, rng).Room;
		}
		return headlines;
	}

	/// <summary>
	/// Whether the floor offers <paramref name="definition"/> to its layout: an ordinary room placed here, or a floor plan's
	/// own room, which no placement lists. The headline and the run's room are placed on purpose, never drawn.
	/// </summary>
	public bool Offers(RoomDefinition definition) =>
		!IsScheduled || (definition != Headline && definition != RunRoom && (definition.Placements.Length == 0 || _ordinary.ContainsKey(definition)));

	/// <summary>The placement's weight multiplier for <paramref name="definition"/> on this floor.</summary>
	public float WeightOf(RoomDefinition definition) => _ordinary != null && _ordinary.TryGetValue(definition, out float weight) ? weight : 1f;
}