using System.Collections.Generic;
using Godot;

/// <summary>
/// Trap gauntlets: the run's few gauntlet floors (<see cref="GauntletProfile"/>), each building its descent behind its
/// gauntlet.
/// </summary>
public partial class MapGenerator
{
	/// <summary>Layout attempts that build the floor's gauntlet; later ones go without it rather than fail the floor.</summary>
	private const int GauntletAttempts = 6;

	/// <summary>The gauntlet the run schedules on this floor, decided with its plan; null on most floors.</summary>
	public RoomDefinition CurrentGauntlet { get; private set; }

	/// <summary>
	/// Every gauntlet of the run, shallowest first; empty without a profile and when a pinned plan builds every floor. A
	/// gauntlet stands only on an ordinary floor no unique plan takes over (gatekeepers, shops and the labyrinth stand on
	/// their own) whose realm has a plan there with room for it before the descent.
	/// </summary>
	public List<(uint Depth, RoomDefinition Room)> GauntletSchedule()
	{
		if (Atlas?.Gauntlets == null || Profile != null || Rooms == null) return [];
		var unique = UniqueFloorPlan.Schedule(Atlas.UniqueFloorPlans, RunSeed, IsOrdinaryFloor);
		return Atlas.Gauntlets.Schedule(RunSeed, Rooms.Gauntlets, depth =>
			IsOrdinaryFloor(depth) && !unique.ContainsKey(depth) && Atlas.RealmAt(depth) is { } realm && realm.HoldsGauntletOn(Atlas.FloorOf(depth))
				? realm.Look : null);
	}

	/// <summary>
	/// What this attempt's descent builds from: the plan's own goal, or the approach through the floor's gauntlet while
	/// attempts for it remain; null for an ordinary exit.
	/// </summary>
	private RoomDefinition AttemptGoal() =>
		CurrentProfile.GoalOverride ?? (CurrentGauntlet != null && GenerationAttempt < GauntletAttempts ? Atlas.Gauntlets.Approach : null);
}