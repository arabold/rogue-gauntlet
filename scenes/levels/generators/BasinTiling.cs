using System;
using System.Collections.Generic;
using Godot;

public enum BasinPieceKind
{
	Center,
	Edge,
	Corner,
	InnerCorner,
	Runner,
	RunnerEnd,
}

public enum BridgePieceKind
{
	Straight,
	End,
	Single,
	Turn,
	Tee,
	Cross,
}

/// <summary>
/// Pure tile-level smoothing and piece/orientation resolution for open basins and bridges.
/// </summary>
public static class BasinTiling
{
	private static readonly Vector2I[] Diagonals = [new(-1, -1), new(1, -1), new(1, 1), new(-1, 1)];

	/// <summary>True when (<paramref name="x"/>, <paramref name="z"/>) sits over basin liquid (open basin or bridged span).</summary>
	public static bool HasLiquid(MapData map, int x, int z) =>
		map.IsWithinBounds(x, z) && (map.IsBasin(x, z) || map.IsBridge(x, z));

	/// <summary>
	/// The corridor tiles that read as the basin's shore and take its island floor: open ground, corridors opening onto
	/// the liquid, and every corridor joined to them across an unwalled edge, so the gaps and corners the shore walks
	/// left (filled later by corridor routing) match the ground around them. One-wide passages, walled on two opposite
	/// sides, stop the spread, so tunnels leaving the shore keep the realm's corridor floor.
	/// </summary>
	public static HashSet<Vector2I> ShoreCorridors(MapData map)
	{
		var shore = new HashSet<Vector2I>();
		var frontier = new Queue<Vector2I>();
		for (int x = 0; x < map.Width; x++)
		for (int z = 0; z < map.Height; z++)
		{
			if (map.IsOpenGround(x, z) || (map.IsCorridor(x, z) && !IsOneWide(map, x, z) && OpensOntoBasin(map, x, z)))
			{
				shore.Add(new Vector2I(x, z));
				frontier.Enqueue(new Vector2I(x, z));
			}
		}
		while (frontier.TryDequeue(out var tile))
		{
			foreach (var direction in MapData.CardinalOffsets)
			{
				var next = tile + direction;
				if (!map.IsWithinBounds(next.X, next.Y) || !map.IsCorridor(next.X, next.Y) || shore.Contains(next)
					|| map.HasWallToward(tile.X, tile.Y, direction) || IsOneWide(map, next.X, next.Y)) continue;
				shore.Add(next);
				frontier.Enqueue(next);
			}
		}
		return shore;
	}

	private static bool OpensOntoBasin(MapData map, int x, int z)
	{
		foreach (var direction in MapData.CardinalOffsets)
		{
			int nx = x + direction.X, nz = z + direction.Y;
			if (map.IsWithinBounds(nx, nz) && map.IsBasin(nx, nz) && !map.RequiresInteriorWall(x, z, direction)) return true;
		}
		return false;
	}

	private static bool IsOneWide(MapData map, int x, int z) =>
		(map.HasWallToward(x, z, Vector2I.Left) && map.HasWallToward(x, z, Vector2I.Right))
		|| (map.HasWallToward(x, z, Vector2I.Up) && map.HasWallToward(x, z, Vector2I.Down));

	/// <summary>
	/// Resolves 4-land isolated puddles and diagonal inner-corner pinches on <see cref="MapTile.Basin"/> tiles so every
	/// basin tile maps cleanly to one of the six modular shore/center pieces without seam mismatches.
	/// </summary>
	public static void Smooth(MapData map)
	{
		var lockedLand = new bool[map.Width, map.Height];
		var bfsStamp = new int[map.Width, map.Height];
		var bfsQueue = new Queue<Vector2I>();
		int generation = 0;
		const int maxPasses = 256;
		for (int pass = 0; pass < maxPasses; pass++)
		{
			bool changed = false;
			for (int x = 1; x < map.Width - 1; x++)
			for (int z = 1; z < map.Height - 1; z++)
			{
				if (!map.IsBasin(x, z)) continue;
				if (!IsPinched(map, x, z, out var exposedDiag)) continue;

				if (exposedDiag is Vector2I diag
					&& !lockedLand[x + diag.X, z + diag.Y]
					&& TryErodeNonRoomPinch(map, x + diag.X, z + diag.Y, bfsStamp, bfsQueue, ref generation))
				{
					changed = true;
					continue;
				}

				if (TryPromoteToOpenGround(map, x, z))
				{
					lockedLand[x, z] = true;
					changed = true;
					continue;
				}

				// Surrounded only by walls, rock, or room exteriors: fill with solid rock.
				map.SetTile(x, z, MapTile.Empty);
				lockedLand[x, z] = true;
				changed = true;
			}
			if (!changed) break;
		}
	}

	/// <summary>
	/// True when a basin tile cannot be represented cleanly by a single shore/center/inner_corner piece:
	/// 4 land sides, 2+ diagonal land tips, or >= 1 diagonal land tip alongside a cardinal land edge.
	/// </summary>
	public static bool IsPinched(MapData map, int x, int z) => IsPinched(map, x, z, out _);

