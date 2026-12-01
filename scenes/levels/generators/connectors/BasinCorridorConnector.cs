using System;
using System.Collections.Generic;
using Godot;

/// <summary>
/// Connects rooms and open-ground islands across both solid ground/rock and open liquid basins (<see cref="MapTile.Basin"/>).
/// Uses directional A* / multi-source Dijkstra so bridges stay straight, avoid 2-tile-wide parallel clustering,
/// prefer narrow crossings over long water spans, and optionally weave secondary loop routes and mine dead ends.
/// </summary>
[Tool]
[GlobalClass]
public partial class BasinCorridorConnector : CorridorConnectorStrategy
{
	[Export] public float NoiseScale { get; set; } = 0.09f;
	[Export] public float NoiseWeight { get; set; } = 2.0f;
	[Export] public float EmptyStepCost { get; set; } = 3.5f;
	[Export] public float OpenGroundCost { get; set; } = 1.0f;
	[Export] public float ExistingCorridorCost { get; set; } = 0.45f;
	[Export] public float ExistingBridgeCost { get; set; } = 0.65f;
	[Export] public float BridgeStepCost { get; set; } = 6.2f;
	[Export] public float BridgeTurnPenalty { get; set; } = 7.5f;
	[Export] public float ParallelBridgePenalty { get; set; } = 14.0f;
	[Export(PropertyHint.Range, "0,1,0.05")] public float LoopFraction { get; set; } = 0.30f;
	[Export(PropertyHint.Range, "0,10")] public int DeadEndCount { get; set; } = 3;
	[Export(PropertyHint.Range, "1,8")] public int DeadEndLength { get; set; } = 4;

	private readonly record struct DirState(int X, int Z, int Dir);

	private sealed class SearchScratch
	{
		public readonly float[,,] Dist;
		public readonly DirState[,,] Parent;
		public readonly int[,,] SearchStamp;
		public readonly int[,] BfsStamp;
		public readonly int[,] BfsDist;
		public readonly PriorityQueue<DirState, float> Pq = new();
		public readonly Queue<Vector2I> BfsQueue = new();
		public int SearchGen;
		public int BfsGen;

		public SearchScratch(int width, int height)
		{
			Dist = new float[width, height, 5];
			Parent = new DirState[width, height, 5];
			SearchStamp = new int[width, height, 5];
			BfsStamp = new int[width, height];
			BfsDist = new int[width, height];
		}

		public float GetDist(int x, int z, int dir, int stamp) =>
			SearchStamp[x, z, dir] == stamp ? Dist[x, z, dir] : float.PositiveInfinity;

		public void SetDist(int x, int z, int dir, int stamp, float value, DirState prev)
		{
			SearchStamp[x, z, dir] = stamp;
			Dist[x, z, dir] = value;
			Parent[x, z, dir] = prev;
		}
	}

	public override void ConnectRooms(MapData map, FloorPlan plan, IReadOnlyList<RoomRegion> rooms, RandomNumberGenerator rng)
	{
		BasinTiling.Smooth(map);
		OpenExternalConnectorExits(map, plan, rooms);

		var noiseGrid = BuildNoiseGrid(map.Width, map.Height, rng);
		var scratch = new SearchScratch(map.Width, map.Height);

		var componentIds = BuildWalkableComponents(map, out int componentCount);
		if (componentCount > 1)
		{
			ConnectAllComponents(map, plan, componentIds, componentCount, noiseGrid, scratch);
		}

		if (LoopFraction > 0f)
		{
			AddLoopConnections(map, plan, rooms, rng, noiseGrid, scratch);
		}

		if (DeadEndCount > 0)
		{
			CarveDeadEndSpurs(map, plan, rng);
		}
	}

	private float[,] BuildNoiseGrid(int width, int height, RandomNumberGenerator rng)
	{
		using var noise = new FastNoiseLite
		{
			Seed = unchecked((int)rng.Randi()),
			Frequency = NoiseScale,
			NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth,
		};
		var grid = new float[width, height];
		for (int x = 0; x < width; x++)
		for (int z = 0; z < height; z++)
		{
			grid[x, z] = (noise.GetNoise2D(x, z) + 1f) * 0.5f * NoiseWeight;
		}
		return grid;
	}

