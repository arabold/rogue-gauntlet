using System;
using System.Collections.Generic;

/// <summary>
/// What a run's loot knows about its hero: the equipment the class started with, which no loot or shop of the run repeats,
/// and the gear it favors, which both turn up more often. <see cref="None"/> for a run without a class.
/// </summary>
/// <param name="StartingGear">Definition paths of the starting equipment.</param>
public sealed record HeroKit(IReadOnlySet<string> StartingGear, GearFamily FavoredGear = GearFamily.None)
{
	public static readonly HeroKit None = new(new HashSet<string>(StringComparer.Ordinal));
}
