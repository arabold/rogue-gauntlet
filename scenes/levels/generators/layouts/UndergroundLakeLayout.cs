using System;
using System.Collections.Generic;
using Godot;

/// <summary>
/// Brogue-inspired underground cavern lake layout: half the map holds winding mine-side chambers while a large organic
/// underground lake fills the remainder, dotted with 1–3 perched lake rooms on rocky piers/islets and bordered by
/// walkable rocky shore paths.
/// </summary>
[Tool]
[GlobalClass]
public partial class UndergroundLakeLayout : RoomLayoutStrategy
{
	public override bool HoldsGauntlets => false;

	[Export(PropertyHint.Range, "0.25,0.65,0.02")] public float LakeCoverage { get; set; } = 0.46f;
	[Export(PropertyHint.Range, "1,4")] public int MinLakeRooms { get; set; } = 1;
	[Export(PropertyHint.Range, "1,4")] public int MaxLakeRooms { get; set; } = 3;
	[Export(PropertyHint.Range, "2,8")] public int MinShoreRooms { get; set; } = 3;
	[Export(PropertyHint.Range, "2,8")] public int MaxShoreRooms { get; set; } = 5;
	[Export(PropertyHint.Range, "1,4")] public int RoomBuffer { get; set; } = 2;

	public override FloorPlan GenerateLayout(MapData map, FloorBuildContext context)
	{
		var plan = new FloorPlan();
		if (TryBuildPlan(map, context, plan)) return plan;
		// An empty plan sends the generator to its next attempt, as for every layout whose stairs do not fit.
		plan.FreeUnplaced();
		return new FloorPlan();
	}

	private bool TryBuildPlan(MapData map, FloorBuildContext context, FloorPlan plan)
	{
		var rng = context.Rng;
		var uses = new Dictionary<RoomDefinition, int>();

		int lakeCorner = rng.RandiRange(0, 3);
		bool[,] lakeMask = BuildLakeMask(map, lakeCorner, rng);

		int mineCorner = lakeCorner ^ 3;
		var mineAnchor = new Vector2(
			(mineCorner & 1) == 0 ? 3f : map.Width - 4f,
			(mineCorner & 2) == 0 ? 3f : map.Height - 4f);

		// 1. Place mine-side entrance away from the lake body.
		var entrance = context.Pool.CreateEntrance(rng, CreateRoomOptions(context, isProgressionRoom: true));
		Vector2I entrancePos;
		if (!TryFindBestPlacementAcrossRotations(
			map, entrance,
			rm => AllPlayableOrigins(map, rm, margin: 1),
			(pos, rm, connectors) =>
			{
				if (!AllExternalConnectorsPlayable(map, pos, connectors)) return float.NegativeInfinity;
				int overlap = CountLakeOverlap(rm, pos, lakeMask);
				return ScoreCornerEntrance(map, pos, rm, connectors, mineAnchor, 4f) - overlap * 28f;
			},
			scoreTolerance: 4f,
			buffer: RoomBuffer,
			rng: rng,
			out entrancePos))
		{
			entrance.Free();
			return false;
		}
		AddPlacement(map, plan, entrance, entrancePos);
		Vector2 entranceCenter = PlacementCenter((entrance, entrancePos));

		// 2. Place goal far across the cavern or perched overlooking the lake.
		var lakeRoomPlacements = new List<(RoomCluster Cluster, Vector2I Position)>();
		var goal = CreateGoal(context, CreateRoomOptions(context, isProgressionRoom: true));
		float minGoalDist = Mathf.Min(map.Width, map.Height) * 0.45f;
		if (!TryPlaceFarGoal(map, goal, lakeMask, entranceCenter, minGoalDist, rng, out var goalPos)
			&& !TryPlaceFarGoal(map, goal, lakeMask, entranceCenter, 0f, rng, out goalPos))
		{
			goal.Free();
			return false;
		}
		AddPlacement(map, plan, goal, goalPos);
		if (CountLakeOverlap(goal.Map, goalPos, lakeMask) >= CountRoomTiles(goal.Map) / 2)
		{
			lakeRoomPlacements.Add((goal, goalPos));
		}

		TryPlaceNearArrival(map, plan, context, uses, CreateRoomOptions(context), entranceCenter, RoomBuffer,
			(pos, rm) => CountLakeOverlap(rm, pos, lakeMask) * 28f);

		// 3. Place 1-3 rooms perched inside the lake (first slot draws the floor's headline when scheduled).
		int lakeTarget = rng.RandiRange(MinLakeRooms, Mathf.Max(MinLakeRooms, MaxLakeRooms));
		var lakeCenter = EstimateMaskCenter(lakeMask, map);
		for (int i = 0; i < lakeTarget; i++)
		{
			var options = CreateRoomOptions(context, maxDoorways: 2);
			var cluster = CreateBalancedRoom(context, uses, options);
			if (!TryPlaceOverLake(map, cluster, lakeMask, lakeCenter, rng, out var pos))
			{
				cluster.Free();
				continue;
			}
			AddPlacement(map, plan, cluster, pos);
			RecordRoomUse(uses, cluster);
			lakeRoomPlacements.Add((cluster, pos));
		}

		// 4. Place 3-5 mine-side rooms hugging the rock band and cavern shore.
		int shoreTarget = rng.RandiRange(MinShoreRooms, Mathf.Max(MinShoreRooms, MaxShoreRooms));
		for (int i = 0; i < shoreTarget; i++)
		{
			var cluster = CreateBalancedRoom(context, uses, CreateRoomOptions(context));
			int maxShoreOverlap = Math.Max(1, CountRoomTiles(cluster.Map) / 3);
			if (!TryFindBestPlacementAcrossRotations(
				map, cluster,
				rm => AllPlayableOrigins(map, rm, margin: 1),
				(pos, rm, connectors) =>
				{
					if (!AllExternalConnectorsPlayable(map, pos, connectors)) return float.NegativeInfinity;
					int overlap = CountLakeOverlap(rm, pos, lakeMask);
					if (overlap > maxShoreOverlap) return float.NegativeInfinity;
					int aligned = CountAlignedConnectors(map, pos, connectors, 4);
					float centerDist = RectCenter(pos, rm).DistanceTo(lakeCenter);
					float idealDist = Mathf.Min(map.Width, map.Height) * 0.34f;
					return -Mathf.Abs(centerDist - idealDist) - overlap * 8f + aligned * 5f + rng.RandfRange(0f, 3f);
				},
				scoreTolerance: 4f,
				buffer: RoomBuffer,
				rng: rng,
				out var pos))
			{
				cluster.Free();
				continue;
			}
			AddPlacement(map, plan, cluster, pos);
			RecordRoomUse(uses, cluster);
		}

		// 5. Fill interior lake mask tiles with MapTile.Basin, add dock/island collars for lake rooms, and carve shore walks.
		for (int x = 1; x < map.Width - 1; x++)
		for (int z = 1; z < map.Height - 1; z++)
		{
			if (map.IsEmpty(x, z) && lakeMask[x, z])
			{
				map.SetTile(x, z, MapTile.Basin);
			}
		}

		CarveLakeRoomPiers(map, plan, lakeRoomPlacements, rng);
		CarveScenicShoreWalks(map, rng);

		BasinTiling.Smooth(map);
		return true;
	}

