using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// One floor's view of its realm's schedule (<see cref="Realm.Rooms"/>): its headline room and the ordinary rooms on
/// offer, for the floor's <see cref="FloorPlace"/> (its number, motifs and descent look). Drawn from the run seed alone,
/// so every floor and every layout attempt of a run agree on it. A realm without a room schedule offers every room of
/// its look and has no headlines.
/// </summary>
public sealed class RealmFloor
{
	private readonly Dictionary<RoomDefinition, float> _ordinary;
	private readonly HashSet<RoomDefinition> _scheduled;

	public Realm Realm { get; }
	/// <summary>The floor within the realm, from 1.</summary>
	public int Number { get; }
	/// <summary>The motifs this floor carries in this run.</summary>
	public IReadOnlySet<WorldTag> Motifs { get; }
	/// <summary>The special room the layout places before its others; null on shop and gatekeeper floors.</summary>
	public RoomDefinition Headline { get; }
	/// <summary>The ordinary rooms the schedule offers on this floor; null when the realm schedules none.</summary>
	public IReadOnlyList<RoomDefinition> Rooms { get; }
	public bool IsScheduled => Rooms != null;
	/// <summary>
	/// The look this floor's descent room is built in when it differs from the realm's: on a realm's last depth, the
	/// look of the realm below, so the stairs open into the next realm and both ends of them match. Null otherwise.
	/// </summary>
	public WorldTag DescentLook { get; }

	private RealmFloor(FloorPlace place, RoomDefinition headline, Dictionary<RoomDefinition, float> ordinary, HashSet<RoomDefinition> scheduled)
	{
		Realm = place.Realm;
		Number = place.Floor;
		Motifs = place.Motifs;
		DescentLook = place.DescentLook;
		Headline = headline;
		_ordinary = ordinary;
		_scheduled = scheduled;
		Rooms = ordinary?.Keys.ToList();
	}

	/// <summary>
	/// The schedule of the floor at <paramref name="place"/>. Floors that <paramref name="reserved"/> names (by number) are
	/// headlined by their shop or gatekeeper and get no room.
	/// </summary>
	public static RealmFloor Create(FloorPlace place, Func<int, bool> reserved)
	{
		var realm = place.Realm;
		var entries = realm.Rooms.Where(entry => entry?.Room != null).ToArray();
		if (entries.Length == 0) return new RealmFloor(place, null, null, null);
		var ordinary = new Dictionary<RoomDefinition, float>();
		foreach (var entry in entries.Where(entry => !entry.Headline && entry.Suits(place.Floor, place.Motifs)))
			ordinary.TryAdd(entry.Room, entry.Weight);
		var headline = Headlines(realm, entries, realm.MotifsByFloor(place.RunSeed), place.RunSeed, reserved).GetValueOrDefault(place.Floor);
		return new RealmFloor(place, headline, ordinary, entries.Select(entry => entry.Room).ToHashSet());
	}

	/// <summary>
	/// The run's headline room for each open floor: every floor not reserved draws one weighted candidate whose window
	/// spans it and whose motif the floor carries, and a candidate headlines at most once. The most constrained floors
	/// draw first, so a narrow window is not starved by a wide candidate another floor already took. Each floor draws
	/// from its own stream.
	/// </summary>
	private static Dictionary<int, RoomDefinition> Headlines(Realm realm, RealmRoom[] entries, HashSet<WorldTag>[] motifs,
		ulong runSeed, Func<int, bool> reserved)
	{
		var candidates = entries.Where(entry => entry.Headline).ToList();
		var floors = Enumerable.Range(1, realm.FloorCount).Where(floor => reserved?.Invoke(floor) != true)
			.OrderBy(floor => candidates.Count(entry => entry.Suits(floor, motifs[floor]))).ThenBy(floor => floor);
		var headlines = new Dictionary<int, RoomDefinition>();
		foreach (int floor in floors)
		{
			var eligible = candidates.Where(entry => entry.Suits(floor, motifs[floor]) && !headlines.ContainsValue(entry.Room)).ToList();
			if (eligible.Count == 0) continue;
			using var rng = GenerationRandom.Create(runSeed, GenerationRandom.RealmContent, $"{realm.Id}:headline:{floor}");
			headlines[floor] = Weighted.Pick(eligible, entry => entry.Weight, rng).Room;
		}
		return headlines;
	}

	/// <summary>
	/// Whether the floor offers <paramref name="definition"/> to its layout: an ordinary room of this floor, or a room the
	/// realm does not schedule (a floor plan's own room). The headline is placed on purpose, never drawn.
	/// </summary>
	public bool Offers(RoomDefinition definition)
	{
		if (!IsScheduled) return true;
		if (definition == Headline) return false;
		return !_scheduled.Contains(definition) || _ordinary.ContainsKey(definition);
	}

	/// <summary>The realm's weight multiplier for <paramref name="definition"/> on this floor.</summary>
	public float WeightOf(RoomDefinition definition) => _ordinary != null && _ordinary.TryGetValue(definition, out float weight) ? weight : 1f;
}