	private static bool IsPinched(MapData map, int x, int z, out Vector2I? firstExposedDiag)
	{
		firstExposedDiag = null;
		int cardLand = 0;
		foreach (var offset in MapData.CardinalOffsets)
		{
			if (!HasLiquid(map, x + offset.X, z + offset.Y)) cardLand++;
		}
		if (cardLand == 4) return true;

		int exposedDiags = 0;
		foreach (var d in Diagonals)
		{
			if (HasLiquid(map, x + d.X, z) && HasLiquid(map, x, z + d.Y) && !HasLiquid(map, x + d.X, z + d.Y))
			{
				firstExposedDiag ??= d;
				exposedDiags++;
			}
		}
		return (cardLand == 0 && exposedDiags >= 2) || (cardLand >= 1 && exposedDiags >= 1);
	}

	private static bool TryPromoteToOpenGround(MapData map, int x, int z)
	{
		foreach (var offset in MapData.CardinalOffsets)
		{
			int nx = x + offset.X, nz = z + offset.Y;
			if (!map.IsWithinBounds(nx, nz) || !map.IsWalkable(nx, nz) || map.IsBridge(nx, nz)) continue;
			if (!map.RequiresInteriorWall(x, z, offset))
			{
				map.SetOpenGround(x, z);
				return true;
			}
		}
		return false;
	}

	private static bool TryErodeNonRoomPinch(MapData map, int px, int pz, int[,] bfsStamp, Queue<Vector2I> bfsQueue, ref int generation)
	{
		if (!map.IsWithinBounds(px, pz) || map.IsOnBoundary(px, pz) || IsOpenConnectorExit(map, px, pz)) return false;
		if (map.IsEmpty(px, pz))
		{
			map.SetTile(px, pz, MapTile.Basin);
			if (!IsPinched(map, px, pz)) return true;
			map.SetTile(px, pz, MapTile.Empty);
			return false;
		}
		if (!map.IsOpenGround(px, pz)) return false;

		// Only erode an open-ground corner tip into basin if it neither pinches itself nor breaks walkability.
		map.SetTile(px, pz, MapTile.Basin);
		if (!IsPinched(map, px, pz) && WalkableNeighborsStayConnected(map, px, pz, bfsStamp, bfsQueue, ref generation)) return true;
		map.SetOpenGround(px, pz);
		return false;
	}

	private static bool IsOpenConnectorExit(MapData map, int x, int z)
	{
		foreach (var offset in MapData.CardinalOffsets)
		{
			int nx = x + offset.X, nz = z + offset.Y;
			if (map.IsWithinBounds(nx, nz) && map.IsConnector(nx, nz) && map.IsConnectorOpenToward(nx, nz, -offset))
			{
				return true;
			}
		}
		return false;
	}

	private static bool WalkableNeighborsStayConnected(MapData map, int x, int z, int[,] visitedStamp, Queue<Vector2I> queue, ref int generation)
	{
		var neighbors = new List<Vector2I>(4);
		foreach (var offset in MapData.CardinalOffsets)
		{
			int nx = x + offset.X, nz = z + offset.Y;
			if (map.IsWithinBounds(nx, nz) && map.IsWalkable(nx, nz) && !map.RequiresInteriorWall(x, z, offset))
			{
				neighbors.Add(new(nx, nz));
			}
		}
		if (neighbors.Count <= 1) return true;

		int stamp = ++generation;
		queue.Clear();
		visitedStamp[neighbors[0].X, neighbors[0].Y] = stamp;
		queue.Enqueue(neighbors[0]);
		int remaining = neighbors.Count - 1;
		while (queue.Count > 0 && remaining > 0)
		{
			var cur = queue.Dequeue();
			foreach (var offset in MapData.CardinalOffsets)
			{
				var next = cur + offset;
				if (!map.IsWithinBounds(next.X, next.Y) || visitedStamp[next.X, next.Y] == stamp || !map.CanSeeAcross(cur, next)) continue;
				visitedStamp[next.X, next.Y] = stamp;
				for (int i = 1; i < neighbors.Count; i++)
				{
					if (neighbors[i] == next && --remaining == 0) return true;
				}
				queue.Enqueue(next);
			}
		}
		return remaining == 0;
	}