	private bool TryPlaceFarGoal(
		MapData map,
		RoomCluster goal,
		bool[,] lakeMask,
		Vector2 entranceCenter,
		float minDist,
		RandomNumberGenerator rng,
		out Vector2I goalPos)
	{
		return TryFindBestPlacementAcrossRotations(
			map, goal,
			rm => AllPlayableOrigins(map, rm, margin: 1),
			(pos, rm, connectors) =>
			{
				if (!AllExternalConnectorsPlayable(map, pos, connectors)) return float.NegativeInfinity;
				float dist = RectCenter(pos, rm).DistanceTo(entranceCenter);
				if (dist < minDist) return float.NegativeInfinity;
				int shoreAdj = CountShoreAdjacency(rm, pos, lakeMask);
				return dist + shoreAdj * 0.8f;
			},
			scoreTolerance: 5f,
			buffer: RoomBuffer,
			rng: rng,
			out goalPos);
	}

	private bool TryPlaceOverLake(
		MapData map,
		RoomCluster cluster,
		bool[,] lakeMask,
		Vector2 lakeCenter,
		RandomNumberGenerator rng,
		out Vector2I placement)
	{
		int totalTiles = Math.Max(1, CountRoomTiles(cluster.Map));
		return TryFindBestPlacementAcrossRotations(
			map, cluster,
			rm => AllPlayableOrigins(map, rm, margin: 2),
			(pos, rm, connectors) =>
			{
				if (!AllExternalConnectorsPlayable(map, pos, connectors)) return float.NegativeInfinity;
				int overlap = CountLakeOverlap(rm, pos, lakeMask);
				if (overlap < Mathf.CeilToInt(totalTiles * 0.55f)) return float.NegativeInfinity;
				float d = RectCenter(pos, rm).DistanceTo(lakeCenter);
				return overlap * 2.5f - d * 0.6f + rng.RandfRange(0f, 2f);
			},
			scoreTolerance: 4f,
			buffer: RoomBuffer,
			rng: rng,
			out placement);
	}

