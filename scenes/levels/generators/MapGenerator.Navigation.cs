using System.Linq;
using Godot;

/// <summary>
/// Monster navigation data: the floor's clearance grids, built from the same tiles and collision outlines as floor
/// reachability once every solid is placed, with each door's shut leaf recorded as a gate instead of a solid. Walkers
/// get the ground grid; flyers get an air grid where pits and water are open and solids no taller than
/// <see cref="ClearanceGrid.AirClearanceHeight"/> do not block.
/// </summary>
public partial class MapGenerator
{
	/// <summary>
	/// Builds and freezes both grids via <see cref="ClearanceGrid.BuildFromMap"/>; runs after loot so chests and
	/// fountains count as solids. Void, walls, doors and tall solids are added once for both grids.
	/// </summary>
	private void BuildNavigation()
	{
		const uint walking = CollisionOutlines.WalkingTerrainLayer;
		var toLocal = GlobalTransform.AffineInverse();
		// Gate i is door i in both grids: FloorNavigation reads the same list to open and close the gates.
		var gates = LiveNodes<Door>().ToArray();
		var gateOutlines = gates.Select(door =>
			door.Collision?.Shape != null ? door.LeafOutline(open: false, toLocal * door.GlobalTransform).Polygon : []);
		var barriers = CollisionOutlines.FromStaticBodies(FloorContent, toLocal * FloorContent.GlobalTransform, walking);
		var (ground, air) = ClearanceGrid.BuildFromMap(
			Map, Map.WorldBounds, (x, z) => Map.TileToWorld(x, z),
			SolidOutlines(CollisionOutlines.BlockingLayers & ~walking), barriers, gateOutlines);
		Floor.SetNavigation(ground, air, gates);
	}
}
