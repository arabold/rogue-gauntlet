using System.Collections.Generic;
using Godot;

/// <summary>Where a floor's monsters come from: its packs, the odd summoned monster and its special encounters.</summary>
[GlobalClass]
public abstract partial class MobFactory : Resource
{
	public abstract PackedScene CreateEnemy(FloorPlace place, RandomNumberGenerator rng);
	/// <summary>
	/// The floor's ordinary monsters in packs, each spawning together in one room, priced with <paramref name="threat"/>,
	/// the level's profile. <paramref name="sites"/> describes the floor's layout, or is null when none is supplied: no
	/// pools, no known room tags and no lairs. The default spawns single monsters for factories without an authored
	/// budget.
	/// </summary>
	public virtual List<EncounterPack> CreatePacks(FloorPlace place, ThreatProfile threat, RandomNumberGenerator rng, FloorSites sites = null)
	{
		var result = new List<EncounterPack>();
		uint count = 3 + place.Depth % 5 + (uint)rng.RandiRange(0, 2);
		for (int i = 0; i < count; i++)
		{
			var scene = CreateEnemy(place, rng);
			if (scene != null) result.Add(new EncounterPack([scene], false, []));
		}
		return result;
	}
	/// <summary>The floor's special encounters, or null when it has none. Decided before generation places anything.</summary>
	public virtual EncounterPlan PlanEncounters(FloorPlace place) => null;
}

/// <summary>
/// What a floor's layout offers its packs: <see cref="WaterSites"/> pools that each take one water pack
/// (<see cref="MonsterHabitat.Water"/>), the <see cref="LandRoomTags"/> of rooms with usable land sites, or null when
/// unknown, and the <see cref="Lairs"/> that may take a resident, in room order.
/// </summary>
public sealed record FloorSites(int WaterSites, IReadOnlySet<WorldTag> LandRoomTags, IReadOnlyList<Lair> Lairs);

/// <summary>A tagged room with a free anchor, outside secret rooms and the gatekeeper's room, that may take a resident pack.</summary>
public readonly record struct Lair(int RoomId, IReadOnlyList<WorldTag> Tags);