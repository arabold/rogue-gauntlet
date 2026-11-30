using System.Collections.Generic;
using Godot;

[GlobalClass]
public abstract partial class MobFactory : Resource
{
	public abstract PackedScene CreateEnemy(uint dungeonDepth, RandomNumberGenerator rng);
	/// <summary>
	/// The floor's ordinary monsters in packs, each spawning together in one room, priced with <paramref name="threat"/>,
	/// the level's profile. At most <paramref name="waterSites"/> packs live in water (<see cref="MonsterHabitat.Water"/>),
	/// one per free pool spot the floor has. <paramref name="landRoomTypes"/> contains the types with usable land sites,
	/// or null when no layout is supplied. The default spawns single monsters for factories without an authored budget.
	/// </summary>
	public virtual List<EncounterPack> CreatePacks(uint depth, ThreatProfile threat, RandomNumberGenerator rng,
		int waterSites = 0, IReadOnlySet<string> landRoomTypes = null)
	{
		var result = new List<EncounterPack>();
		uint count = 3 + depth % 5 + (uint)rng.RandiRange(0, 2);
		for (int i = 0; i < count; i++)
		{
			var scene = CreateEnemy(depth, rng);
			if (scene != null) result.Add(new EncounterPack([scene], false, []));
		}
		return result;
	}
	/// <summary>The floor's special encounters, or null when it has none. Decided before generation places anything.</summary>
	public virtual EncounterPlan PlanEncounters(uint depth) => null;
}