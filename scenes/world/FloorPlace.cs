using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Where one floor of a run lies in the world (<see cref="WorldAtlas.Place"/>): its depth, its realm's position in the
/// descent, its floor within the realm, its look and the motifs it carries in this run. Every system that asks where a
/// floor lies reads it here instead of working it out from depths of its own.
/// </summary>
public sealed class FloorPlace
{
	public uint Depth { get; }
	/// <summary>The realm's position in the descent, from 1: equipment of this tier enters here.</summary>
	public int Tier { get; }
	/// <summary>The floor within the realm, from 1.</summary>
	public int Floor { get; }
	public Realm Realm { get; }
	public WorldTag Look => Realm.Look;
	/// <summary>The motifs this floor carries in this run.</summary>
	public IReadOnlySet<WorldTag> Motifs { get; }
	/// <summary>Every tag the floor carries: its realm, its look and its motifs. Placements ask for these.</summary>
	public IReadOnlySet<WorldTag> Tags { get; }
	/// <summary>
	/// The look this floor's descent room is built in when it differs from the realm's: on a realm's last floor, the look
	/// of the realm below, so the stairs open into the next realm and both ends of them match. Null otherwise.
	/// </summary>
	public WorldTag DescentLook { get; }
	public ulong RunSeed { get; }

	internal FloorPlace(uint depth, int tier, int floor, Realm realm, IReadOnlySet<WorldTag> motifs, WorldTag descentLook, ulong runSeed)
	{
		Depth = depth;
		Tier = tier;
		Floor = floor;
		Realm = realm;
		Motifs = motifs;
		Tags = new HashSet<WorldTag>(motifs.Append(realm.Look).Append(realm.Tag).Where(tag => tag != null));
		DescentLook = descentLook;
		RunSeed = runSeed;
	}
}