	private static void OpenExternalConnectorExits(MapData map, FloorPlan plan, IReadOnlyList<RoomRegion> rooms)
	{
		if (rooms == null) return;
		foreach (var room in rooms)
		{
			foreach (var conn in room.ConnectorTiles)
			{
				foreach (var dir in map.GetConnectorDirections(conn.X, conn.Y))
				{
					var exit = conn + dir;
					if (!map.IsWithinBounds(exit.X, exit.Y) || map.IsOnBoundary(exit.X, exit.Y)) continue;
					if (plan != null && plan.ProtectedCorridors.Contains(exit)) continue;
					if (map.IsRoom(exit.X, exit.Y) || map.IsConnector(exit.X, exit.Y)) continue;
					if (map.IsBasin(exit.X, exit.Y))
					{
						map.SetTile(exit.X, exit.Y, MapTile.Bridge);
					}
					else if (map.IsEmpty(exit.X, exit.Y))
					{
						map.SetTile(exit.X, exit.Y, MapTile.Corridor);
					}
				}
			}
		}
	}

	private static int[,] BuildWalkableComponents(MapData map, out int componentCount)
	{
		var ids = new int[map.Width, map.Height];
		for (int x = 0; x < map.Width; x++)
		for (int z = 0; z < map.Height; z++)
		{
			ids[x, z] = -1;
		}

		componentCount = 0;
		var queue = new Queue<Vector2I>();
		for (int x = 1; x < map.Width - 1; x++)
		for (int z = 1; z < map.Height - 1; z++)
		{
			if (ids[x, z] >= 0 || !map.IsWalkable(x, z)) continue;
			int id = componentCount++;
			ids[x, z] = id;
			queue.Enqueue(new(x, z));
			while (queue.Count > 0)
			{
				var cur = queue.Dequeue();
				foreach (var dir in MapData.CardinalOffsets)
				{
					var next = cur + dir;
					if (!map.IsWithinBounds(next.X, next.Y) || ids[next.X, next.Y] >= 0 || !map.CanSeeAcross(cur, next)) continue;
					ids[next.X, next.Y] = id;
					queue.Enqueue(next);
				}
			}
		}
		return ids;
	}

	private void ConnectAllComponents(
		MapData map,
		FloorPlan plan,
		int[,] componentIds,
		int componentCount,
		float[,] noiseGrid,
		SearchScratch scratch)
	{
		var connected = new bool[componentCount];
		connected[0] = true;
		int remaining = componentCount - 1;
		var seeds = new List<Vector2I>();

		while (remaining > 0)
		{
			seeds.Clear();
			for (int x = 1; x < map.Width - 1; x++)
			for (int z = 1; z < map.Height - 1; z++)
			{
				int cid = componentIds[x, z];
				if (cid < 0 || !connected[cid] || !map.IsPassage(x, z)) continue;
				if (plan != null && plan.ProtectedCorridors.Contains(new(x, z))) continue;
				seeds.Add(new(x, z));
			}

			if (!TryFindPath(map, plan, seeds, (x, z) => componentIds[x, z] >= 0 && !connected[componentIds[x, z]],
				heuristicGoal: null, noiseGrid, scratch, out var targetTile, out var path))
			{
				GD.PrintErr("BasinCorridorConnector: failed to connect all walkable basin/room components.");
				break;
			}
			CarvePath(map, path);
			connected[componentIds[targetTile.X, targetTile.Y]] = true;
			remaining--;
		}
	}

