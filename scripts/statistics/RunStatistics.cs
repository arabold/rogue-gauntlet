using System.Collections.Generic;
using System.Linq;

/// <summary>
/// What a run records about itself, one bucket per depth, so returning to a floor adds to it. It belongs to the
/// <see cref="RunState"/> and is saved with it, also in a fallen run's record. Only <see cref="RunStatisticsObserver"/>
/// writes it, but for the debug tools' own mark. It keeps counts, totals and maxima; whoever shows it works out averages and
/// shares, which then stay right when floors are combined.
/// </summary>
public sealed class RunStatistics
{
	public Dictionary<uint, FloorStatistics> Floors { get; set; } = [];
	/// <summary>
	/// The names of the monsters the hero traded blows with, by <see cref="MonsterDefinition.Id"/>, noted while they stand
	/// there: finding one later loads its whole definition, loot included. A summoned variant has its monster's name.
	/// </summary>
	public Dictionary<string, string> MonsterNames { get; set; } = [];
	/// <summary>The floor where the hero fell into the danger they are still in, which counts it as survived until they die of it; 0 when safe.</summary>
	public uint DangerDepth { get; set; }
	/// <summary>Items the hero dropped or was robbed of, by <see cref="Item.InstanceId"/>: taking one back acquires nothing.</summary>
	public HashSet<string> LostItemIds { get; set; } = [];
	/// <summary>How the hero died; null while they live.</summary>
	public DeathReport Death { get; set; }
	/// <summary>Whether a debug tool changed the run, which makes its numbers worthless as evidence.</summary>
	public bool DebugChanged { get; set; }

	/// <summary>The bucket of <paramref name="depth"/>, created on its first visit.</summary>
	public FloorStatistics Floor(uint depth)
	{
		if (!Floors.TryGetValue(depth, out var floor)) Floors[depth] = floor = new FloorStatistics();
		return floor;
	}

	/// <summary>The whole run as one record, floors in order of depth.</summary>
	public FloorStatistics Total()
	{
		var total = new FloorStatistics();
		foreach (var (_, floor) in Floors.OrderBy(pair => pair.Key)) total.Add(floor);
		return total;
	}

	/// <summary>The run's play time: unpaused, without loading.</summary>
	public double TotalSeconds() => Floors.Values.Sum(floor => floor.Seconds);
}