	private bool[,] BuildLakeMask(MapData map, int quadrant, RandomNumberGenerator rng)
	{
		int w = map.Width;
		int h = map.Height;
		float cx = (quadrant & 1) == 0 ? w * rng.RandfRange(0.28f, 0.38f) : w * rng.RandfRange(0.62f, 0.72f);
		float cz = (quadrant & 2) == 0 ? h * rng.RandfRange(0.28f, 0.38f) : h * rng.RandfRange(0.62f, 0.72f);
		float rx = w * rng.RandfRange(0.32f, 0.40f);
		float rz = h * rng.RandfRange(0.32f, 0.40f);

		using var noise = new FastNoiseLite
		{
			Seed = unchecked((int)rng.Randi()),
			Frequency = 0.085f,
			NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth,
			FractalOctaves = 3,
		};

		var scores = new List<(int X, int Z, float Score)>((w - 2) * (h - 2));
		for (int x = 1; x < w - 1; x++)
		for (int z = 1; z < h - 1; z++)
		{
			float dx = (x - cx) / rx;
			float dz = (z - cz) / rz;
			float dist = Mathf.Sqrt(dx * dx + dz * dz);
			float n = noise.GetNoise2D(x, z) * 0.48f;
			float edgePenalty = (x == 1 || x == w - 2 || z == 1 || z == h - 2) ? 0.35f : 0f;
			scores.Add((x, z, dist + n + edgePenalty));
		}

		scores.Sort((a, b) => a.Score.CompareTo(b.Score));
		int targetTiles = Mathf.Clamp(Mathf.RoundToInt(scores.Count * LakeCoverage), 24, scores.Count - 24);
		float threshold = scores[targetTiles - 1].Score;

		var mask = new bool[w, h];
		foreach (var (x, z, score) in scores)
		{
			mask[x, z] = score <= threshold;
		}

		// Two cellular-automata smoothing passes to keep a cohesive organic lake shape.
		var next = new bool[w, h];
		for (int pass = 0; pass < 2; pass++)
		{
			for (int x = 1; x < w - 1; x++)
			for (int z = 1; z < h - 1; z++)
			{
				int count = 0;
				for (int dx = -1; dx <= 1; dx++)
				for (int dz = -1; dz <= 1; dz++)
				{
					if (mask[x + dx, z + dz]) count++;
				}
				next[x, z] = count >= 5;
			}
			(mask, next) = (next, mask);
		}

		return KeepLargestComponent(mask, w, h);
	}

	private static bool[,] KeepLargestComponent(bool[,] mask, int w, int h)
	{
		var visited = new bool[w, h];
		List<Vector2I> best = null;
		var q = new Queue<Vector2I>();
		for (int x = 1; x < w - 1; x++)
		for (int z = 1; z < h - 1; z++)
		{
			if (!mask[x, z] || visited[x, z]) continue;
			var comp = new List<Vector2I>();
			visited[x, z] = true;
			q.Enqueue(new(x, z));
			while (q.Count > 0)
			{
				var c = q.Dequeue();
				comp.Add(c);
				foreach (var d in MapData.CardinalOffsets)
				{
					int nx = c.X + d.X, nz = c.Y + d.Y;
					if (nx >= 1 && nx < w - 1 && nz >= 1 && nz < h - 1 && mask[nx, nz] && !visited[nx, nz])
					{
						visited[nx, nz] = true;
						q.Enqueue(new(nx, nz));
					}
				}
			}
			if (best == null || comp.Count > best.Count) best = comp;
		}

		var result = new bool[w, h];
		if (best != null)
		{
			foreach (var t in best) result[t.X, t.Y] = true;
		}
		return result;
	}