	private void AddLoopConnections(
		MapData map,
		FloorPlan plan,
		IReadOnlyList<RoomRegion> rooms,
		RandomNumberGenerator rng,
		float[,] noiseGrid,
		SearchScratch scratch)
	{
		// Gather distinct anchor portals from islands and rooms so extra loop bridges cross open channels.
		var anchors = CollectLoopAnchors(map, rooms);
		if (anchors.Count < 3) return;

		int loopBudget = Mathf.Clamp(Mathf.RoundToInt(anchors.Count * LoopFraction), 1, 6);
		var pairs = new List<(Vector2I A, Vector2I B, float EuclDist)>();
		for (int i = 0; i < anchors.Count; i++)
		for (int j = i + 1; j < anchors.Count; j++)
		{
			float d = anchors[i].DistanceTo(anchors[j]);
			if (d >= 4f && d <= 20f)
			{
				pairs.Add((anchors[i], anchors[j], d));
			}
		}
		GenerationRandom.Shuffle(pairs, rng);

		int added = 0;
		var singleSeed = new List<Vector2I>(1) { Vector2I.Zero };
		foreach (var (a, b, euclDist) in pairs)
		{
			if (added >= loopBudget) break;
			int maxCheckSteps = Mathf.CeilToInt(euclDist * 2.1f);
			int walkDist = WalkableDistance(map, a, b, maxCheckSteps, scratch);
			if (walkDist < euclDist * 2.1f) continue;

			singleSeed[0] = a;
			if (TryFindPath(map, plan, singleSeed, (x, z) => x == b.X && z == b.Y, b, noiseGrid, scratch, out _, out var path)
				&& PathCreatesNewCrossing(map, path))
			{
				CarvePath(map, path);
				added++;
			}
		}
	}

	private static List<Vector2I> CollectLoopAnchors(MapData map, IReadOnlyList<RoomRegion> rooms)
	{
		var anchors = new List<Vector2I>();
		var seen = new HashSet<Vector2I>();

		// Representative tile from each contiguous OpenGround island.
		var visitedOpen = new bool[map.Width, map.Height];
		var q = new Queue<Vector2I>();
		for (int x = 1; x < map.Width - 1; x++)
		for (int z = 1; z < map.Height - 1; z++)
		{
			if (visitedOpen[x, z] || !map.IsOpenGround(x, z)) continue;
			var cluster = new List<Vector2I>();
			visitedOpen[x, z] = true;
			q.Enqueue(new(x, z));
			Vector2 sum = Vector2.Zero;
			while (q.Count > 0)
			{
				var t = q.Dequeue();
				cluster.Add(t);
				sum += new Vector2(t.X, t.Y);
				foreach (var dir in MapData.CardinalOffsets)
				{
					int nx = t.X + dir.X, nz = t.Y + dir.Y;
					if (map.IsWithinBounds(nx, nz) && !visitedOpen[nx, nz] && map.IsOpenGround(nx, nz))
					{
						visitedOpen[nx, nz] = true;
						q.Enqueue(new(nx, nz));
					}
				}
			}
			if (cluster.Count >= 4)
			{
				var avg = sum / cluster.Count;
				Vector2I best = cluster[0];
				float bestD = float.PositiveInfinity;
				foreach (var t in cluster)
				{
					float d = new Vector2(t.X, t.Y).DistanceSquaredTo(avg);
					if (d < bestD)
					{
						bestD = d;
						best = t;
					}
				}
				if (seen.Add(best)) anchors.Add(best);
			}
		}

		// One primary opened connector exit per room.
		if (rooms != null)
		{
			foreach (var room in rooms)
			{
				foreach (var conn in room.ConnectorTiles)
				{
					bool found = false;
					foreach (var dir in map.GetConnectorDirections(conn.X, conn.Y))
					{
						var exit = conn + dir;
						if (map.IsWithinBounds(exit.X, exit.Y) && map.IsPassage(exit.X, exit.Y))
						{
							if (seen.Add(exit)) anchors.Add(exit);
							found = true;
							break;
						}
					}
					if (found) break;
				}
			}
		}

		return anchors;
	}

	private static int WalkableDistance(MapData map, Vector2I start, Vector2I goal, int maxSteps, SearchScratch scratch)
	{
		int stamp = ++scratch.BfsGen;
		var q = scratch.BfsQueue;
		q.Clear();
		scratch.BfsStamp[start.X, start.Y] = stamp;
		scratch.BfsDist[start.X, start.Y] = 0;
		q.Enqueue(start);
		while (q.Count > 0)
		{
			var cur = q.Dequeue();
			if (cur == goal) return scratch.BfsDist[cur.X, cur.Y];
			int nextD = scratch.BfsDist[cur.X, cur.Y] + 1;
			if (nextD > maxSteps) continue;
			foreach (var dir in MapData.CardinalOffsets)
			{
				var next = cur + dir;
				if (!map.IsWithinBounds(next.X, next.Y) || scratch.BfsStamp[next.X, next.Y] == stamp || !map.CanSeeAcross(cur, next))
				{
					continue;
				}
				scratch.BfsStamp[next.X, next.Y] = stamp;
				scratch.BfsDist[next.X, next.Y] = nextD;
				q.Enqueue(next);
			}
		}
		return int.MaxValue;
	}

