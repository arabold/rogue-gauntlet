using System;
using System.Collections.Generic;
using Godot;
using static WallFootprints;

/// <summary>Fits a room or floor wall graph into one non-overlapping candidate GridMap.</summary>
public static class BoundaryWallBuilder
{
	/// <summary>The six structural wall item names a wall family supplies for boundaries, corners, and junctions.</summary>
	public readonly record struct WallPieces(string Straight, string Half, string Short, string Corner, string TSplit, string Crossing)
	{
		public static readonly WallPieces Default = new("wall", "wall_half", "wall_junction_short", "wall_corner", "wall_Tsplit", "wall_crossing");
	}

	/// <summary>Item IDs of one wall family's structural pieces in the boundary's mesh library.</summary>
	private readonly record struct PieceItems(int Straight, int Half, int Short, int Corner, int TSplit, int Crossing);

	/// <summary>
	/// Resolves a room or floor boundary as a graph. Junction pieces own their vertex and the adjacent half of each
	/// incident edge; the remaining half or full edge is then tiled exactly once. The grid is replaced only after the
	/// complete candidate has been built, so a conflicting divider returns false without changing the grid.
	/// <paramref name="familyOf"/> names another wall family for some tiles (a room built in another realm's look on
	/// the floor): a junction or edge whose walls only such tiles need takes that family's pieces, and anything shared
	/// with other tiles keeps <paramref name="structural"/>.
	/// <paramref name="heldEdges"/> keep their own piece whole, such as the walls a trap gauntlet's spouts hang on: where
	/// the wall runs straight on through an end of one, a wall meeting it there stops at its face, as at a doorway frame,
	/// instead of a junction taking half the edge and standing its seam (a post, in some families) behind the spout.
	/// </summary>
	public static bool Build(GridMap grid, IEnumerable<(Vector2I Tile, Vector3I Center)> tiles,
		Func<Vector2I, int, int, bool> needsWall, Func<Vector3I, bool, int> pickStraight = null,
		IReadOnlySet<Vector3I> dividerCells = null, IReadOnlySet<(Vector3I Center, bool Horizontal)> framedEdges = null,
		WallPieces? structural = null, Func<Vector2I, WallPieces?> familyOf = null,
		IReadOnlySet<(Vector3I Center, bool Horizontal)> heldEdges = null)
	{
		const int west = 1, east = 2, north = 4, south = 8;
		var edges = new Dictionary<(Vector3I Cell, bool Horizontal), Vector2I>();
		var partitions = new HashSet<(Vector3I Cell, bool Horizontal)>();
		var vertices = new Dictionary<Vector2I, int>();
		// The family each edge and vertex takes: one other family when every tile walled there names it, else null for
		// the boundary's own.
		var edgeFamilies = new Dictionary<(Vector3I Cell, bool Horizontal), WallPieces?>();
		var vertexFamilies = new Dictionary<Vector2I, WallPieces?>();
		void AddVertex(Vector2I vertex, int direction, WallPieces? family)
		{
			vertices[vertex] = vertices.GetValueOrDefault(vertex) | direction;
			vertexFamilies[vertex] = vertexFamilies.TryGetValue(vertex, out var known) && known != family ? null : family;
		}
		void AddEdge(Vector3I center, bool horizontal, Vector2I inward, WallPieces? family)
		{
			var key = (center, horizontal);
			int half = Room.TileSize / 2;
			var start = new Vector2I(center.X - (horizontal ? half : 0), center.Z - (horizontal ? 0 : half));
			var end = new Vector2I(center.X + (horizontal ? half : 0), center.Z + (horizontal ? 0 : half));
			if (!edges.TryAdd(key, inward))
			{
				partitions.Add(key);
				if (edgeFamilies[key] != family) edgeFamilies[key] = null;
				// A partition's far side shares its vertices too.
				AddVertex(start, 0, family);
				AddVertex(end, 0, family);
				return;
			}
			edgeFamilies[key] = family;
			AddVertex(start, horizontal ? east : south, family);
			AddVertex(end, horizontal ? west : north, family);
		}
		int distance = Room.TileSize / 2;
		foreach (var (tile, center) in tiles)
		{
			var family = familyOf?.Invoke(tile);
			if (needsWall(tile, 0, -1)) AddEdge(center + Vector3I.Forward * distance, true, Vector2I.Down, family);
			if (needsWall(tile, 0, 1)) AddEdge(center + Vector3I.Back * distance, true, Vector2I.Up, family);
			if (needsWall(tile, -1, 0)) AddEdge(center + Vector3I.Left * distance, false, Vector2I.Right, family);
			if (needsWall(tile, 1, 0)) AddEdge(center + Vector3I.Right * distance, false, Vector2I.Left, family);
		}

		// A frame occupies its entire edge. A perpendicular wall must stop at the frame face, half a unit
		// away from the endpoint. Collinear continuations still meet the frame at the endpoint itself.
		var frameAxes = new Dictionary<Vector2I, int>();
		if (framedEdges != null)
		foreach (var (center, horizontal) in framedEdges)
		{
			var step = horizontal ? new Vector2I(distance, 0) : new Vector2I(0, distance);
			var middle = new Vector2I(center.X, center.Z);
			foreach (var vertex in new[] { middle - step, middle + step })
				frameAxes[vertex] = frameAxes.GetValueOrDefault(vertex) | (horizontal ? 1 : 2);
		}
		foreach (var (vertex, axes) in frameAxes)
			if (axes == 3) throw new InvalidOperationException($"Perpendicular doorway frames overlap at {vertex}.");
		// A held edge stops perpendicular walls like a frame, but only where its wall continues straight through the end
		// (a corner still needs its corner piece) and no frame across it claims the end already.
		if (heldEdges != null)
		foreach (var (center, horizontal) in heldEdges)
		{
			if (!edges.ContainsKey((center, horizontal))) continue;
			int axis = horizontal ? 1 : 2, through = horizontal ? west | east : north | south;
			var step = horizontal ? new Vector2I(distance, 0) : new Vector2I(0, distance);
			var middle = new Vector2I(center.X, center.Z);
			foreach (var vertex in new[] { middle - step, middle + step })
			{
				int axes = frameAxes.GetValueOrDefault(vertex);
				if ((vertices.GetValueOrDefault(vertex) & through) == through && (axes | axis) != 3) frameAxes[vertex] = axes | axis;
			}
		}

		var library = grid.MeshLibrary;
		var set = structural ?? WallPieces.Default;
		var itemCache = new Dictionary<int, (Aabb Bounds, string Name)>();
		var familyItems = new Dictionary<WallPieces, PieceItems>();
		PieceItems ItemsOf(WallPieces? family)
		{
			var pieceSet = family ?? set;
			if (familyItems.TryGetValue(pieceSet, out var found)) return found;
			var items = new PieceItems(library.FindItemByName(pieceSet.Straight), library.FindItemByName(pieceSet.Half),
				library.FindItemByName(pieceSet.Short), library.FindItemByName(pieceSet.Corner),
				library.FindItemByName(pieceSet.TSplit), library.FindItemByName(pieceSet.Crossing));
			if (items.Straight < 0 || items.Half < 0 || items.Short < 0 || items.Corner < 0 || items.TSplit < 0 || items.Crossing < 0)
				throw new InvalidOperationException(
					$"Floor walls require {pieceSet.Straight}, {pieceSet.Half}, {pieceSet.Short}, {pieceSet.Corner}, {pieceSet.TSplit} and {pieceSet.Crossing}.");
			return familyItems[pieceSet] = items;
		}
		int straight = ItemsOf(null).Straight;
		var pieces = new Dictionary<Vector3I, (int Item, int Orientation)>();
		var variants = new List<(Vector3I Cell, int Item, int Orientation)>();
		var junctions = new HashSet<Vector2I>();
		foreach (var (vertex, directions) in vertices)
		{
			if (frameAxes.ContainsKey(vertex)) continue;
			var junction = ItemsOf(vertexFamilies[vertex]);
			int item = junction.Corner;
			int orientation = directions switch
			{
				east | south => NorthWestCornerOrientation,
				west | south => NorthEastCornerOrientation,
				east | north => SouthWestCornerOrientation,
				west | north => SouthEastCornerOrientation,
				west | east | south => GridTurns.Turn0,
				west | east | north => GridTurns.Turn180,
				north | south | east => GridTurns.Turn90,
				north | south | west => GridTurns.Turn270,
				west | east | north | south => GridTurns.Turn0,
				_ => -1,
			};
			if (orientation < 0) continue;
			if (directions == (west | east | north | south)) item = junction.Crossing;
			else if (directions == (west | east | south) || directions == (west | east | north)
				|| directions == (north | south | east) || directions == (north | south | west)) item = junction.TSplit;
			pieces.Add(new Vector3I(vertex.X, 0, vertex.Y), (item, orientation));
			junctions.Add(vertex);
		}
		foreach (var ((cell, horizontal), inward) in edges)
		{
			var start = new Vector2I(cell.X - (horizontal ? distance : 0), cell.Z - (horizontal ? 0 : distance));
			var end = new Vector2I(cell.X + (horizontal ? distance : 0), cell.Z + (horizontal ? 0 : distance));
			bool hasStart = junctions.Contains(start), hasEnd = junctions.Contains(end);
			var edgeItems = ItemsOf(edgeFamilies[(cell, horizontal)]);
			bool trimStart = (frameAxes.GetValueOrDefault(start) & (horizontal ? 2 : 1)) != 0;
			bool trimEnd = (frameAxes.GetValueOrDefault(end) & (horizontal ? 2 : 1)) != 0;
			if (hasStart && hasEnd) continue;
			if (!hasStart && !hasEnd && !trimStart && !trimEnd)
			{
				int item = grid.GetCellItem(cell), orientation = item >= 0 ? grid.GetCellItemOrientation(cell) : FacingInto(inward);
				if (item < 0 && pickStraight != null) item = pickStraight(cell, partitions.Contains((cell, horizontal)));
				if (item >= 0 && library.GetItemMesh(item) is { })
				{
					var bounds = FootprintWorld(GetItemInfo(library, item, itemCache).Bounds, orientation, cell);
					var (min, max) = Along(bounds, horizontal);
					var (near, far) = Across(bounds, horizontal);
					float target = horizontal ? start.X : start.Y;
					float line = horizontal ? cell.Z : cell.X;
					// Decorative faces may extend past the standard wall thickness. Preserve the selected variant
					// only if its structural span fits; actual overlaps are checked after the whole boundary is known.
					if (Mathf.Abs(min - target) <= FitTolerance && Mathf.Abs(max - target - Room.TileSize) <= FitTolerance
						&& (dividerCells == null || !dividerCells.Contains(cell)))
					{
						if (Mathf.Abs(near - (line - .5f)) <= FitTolerance && Mathf.Abs(far - (line + .5f)) <= FitTolerance)
						{
							pieces.Add(cell, (item, orientation));
							continue;
						}
						if (near < line && far > line) variants.Add((cell, item, orientation));
					}
				}
				pieces.Add(cell, (edgeItems.Straight, FacingInto(inward)));
				continue;
			}
			// Each half-edge is either owned by a junction, a standard two-unit half wall, or a
			// 1.5-unit wall stopping against a doorway frame. Its mesh origin stays on the integer lattice.
			float edgeStart = horizontal ? start.X : start.Y;
			void PlaceHalf(float targetMin, bool trimmed)
			{
				int wall = trimmed ? edgeItems.Short : edgeItems.Half;
				var wallBounds = GetItemInfo(library, wall, itemCache).Bounds;
				foreach (int facing in (ReadOnlySpan<int>)[FacingInto(inward), FacingInto(-inward)])
				{
					var bounds = FootprintWorld(wallBounds, facing, Vector3I.Zero);
					float origin = targetMin - Along(bounds, horizontal).Min;
					int along = Mathf.RoundToInt(origin);
					if (Mathf.Abs(along - origin) > FitTolerance) continue;
					var at = horizontal ? new Vector3I(along, 0, cell.Z) : new Vector3I(cell.X, 0, along);
					if (pieces.TryAdd(at, (wall, facing))) return;
				}
				throw new InvalidOperationException($"Cannot fit {(trimmed ? "short" : "half")} wall on edge {cell}.");
			}
			if (!hasStart) PlaceHalf(edgeStart + (trimStart ? .5f : 0), trimStart);
			if (!hasEnd) PlaceHalf(edgeStart + distance, trimEnd);
		}
		if ((dividerCells != null && dividerCells.Count > 0) || variants.Count > 0)
		{
			var boundsByCell = new Dictionary<Vector3I, Aabb>(pieces.Count);
			var buckets = new Dictionary<Vector2I, List<Vector3I>>();
			var seen = new HashSet<Vector3I>();
			foreach (var (cell, piece) in pieces)
			{
				var bounds = FootprintWorld(GetItemInfo(library, piece.Item, itemCache).Bounds, piece.Orientation, cell);
				boundsByCell[cell] = bounds;
				AddToBuckets(buckets, bounds, cell);
			}
			// Preserve room-owned dividers as explicit structural placements, not mesh-name conventions.
			if (dividerCells != null)
			foreach (var cell in dividerCells)
			{
				int item = grid.GetCellItem(cell), orientation = grid.GetCellItemOrientation(cell);
				if (item < 0) throw new InvalidOperationException($"Missing room divider at {cell}.");
				var (divLocal, divName) = GetItemInfo(library, item, itemCache);
				var divBounds = FootprintWorld(divLocal, orientation, cell);
				foreach (var otherCell in QueryBuckets(buckets, divBounds, seen))
				{
					if (otherCell == cell) continue;
					var other = pieces[otherCell];
					var (otherLocal, otherName) = GetItemInfo(library, other.Item, itemCache);
					if (PiecesOverlap(divLocal, divName, orientation, cell, otherLocal, otherName, other.Orientation, otherCell))
						return false;
				}
				pieces[cell] = (item, orientation);
				boundsByCell[cell] = divBounds;
				AddToBuckets(buckets, divBounds, cell);
			}
			if (variants.Count > 0)
			{
				// Test each selected style against the resolved boundary, dividers and full doorway footprints.
				var frameBounds = new List<(Vector3I Center, int Orientation, Aabb Bounds)>();
				var frameBuckets = new Dictionary<Vector2I, List<int>>();
				var seenFrames = new HashSet<int>();
				var (straightLocal, straightName) = GetItemInfo(library, straight, itemCache);
				if (framedEdges != null)
				foreach (var (center, horizontal) in framedEdges)
				{
					int facing = horizontal ? GridTurns.Turn0 : GridTurns.Turn90;
					var bounds = FootprintWorld(straightLocal, facing, center);
					AddToBuckets(frameBuckets, bounds, frameBounds.Count);
					frameBounds.Add((center, facing, bounds));
				}
				foreach (var (cell, item, orientation) in variants)
				{
					var (local, name) = GetItemInfo(library, item, itemCache);
					var bounds = FootprintWorld(local, orientation, cell);
					bool fits = true;
					foreach (var otherCell in QueryBuckets(buckets, bounds, seen))
					{
						if (otherCell == cell) continue;
						var other = pieces[otherCell];
						var (otherLocal, otherName) = GetItemInfo(library, other.Item, itemCache);
						if (Overlaps(bounds, boundsByCell[otherCell])
							&& PiecesOverlap(local, name, orientation, cell, otherLocal, otherName, other.Orientation, otherCell))
						{ fits = false; break; }
					}
					if (fits && frameBounds.Count > 0)
						foreach (int f in QueryBuckets(frameBuckets, bounds, seenFrames))
						{
							var (center, facing, frame) = frameBounds[f];
							if (Overlaps(bounds, frame) && PiecesOverlap(local, name, orientation, cell, straightLocal, straightName, facing, center))
							{ fits = false; break; }
						}
					if (fits)
					{
						pieces[cell] = (item, orientation);
						boundsByCell[cell] = bounds;
						AddToBuckets(buckets, bounds, cell);
					}
				}
			}
		}
		grid.Clear();
		foreach (var (cell, piece) in pieces) grid.SetCellItem(cell, piece.Item, piece.Orientation);
		return true;
	}
}