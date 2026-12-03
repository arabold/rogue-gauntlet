using System.Linq;
using Godot;

/// <summary>
/// Monster navigation data: the floor's clearance grids, built from the same tiles and collision outlines as floor
/// reachability once every solid is placed, with each door's shut leaf recorded as a gate instead of a solid. Walkers
/// get the ground grid. The air grid lets flyers cross pits, water and low solids. The phasing grid lets ghosts cross
/// walls between walkable tiles.
/// </summary>
public partial class MapGenerator
{
	/// <summary>
	/// Builds and freezes the grids after loot so chests and fountains count as solids. Secret disguises are part of
	/// their live door gates, so a discovery opens navigation without rebuilding the static floor.
	/// </summary>
	private void BuildNavigation()
	{
		const uint walking = CollisionOutlines.WalkingTerrainLayer;
		var toLocal = GlobalTransform.AffineInverse();
		// Gate i is door i on every grid: FloorNavigation reads the same list to refresh the gates.
		var gates = LiveNodes<Door>().ToArray();
		var gateOutlines = gates.Select(door => door.NavigationFootprint(toLocal * door.GlobalTransform));
		var barriers = CollisionOutlines.FromStaticBodies(FloorContent, toLocal * FloorContent.GlobalTransform, walking);
		var (ground, air, phasing) = ClearanceGrid.BuildFromMap(
			Map, Map.WorldBounds, (x, z) => Map.TileToWorld(x, z),
			SolidOutlines(CollisionOutlines.BlockingLayers & ~walking), barriers, gateOutlines);
		Floor.SetNavigation(ground, air, phasing, gates);
	}
}
