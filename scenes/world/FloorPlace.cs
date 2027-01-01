using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Where one floor of a run lies in the world (<see cref="WorldAtlas.Place"/>): its depth, its realm and floor within it,
/// and the motifs it carries in this run. Every system that asks where a
/// floor lies reads it here instead of working it out from depths of its own.
/// </summary>
public sealed class FloorPlace
{
	/// <summary>The world the floor lies in, which places content relative to other realms' floors.</summary>
	public WorldAtlas Atlas { get; }
	public uint Depth { get; }
	/// <summary>The floor within the realm, from 1.</summary>
	public int Floor { get; }
	public Realm Realm { get; }
	/// <summary>The motifs this floor carries in this run.</summary>
	public IReadOnlySet<WorldTag> Motifs { get; }
	/// <summary>Every tag the floor carries: its realm, its look and its motifs. Placements ask for these.</summary>
	public IReadOnlySet<WorldTag> Tags { get; }
	/// <summary>The realm the stairs up lead to when that is another one, on a realm's first floor; null otherwise.</summary>
	public Realm Above => Floor == 1 ? Atlas.Neighbour(Realm, -1) : null;
	/// <summary>The realm the stairs down lead to when that is another one, on a realm's last floor; null otherwise.</summary>
	public Realm Below => Depth == Atlas.LastDepthOf(Realm) ? Atlas.Neighbour(Realm, 1) : null;
	public ulong RunSeed { get; }
	/// <summary>
	/// Definition paths of the equipment this run's hero started with (<see cref="RunState.StartingGear"/>), which no loot
	/// or shelf on the floor holds; empty for a run without a class.
	/// </summary>
	public IReadOnlySet<string> StartingGear { get; }

	private readonly Dictionary<object, object> _derived = [];

	/// <summary>Whether <paramref name="item"/> is one of the hero's own starting pieces, which loot skips.</summary>
	public bool IsStartingGear(Item item) => !string.IsNullOrEmpty(item?.ResourcePath) && StartingGear.Contains(item.ResourcePath);

	/// <summary>
	/// What <paramref name="build"/> derives for <paramref name="key"/> from this place alone (a pool's gear deal), built
	/// once: a floor reads its place for every roll, and the place never changes.
	/// </summary>
	internal T Derived<T>(object key, Func<T> build) where T : class
	{
		if (_derived.TryGetValue(key, out object value)) return (T)value;
		T built = build();
		_derived[key] = built;
		return built;
	}

	/// <summary>This place with <paramref name="motif"/> among its motifs: the sign of a room the run put on the floor
	/// (<see cref="RoomDefinition.FloorMotif"/>).</summary>
	internal FloorPlace Carrying(WorldTag motif) =>
		new(Atlas, Depth, Floor, Realm, new HashSet<WorldTag>(Motifs) { motif }, RunSeed, StartingGear);

	internal FloorPlace(WorldAtlas atlas, uint depth, int floor, Realm realm, IReadOnlySet<WorldTag> motifs,
		ulong runSeed, IReadOnlySet<string> startingGear = null)
	{
		StartingGear = startingGear ?? new HashSet<string>();
		Atlas = atlas;
		Depth = depth;
		Floor = floor;
		Realm = realm;
		Motifs = motifs;
		Tags = new HashSet<WorldTag>(motifs.Append(realm.Look).Append(realm.Tag).Where(tag => tag != null));
		RunSeed = runSeed;
	}
}