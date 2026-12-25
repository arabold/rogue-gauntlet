using System.Collections.Generic;
using Godot;

/// <summary>
/// Runtime footprint of a placed room in master map tile coordinates. Built
/// during generation so systems can answer "which room owns this tile?" and
/// reveal a room's exact shape (including non-rectangular rooms) plus the
/// corridors leaving it.
/// </summary>
public class RoomRegion
{
	public int Id { get; }
	public string TypeId { get; init; } = "";
	/// <summary>The room tags of its type (<see cref="RoomDefinition.Tags"/>).</summary>
	public IReadOnlyList<WorldTag> Tags { get; init; } = [];

	/// <summary>All tiles that reveal with the room: floor, connectors and chasm pits. Unlike <see cref="GeneratedFloor.RoomIdAt(Vector2I)"/>,
	/// they count its doorways.</summary>
	public List<Vector2I> Tiles { get; } = new();

	/// <summary>Connector tiles where corridors leave the room.</summary>
	public List<Vector2I> ConnectorTiles { get; } = new();

	/// <summary>The doors in the room's doorways, and the one of its way out (<see cref="Room.WayOut"/>), if it has either.</summary>
	public List<Door> Doors { get; } = [];
	public Door WayOut { get; set; }

	/// <summary>Pit tiles that hold water, where water monsters lurk.</summary>
	public HashSet<Vector2I> WaterTiles { get; } = [];

	/// <summary>Logical floor role copied from a <see cref="RoomGroupMember"/> or layout slot (e.g., "entrance", "boss", "exit").</summary>
	public string SlotId { get; set; } = "";

	/// <summary>When true, layout and lock passes treat this room as a required progression choke point.</summary>
	public bool MustTraverse { get; set; } = false;

	/// <summary>When true, excludes this region's doors from random floor lock/secret assignment.</summary>
	public bool ReserveAccess { get; set; } = false;

	/// <summary>Placed cluster index connecting all members of one <see cref="RoomCluster"/>; -1 if unassigned.</summary>
	public int ClusterId { get; set; } = -1;

	public RoomRegion(int id)
	{
		Id = id;
	}
}