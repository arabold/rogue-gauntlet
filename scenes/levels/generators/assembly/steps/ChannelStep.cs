using System.Linq;
using Godot;

/// <summary>
/// Furnishing that stands fountains in a room and lets the channels they feed into its floor. Channels are walked across
/// and never block, so they need no clearance; put these steps before loose furniture, which then stands clear of them.
/// </summary>
[Tool, GlobalClass]
public abstract partial class ChannelStep : FurnishingStep
{
	[Export] public FloorChannel Channel { get; set; }

	public override string[] Validate() =>
		[.. base.Validate(), .. Channel == null ? [$"Step {Id}: assign the channel."] : Channel.Validate().Select(error => $"Step {Id}: {error}")];

	/// <summary>Whether the room's floor can hold the channel at all: its tiles must come from the same library, and no other
	/// liquid may run there yet.</summary>
	protected bool Suits(RoomBlueprint room) =>
		(room.Channel == null || room.Channel == Channel) && room.Floor.Library?.ResourcePath == Channel.Library.ResourcePath;

	/// <summary>Whether a channel may run through a tile: open floor with no furniture on its middle strips.</summary>
	protected static bool IsOpen(RoomBlueprint room, Vector2I tile)
	{
		if (!room.IsFloor(tile)) return false;
		var area = RoomFootprint.TileArea(RoomFootprint.TileCenter(tile));
		float side = Room.TileSize / 2f - FloorChannel.HalfWidth;
		return !room.HasFurniture(area.GrowIndividual(-side, 0, -side, 0), prop => prop.FeedsChannel)
			&& !room.HasFurniture(area.GrowIndividual(0, -side, 0, -side), prop => prop.FeedsChannel);
	}

	/// <summary>Stands a wall fountain at the middle of the tile <paramref name="index"/> along a run and opens that tile's
	/// channel toward it.</summary>
	protected bool TryFeed(RoomBlueprint room, Placeable choice, PlacementPlan plan, WallRun run, int index)
	{
		if (plan.IsEmpty || !IsOpen(room, run.TileAt(index))) return false;
		if (!TryPlaceAgainstWall(room, choice, plan, run, run.TileCenterAlong(index) - room.WidthAlong(plan, run) / 2)) return false;
		room.OpenChannel(Channel, run.TileAt(index), run.Outward);
		return true;
	}

	/// <summary>Joins two neighbouring tiles by a channel.</summary>
	protected void Link(RoomBlueprint room, Vector2I from, Vector2I to)
	{
		room.OpenChannel(Channel, from, to - from);
		room.OpenChannel(Channel, to, from - to);
	}
}