	private bool TryFindPath(
		MapData map,
		FloorPlan plan,
		IReadOnlyList<Vector2I> seeds,
		Func<int, int, bool> isGoal,
		Vector2I? heuristicGoal,
		float[,] noiseGrid,
		SearchScratch scratch,
		out Vector2I targetTile,
		out List<Vector2I> path)
	{
		targetTile = default;
		path = null;
		int stamp = ++scratch.SearchGen;
		var pq = scratch.Pq;
		pq.Clear();

		var invalid = new DirState(-1, -1, -1);
		foreach (var s in seeds)
		{
			scratch.SetDist(s.X, s.Y, 4, stamp, 0f, invalid);
			float h = heuristicGoal is { } goal ? Heuristic(s, goal) : 0f;
			pq.Enqueue(new DirState(s.X, s.Y, 4), h);
		}

		while (pq.TryDequeue(out var cur, out float queuedPriority))
		{
			float curCost = scratch.GetDist(cur.X, cur.Z, cur.Dir, stamp);
			float curHeuristic = heuristicGoal is { } goal ? Heuristic(new(cur.X, cur.Z), goal) : 0f;
			if (queuedPriority > curCost + curHeuristic + 1e-4f) continue;

			if (isGoal(cur.X, cur.Z))
			{
				targetTile = new(cur.X, cur.Z);
				path = ReconstructPath(scratch.Parent, cur);
				return true;
			}

			bool curIsBasin = map.IsBasin(cur.X, cur.Z);
			for (int d = 0; d < 4; d++)
			{
				var step = MapData.CardinalOffsets[d];
				int nx = cur.X + step.X, nz = cur.Z + step.Y;
				if (!IsStepAllowed(map, plan, cur.X, cur.Z, nx, nz, step)) continue;

				float nextCost = curCost + StepCost(map, cur.Dir, d, nx, nz, curIsBasin, noiseGrid);
				if (nextCost < scratch.GetDist(nx, nz, d, stamp))
				{
					scratch.SetDist(nx, nz, d, stamp, nextCost, cur);
					float h = heuristicGoal is { } g ? Heuristic(new(nx, nz), g) : 0f;
					pq.Enqueue(new DirState(nx, nz, d), nextCost + h);
				}
			}
		}

		return false;
	}

