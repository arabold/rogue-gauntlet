using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Inputs provided to a <see cref="RoomLayoutStrategy"/> for a single floor generation attempt. <see cref="Goal"/> is
/// what the descent builds from instead of a plain exit: the plan's own goal or the approach through the floor's trap
/// gauntlet; null for a plain exit. <see cref="Special"/> are the rooms the floor owes, in the order layouts place them.
/// </summary>
public sealed record FloorBuildContext(
	RoomPool Pool,
	FloorProfile Profile,
	EncounterPlan Encounter,
	uint MaxRooms,
	RandomNumberGenerator Rng,
	SpecialRoom[] Special = null,
	RoomDefinition Goal = null)
{
	/// <summary>The first room the floor still owes (<see cref="SpecialRoom.Take"/>); null once none is, and ordinary rooms follow.</summary>
	public RoomDefinition TakeSpecial(IReadOnlyDictionary<RoomDefinition, int> uses) =>
		Special?.Select(room => room.Take(uses)).FirstOrDefault(room => room != null);
}

/// <summary>
/// A room the floor owes for one layout attempt, its headline (<see cref="RealmFloor.Headline"/>) or its run's room
/// (<see cref="RealmFloor.RunRoom"/>): layouts draw it before their other rooms, a few times at most, until it is placed. One
/// that never fits leaves the floor without it rather than failing the floor.
/// </summary>
public sealed class SpecialRoom(RoomDefinition definition, bool nearArrival = false)
{
	/// <summary>How often an attempt tries the room before its other rooms take over.</summary>
	public const int Tries = 4;
	private int _tries;

	public RoomDefinition Definition { get; } = definition;

	/// <summary>Whether layouts that spread their rooms far apart place it close to the entrance, as for a shop that greets the hero.</summary>
	public bool NearArrival { get; } = nearArrival;

	/// <summary>
	/// The room while it is unplaced (not yet recorded in <paramref name="uses"/>) and has tries left; each call
	/// spends a try.
	/// </summary>
	public RoomDefinition Take(IReadOnlyDictionary<RoomDefinition, int> uses)
	{
		if (uses.GetValueOrDefault(Definition) > 0 || _tries >= Tries) return null;
		_tries++;
		return Definition;
	}
}

/// <summary>
/// One corridor a strict layout requires, between the doorway exit tiles the layout paired: the empty tiles just
/// outside one doorway of each cluster. Both exits may be the same tile when two doorways face across a one-tile gap.
/// </summary>
public readonly record struct ApprovedEdge(int FromClusterId, int ToClusterId, Vector2I FromExit, Vector2I ToExit);

/// <summary>
/// Placed clusters, optional strict route constraints (<see cref="ApprovedEdges"/>), and protected internal
/// cluster bridge tiles produced by <see cref="RoomLayoutStrategy.GenerateLayout"/>.
/// </summary>
public sealed class FloorPlan
{
	public List<(RoomCluster Cluster, Vector2I Position)> Placements { get; } = [];
	/// <summary>
	/// The only corridors a strict topological layout allows (empty for unconstrained layouts). Routing honors each edge's
	/// paired exits, so no corridor can end on a doorway planned for another edge and skip the room between them.
	/// </summary>
	public List<ApprovedEdge> ApprovedEdges { get; } = [];
	/// <summary>Internal bridge corridor tiles owned by placed clusters that later corridor passes must not overwrite or breach.</summary>
	public HashSet<Vector2I> ProtectedCorridors { get; } = [];

	/// <summary>Frees any still-owned clusters if generation aborts before <see cref="MapGenerator"/> detaches them.</summary>
	public void FreeUnplaced()
	{
		foreach (var (cluster, _) in Placements)
		{
			cluster?.Free();
		}
	}
}