	/// <summary>
	/// Selects the liquid piece kind and Godot Y rotation (degrees) for a basin or under-bridge tile.
	/// Piece conventions: Edge (-Z), Corner (-Z,-X), InnerCorner (NW diagonal), Runner (-Z,+Z), RunnerEnd (-Z,+Z,-X).
	/// </summary>
	public static (BasinPieceKind Kind, float Degrees) ResolveLiquidPiece(MapData map, int x, int z)
	{
		bool n = !HasLiquid(map, x, z - 1);
		bool s = !HasLiquid(map, x, z + 1);
		bool w = !HasLiquid(map, x - 1, z);
		bool e = !HasLiquid(map, x + 1, z);

		int card = (n ? 1 : 0) + (s ? 1 : 0) + (w ? 1 : 0) + (e ? 1 : 0);
		if (card >= 3)
		{
			if (!e) return (BasinPieceKind.RunnerEnd, 0f);
			if (!w) return (BasinPieceKind.RunnerEnd, 180f);
			if (!s) return (BasinPieceKind.RunnerEnd, -90f);
			return (BasinPieceKind.RunnerEnd, 90f);
		}
		if (card == 2)
		{
			if (n && s) return (BasinPieceKind.Runner, 0f);
			if (w && e) return (BasinPieceKind.Runner, 90f);
			if (n && w) return (BasinPieceKind.Corner, 0f);
			if (n && e) return (BasinPieceKind.Corner, -90f);
			if (s && e) return (BasinPieceKind.Corner, 180f);
			return (BasinPieceKind.Corner, 90f);
		}
		if (card == 1)
		{
			if (n) return (BasinPieceKind.Edge, 0f);
			if (e) return (BasinPieceKind.Edge, -90f);
			if (s) return (BasinPieceKind.Edge, 180f);
			return (BasinPieceKind.Edge, 90f);
		}

		if (!HasLiquid(map, x - 1, z - 1)) return (BasinPieceKind.InnerCorner, 0f);
		if (!HasLiquid(map, x + 1, z - 1)) return (BasinPieceKind.InnerCorner, -90f);
		if (!HasLiquid(map, x + 1, z + 1)) return (BasinPieceKind.InnerCorner, 180f);
		if (!HasLiquid(map, x - 1, z + 1)) return (BasinPieceKind.InnerCorner, 90f);
		return (BasinPieceKind.Center, 0f);
	}

	/// <summary>True when walking across the edge from bridge (<paramref name="x"/>, <paramref name="z"/>) in <paramref name="dir"/> is open.</summary>
	public static bool IsBridgeConnectionOpen(MapData map, int x, int z, Vector2I dir)
	{
		int nx = x + dir.X, nz = z + dir.Y;
		return map.IsWithinBounds(nx, nz) && map.IsWalkable(nx, nz) && !map.RequiresInteriorWall(x, z, dir);
	}

	/// <summary>Cardinal directions along which bridge (<paramref name="x"/>, <paramref name="z"/>) carries a railing.</summary>
	public static IEnumerable<Vector2I> BridgeClosedSides(MapData map, int x, int z)
	{
		foreach (var dir in MapData.CardinalOffsets)
		{
			if (!IsBridgeConnectionOpen(map, x, z, dir)) yield return dir;
		}
	}

	/// <summary>
	/// Selects the bridge piece kind and Godot Y rotation (degrees) matching its connected neighbors.
	/// Authoring orientations: Straight (-X,+X), End (land -X, bridge +X), Single (land -X,+X),
	/// Turn (-X,-Z), Tee (-X,+X,-Z), Cross (all 4).
	/// </summary>
	public static (BridgePieceKind Kind, float Degrees) ResolveBridgePiece(MapData map, int x, int z)
	{
		bool n = IsBridgeConnectionOpen(map, x, z, Vector2I.Up);
		bool e = IsBridgeConnectionOpen(map, x, z, Vector2I.Right);
		bool s = IsBridgeConnectionOpen(map, x, z, Vector2I.Down);
		bool w = IsBridgeConnectionOpen(map, x, z, Vector2I.Left);

		int count = (n ? 1 : 0) + (e ? 1 : 0) + (s ? 1 : 0) + (w ? 1 : 0);
		if (count == 4) return (BridgePieceKind.Cross, 0f);
		if (count == 3)
		{
			if (!s) return (BridgePieceKind.Tee, 0f);
			if (!w) return (BridgePieceKind.Tee, -90f);
			if (!n) return (BridgePieceKind.Tee, 180f);
			return (BridgePieceKind.Tee, 90f);
		}
		if (count == 2)
		{
			if (w && e)
			{
				bool bw = map.IsBridge(x - 1, z);
				bool be = map.IsBridge(x + 1, z);
				if (bw && be) return (BridgePieceKind.Straight, 0f);
				if (!bw && !be) return (BridgePieceKind.Single, 0f);
				return bw ? (BridgePieceKind.End, 180f) : (BridgePieceKind.End, 0f);
			}
			if (n && s)
			{
				bool bn = map.IsBridge(x, z - 1);
				bool bs = map.IsBridge(x, z + 1);
				if (bn && bs) return (BridgePieceKind.Straight, 90f);
				if (!bn && !bs) return (BridgePieceKind.Single, 90f);
				return bn ? (BridgePieceKind.End, 90f) : (BridgePieceKind.End, -90f);
			}
			if (w && n) return (BridgePieceKind.Turn, 0f);
			if (n && e) return (BridgePieceKind.Turn, -90f);
			if (e && s) return (BridgePieceKind.Turn, 180f);
			return (BridgePieceKind.Turn, 90f);
		}
		if (count == 1)
		{
			if (e) return (BridgePieceKind.End, 0f);
			if (n) return (BridgePieceKind.End, 90f);
			if (w) return (BridgePieceKind.End, 180f);
			return (BridgePieceKind.End, -90f);
		}
		return (BridgePieceKind.Single, 0f);
	}
}