	private static float Heuristic(Vector2I a, Vector2I b) => (Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y)) * 0.9f;

	private static bool IsStepAllowed(MapData map, FloorPlan plan, int cx, int cz, int nx, int nz, Vector2I step)
	{
		if (nx < 1 || nx >= map.Width - 1 || nz < 1 || nz >= map.Height - 1) return false;
		if (plan != null && plan.ProtectedCorridors.Contains(new(nx, nz))) return false;
		if (!map.IsEmpty(nx, nz) && !map.IsPassage(nx, nz) && !map.IsBasin(nx, nz)) return false;
		return !map.RequiresInteriorWall(cx, cz, step);
	}

	private float StepCost(
		MapData map,
		int prevDir,
		int newDir,
		int nx,
		int nz,
		bool curIsBasin,
		float[,] noiseGrid)
	{
		float noiseVal = noiseGrid[nx, nz];
		if (map.IsBasin(nx, nz))
		{
			float cost = BridgeStepCost + noiseVal * 0.25f;
			if (prevDir != 4 && prevDir != newDir)
			{
				// Strongly discourage zigzag bridges inside a liquid crossing.
				cost += curIsBasin ? BridgeTurnPenalty : BridgeTurnPenalty * 0.35f;
			}
			var perp = MapData.TurnDirection(MapData.CardinalOffsets[newDir]);
			if (map.IsBridge(nx + perp.X, nz + perp.Y) || map.IsBridge(nx - perp.X, nz - perp.Y))
			{
				cost += ParallelBridgePenalty;
			}
			return cost;
		}
		if (map.IsBridge(nx, nz))
		{
			return ExistingBridgeCost;
		}
		if (map.IsOpenGround(nx, nz))
		{
			return OpenGroundCost;
		}
		if (map.IsCorridor(nx, nz))
		{
			return ExistingCorridorCost;
		}
		float tunnelCost = EmptyStepCost + noiseVal;
		if (prevDir != 4 && prevDir != newDir) tunnelCost += 0.35f;
		return tunnelCost;
	}

	private static bool PathCreatesNewCrossing(MapData map, List<Vector2I> path)
	{
		int carved = 0;
		foreach (var p in path)
		{
			if (map.IsBasin(p.X, p.Y) || map.IsEmpty(p.X, p.Y)) carved++;
		}
		return carved >= 2;
	}

	private static List<Vector2I> ReconstructPath(DirState[,,] parent, DirState end)
	{
		var path = new List<Vector2I>();
		var cur = end;
		while (cur.X >= 0)
		{
			path.Add(new(cur.X, cur.Z));
			cur = parent[cur.X, cur.Z, cur.Dir];
		}
		path.Reverse();
		return path;
	}

	private static void CarvePath(MapData map, List<Vector2I> path)
	{
		foreach (var p in path)
		{
			if (map.IsBasin(p.X, p.Y))
			{
				map.SetTile(p.X, p.Y, MapTile.Bridge);
			}
			else if (map.IsEmpty(p.X, p.Y))
			{
				map.SetTile(p.X, p.Y, MapTile.Corridor);
			}
		}
	}

	private void CarveDeadEndSpurs(MapData map, FloorPlan plan, RandomNumberGenerator rng)
	{
		var roots = new List<Vector2I>();
		for (int x = 2; x < map.Width - 2; x++)
		for (int z = 2; z < map.Height - 2; z++)
		{
			if (!map.IsWalledCorridor(x, z)) continue;
			if (plan != null && plan.ProtectedCorridors.Contains(new(x, z))) continue;
			roots.Add(new(x, z));
		}
		if (roots.Count == 0) return;

		GenerationRandom.Shuffle(roots, rng);

		int carved = 0;
		foreach (var root in roots)
		{
			if (carved >= DeadEndCount) break;
			var dir = MapData.CardinalOffsets[rng.RandiRange(0, 3)];
			var spur = new List<Vector2I>();
			var cur = root;
			int steps = rng.RandiRange(2, Mathf.Max(2, DeadEndLength));
			bool valid = true;
			for (int s = 0; s < steps; s++)
			{
				cur += dir;
				if (!CanCarveRockSpur(map, cur, cur - dir))
				{
					valid = s >= 2;
					break;
				}
				spur.Add(cur);
				if (s > 0 && rng.Randf() < 0.25f)
				{
					dir = rng.Randf() < 0.5f ? MapData.TurnDirection(dir) : -MapData.TurnDirection(dir);
				}
			}
			if (!valid || spur.Count < 2) continue;
			foreach (var p in spur)
			{
				map.SetTile(p.X, p.Y, MapTile.Corridor);
			}
			carved++;
		}
	}

	private static bool CanCarveRockSpur(MapData map, Vector2I tile, Vector2I from)
	{
		if (tile.X < 2 || tile.X >= map.Width - 2 || tile.Y < 2 || tile.Y >= map.Height - 2) return false;
		if (!map.IsEmpty(tile.X, tile.Y)) return false;
		for (int dx = -1; dx <= 1; dx++)
		for (int dz = -1; dz <= 1; dz++)
		{
			if (dx == 0 && dz == 0) continue;
			var nb = new Vector2I(tile.X + dx, tile.Y + dz);
			if (nb == from) continue;
			if (!map.IsWithinBounds(nb.X, nb.Y)) return false;
			if (!map.IsEmpty(nb.X, nb.Y)) return false;
		}
		return true;
	}
}