	private static void CarveLakeRoomPiers(
		MapData map,
		FloorPlan plan,
		List<(RoomCluster Cluster, Vector2I Position)> lakeRooms,
		RandomNumberGenerator rng)
	{
		foreach (var (cluster, pos) in lakeRooms)
		{
			bool makeRockyIslet = rng.Randf() < 0.6f;
			foreach (var (tile, dir) in RoomCluster.GetExternalConnectors(cluster.Map))
			{
				var exit = pos + tile + dir;
				if (!map.IsWithinBounds(exit.X, exit.Y) || map.IsOnBoundary(exit.X, exit.Y)) continue;
				if (plan.ProtectedCorridors.Contains(exit) || map.IsRoom(exit.X, exit.Y) || map.IsConnector(exit.X, exit.Y)) continue;

				// Give each lake doorway at least a small 1-2 tile rocky pier deck so doorways never sit unbridged over water.
				map.SetOpenGround(exit.X, exit.Y);
				var perp = new Vector2I(dir.Y, -dir.X);
				TryMarkOpenGroundIfBasin(map, exit + perp);
				if (makeRockyIslet)
				{
					TryMarkOpenGroundIfBasin(map, exit - perp);
				}
			}

			if (!makeRockyIslet) continue;
			// Add a slim partial rocky shelf along ~1 side of the perched room.
			var shelfSide = MapData.CardinalOffsets[rng.RandiRange(0, 3)];
			for (int rx = 0; rx < cluster.Map.Width; rx++)
			for (int rz = 0; rz < cluster.Map.Height; rz++)
			{
				if (cluster.Map.IsEmpty(rx, rz)) continue;
				TryMarkOpenGroundIfBasin(map, new Vector2I(pos.X + rx + shelfSide.X, pos.Y + rz + shelfSide.Y));
			}
		}
	}

	private static void CarveScenicShoreWalks(MapData map, RandomNumberGenerator rng)
	{
		// Convert a subset of Empty tiles right along the Basin perimeter into OpenGround rocky ledges.
		using var noise = new FastNoiseLite
		{
			Seed = unchecked((int)rng.Randi()),
			Frequency = 0.14f,
			NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth,
		};

		var shoreTiles = new List<Vector2I>();
		for (int x = 2; x < map.Width - 2; x++)
		for (int z = 2; z < map.Height - 2; z++)
		{
			if (!map.IsEmpty(x, z)) continue;
			bool touchesBasin = false;
			foreach (var d in MapData.CardinalOffsets)
			{
				if (map.IsBasin(x + d.X, z + d.Y))
				{
					touchesBasin = true;
					break;
				}
			}
			if (touchesBasin && noise.GetNoise2D(x, z) > -0.1f)
			{
				shoreTiles.Add(new(x, z));
			}
		}

		foreach (var t in shoreTiles)
		{
			map.SetOpenGround(t.X, t.Y);
		}
	}

	private static void TryMarkOpenGroundIfBasin(MapData map, Vector2I tile)
	{
		if (tile.X >= 1 && tile.X < map.Width - 1 && tile.Y >= 1 && tile.Y < map.Height - 1 && map.IsBasin(tile.X, tile.Y))
		{
			map.SetOpenGround(tile.X, tile.Y);
		}
	}

	private static int CountLakeOverlap(MapData rm, Vector2I pos, bool[,] lakeMask)
	{
		int w = lakeMask.GetLength(0), h = lakeMask.GetLength(1);
		int count = 0;
		for (int x = 0; x < rm.Width; x++)
		for (int z = 0; z < rm.Height; z++)
		{
			if (rm.IsEmpty(x, z)) continue;
			int mx = pos.X + x, mz = pos.Y + z;
			if (mx >= 0 && mx < w && mz >= 0 && mz < h && lakeMask[mx, mz])
			{
				count++;
			}
		}
		return count;
	}

	private static int CountShoreAdjacency(MapData rm, Vector2I pos, bool[,] lakeMask)
	{
		int w = lakeMask.GetLength(0), h = lakeMask.GetLength(1);
		int adj = 0;
		for (int x = 0; x < rm.Width; x++)
		for (int z = 0; z < rm.Height; z++)
		{
			if (rm.IsEmpty(x, z)) continue;
			foreach (var d in MapData.CardinalOffsets)
			{
				int nx = pos.X + x + d.X, nz = pos.Y + z + d.Y;
				if (nx >= 0 && nx < w && nz >= 0 && nz < h && lakeMask[nx, nz]) adj++;
			}
		}
		return adj;
	}

	private static int CountRoomTiles(MapData rm)
	{
		int count = 0;
		for (int x = 0; x < rm.Width; x++)
		for (int z = 0; z < rm.Height; z++)
		{
			if (!rm.IsEmpty(x, z)) count++;
		}
		return count;
	}

	private static Vector2 EstimateMaskCenter(bool[,] mask, MapData map)
	{
		Vector2 sum = Vector2.Zero;
		int count = 0;
		for (int x = 0; x < map.Width; x++)
		for (int z = 0; z < map.Height; z++)
		{
			if (!mask[x, z]) continue;
			sum += new Vector2(x, z);
			count++;
		}
		return count > 0 ? sum / count : new Vector2(map.Width * 0.5f, map.Height * 0.5f);
	}
}
