using System;
using System.Collections.Generic;
using Godot;

/// <summary>
/// Diablo-inspired open molten lava sea filled with spaced organic volcanic islands joined by straight bridges.
/// Two far-apart anchor islands host the arrival and descent stair shrines opening onto open-air terraces,
/// the larger interior islands carry perched cathedral rooms, and the remaining islands form open-air
/// combat arenas.
/// </summary>
[Tool]
[GlobalClass]
public partial class LavaIslandsLayout : RoomLayoutStrategy
{
	public override bool HoldsGauntlets => false;

	[Export(PropertyHint.Range, "4,12")] public int MinIslands { get; set; } = 6;
	[Export(PropertyHint.Range, "4,14")] public int MaxIslands { get; set; } = 9;
	[Export(PropertyHint.Range, "2,5")] public int MinIslandChannel { get; set; } = 2;
	[Export(PropertyHint.Range, "0,8")] public int MinPerchedRooms { get; set; } = 1;
	[Export(PropertyHint.Range, "0,8")] public int MaxPerchedRooms { get; set; } = 3;
	[Export(PropertyHint.Range, "1,4")] public int RoomBuffer { get; set; } = 2;

	/// <summary>Rooms tried on one island before it stays open ground.</summary>
	private const int RoomTries = 4;

	private sealed record IslandSpec(int Id, Vector2 Center, List<Vector2I> Tiles);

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

		int islandCount = rng.RandiRange(MinIslands, Mathf.Max(MinIslands, MaxIslands));
		var owner = BuildIslands(map, islandCount, rng, out var islands);

		// 1. Pick the farthest pair of islands as arrival and descent anchor islands.
		PickFarthestPair(islands, out int entranceIslandIdx, out int goalIslandIdx);
		var entranceIsland = islands[entranceIslandIdx];
		var goalIsland = islands[goalIslandIdx];

		// 2. Place entrance stair shrine on the arrival anchor island (before filling Basin so dilation works).
		var entrance = context.Pool.CreateEntrance(rng, CreateRoomOptions(context, isProgressionRoom: true, minDoorways: 1, maxDoorways: 2));
		if (!TryPlaceRoomOnIsland(map, entrance, entranceIsland, owner, rng, out var entrancePos))
		{
			entrance.Free();
			return false;
		}
		AddPlacement(map, plan, entrance, entrancePos);
		ExpandAnchorTerrace(map, entrance.Map, entrancePos, entranceIsland, owner, MinIslandChannel);

		// 3. Place goal/descent stair shrine on the opposite anchor island.
		var goal = CreateGoal(context, CreateRoomOptions(context, isProgressionRoom: true, minDoorways: 1, maxDoorways: 2));
		if (!TryPlaceRoomOnIsland(map, goal, goalIsland, owner, rng, out var goalPos))
		{
			goal.Free();
			return false;
		}
		AddPlacement(map, plan, goal, goalPos);
		ExpandAnchorTerrace(map, goal.Map, goalPos, goalIsland, owner, MinIslandChannel);

		// 4. Perch rooms on the largest remaining islands (first slot draws headline if present).
		var candidateIslands = new List<IslandSpec>();
		foreach (var isl in islands)
		{
			if (isl.Id == entranceIslandIdx || isl.Id == goalIslandIdx) continue;
			candidateIslands.Add(isl);
		}
		candidateIslands.Sort((a, b) => b.Tiles.Count.CompareTo(a.Tiles.Count));

		int perchedTarget = rng.RandiRange(MinPerchedRooms, Mathf.Max(MinPerchedRooms, MaxPerchedRooms));
		int perchedPlaced = 0;
		for (int i = 0; i < candidateIslands.Count && perchedPlaced < perchedTarget; i++)
		{
			var targetIsland = candidateIslands[i];
			// A room too large for this island may leave it to a smaller one.
			for (int fit = 0; fit < RoomTries; fit++)
			{
				var cluster = CreateBalancedRoom(context, uses, CreateRoomOptions(context, maxDoorways: 2));
				if (!TryPlaceRoomOnIsland(map, cluster, targetIsland, owner, rng, out var pos))
				{
					cluster.Free();
					continue;
				}
				AddPlacement(map, plan, cluster, pos);
				RecordRoomUse(uses, cluster);
				ExpandAnchorTerrace(map, cluster.Map, pos, targetIsland, owner, MinIslandChannel);
				perchedPlaced++;
				break;
			}
		}

		// 5. Realize OpenGround volcanic islands and fill every remaining interior tile with MapTile.Basin (lava sea).
		foreach (var isl in islands)
		{
			foreach (var t in isl.Tiles)
			{
				if (map.IsEmpty(t.X, t.Y))
				{
					map.SetOpenGround(t.X, t.Y);
				}
			}
		}

		for (int x = 1; x < map.Width - 1; x++)
		for (int z = 1; z < map.Height - 1; z++)
		{
			if (map.IsEmpty(x, z))
			{
				map.SetTile(x, z, MapTile.Basin);
			}
		}

		BasinTiling.Smooth(map);
		return true;
	}

	private int[,] BuildIslands(MapData map, int targetCount, RandomNumberGenerator rng, out List<IslandSpec> islands)
	{
		int w = map.Width;
		int h = map.Height;
		var owner = new int[w, h];
		for (int x = 0; x < w; x++)
		for (int z = 0; z < h; z++)
		{
			owner[x, z] = -1;
		}

		// Two anchor seeds near opposite corners/edges, followed by farthest-point spacing for interior islands.
		var centers = new List<Vector2>();
		int corner = rng.RandiRange(0, 3);
		float margin = 6.5f;
		var anchorA = new Vector2(
			(corner & 1) == 0 ? margin + rng.RandfRange(0f, 3f) : w - 1f - margin - rng.RandfRange(0f, 3f),
			(corner & 2) == 0 ? margin + rng.RandfRange(0f, 3f) : h - 1f - margin - rng.RandfRange(0f, 3f));
		var anchorB = new Vector2(
			(corner & 1) != 0 ? margin + rng.RandfRange(0f, 3f) : w - 1f - margin - rng.RandfRange(0f, 3f),
			(corner & 2) != 0 ? margin + rng.RandfRange(0f, 3f) : h - 1f - margin - rng.RandfRange(0f, 3f));
		centers.Add(anchorA);
		centers.Add(anchorB);

		const float minSeedSpacing = 8.2f;
		for (int i = 2; i < targetCount; i++)
		{
			Vector2 bestCandidate = Vector2.Zero;
			float bestScore = -1f;
			for (int sample = 0; sample < 48; sample++)
			{
				var c = new Vector2(rng.RandfRange(5.5f, w - 6.5f), rng.RandfRange(5.5f, h - 6.5f));
				float nearest = float.PositiveInfinity;
				foreach (var existing in centers)
				{
					nearest = Mathf.Min(nearest, c.DistanceTo(existing));
				}
				if (nearest >= minSeedSpacing && nearest > bestScore)
				{
					bestScore = nearest;
					bestCandidate = c;
				}
			}
			if (bestScore > 0f) centers.Add(bestCandidate);
		}

		using var noise = new FastNoiseLite
		{
			Seed = unchecked((int)rng.Randi()),
			Frequency = 0.16f,
			NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth,
		};

		islands = new List<IslandSpec>(centers.Count);
		for (int i = 0; i < centers.Count; i++)
		{
			var c = centers[i];
			bool isAnchor = i < 2;
			float baseRx = isAnchor ? rng.RandfRange(3.6f, 4.4f) : rng.RandfRange(2.4f, 4.1f);
			float baseRz = isAnchor ? rng.RandfRange(3.6f, 4.4f) : rng.RandfRange(2.4f, 4.1f);
			var tiles = new List<Vector2I>();

			int minX = Mathf.Max(2, Mathf.FloorToInt(c.X - baseRx - 2));
			int maxX = Mathf.Min(w - 3, Mathf.CeilToInt(c.X + baseRx + 2));
			int minZ = Mathf.Max(2, Mathf.FloorToInt(c.Y - baseRz - 2));
			int maxZ = Mathf.Min(h - 3, Mathf.CeilToInt(c.Y + baseRz + 2));

			for (int x = minX; x <= maxX; x++)
			for (int z = minZ; z <= maxZ; z++)
			{
				float dx = (x - c.X) / baseRx;
				float dz = (z - c.Y) / baseRz;
				float wobble = noise.GetNoise2D(x + i * 17f, z + i * 29f) * 0.34f;
				if (dx * dx + dz * dz <= 1.0f + wobble && CanClaimTileForIsland(owner, w, h, x, z, i, MinIslandChannel))
				{
					owner[x, z] = i;
					tiles.Add(new(x, z));
				}
			}

			// Guarantee each island has at least a solid 3x3 volcanic core around its seed.
			if (tiles.Count < 7)
			{
				int cx = Mathf.Clamp(Mathf.RoundToInt(c.X), 2, w - 3);
				int cz = Mathf.Clamp(Mathf.RoundToInt(c.Y), 2, h - 3);
				for (int dx = -1; dx <= 1; dx++)
				for (int dz = -1; dz <= 1; dz++)
				{
					int tx = cx + dx, tz = cz + dz;
					if (tx >= 2 && tx <= w - 3 && tz >= 2 && tz <= h - 3
						&& owner[tx, tz] < 0
						&& CanClaimTileForIsland(owner, w, h, tx, tz, i, MinIslandChannel))
					{
						owner[tx, tz] = i;
						tiles.Add(new(tx, tz));
					}
				}
			}

			islands.Add(new IslandSpec(i, c, tiles));
		}

		return owner;
	}

	private static bool CanClaimTileForIsland(int[,] owner, int w, int h, int x, int z, int islandId, int channelGap)
	{
		if (x < 2 || x >= w - 2 || z < 2 || z >= h - 2) return false;
		if (owner[x, z] >= 0 && owner[x, z] != islandId) return false;

		int minX = Mathf.Max(0, x - channelGap);
		int maxX = Mathf.Min(w - 1, x + channelGap);
		int minZ = Mathf.Max(0, z - channelGap);
		int maxZ = Mathf.Min(h - 1, z + channelGap);
		for (int nx = minX; nx <= maxX; nx++)
		for (int nz = minZ; nz <= maxZ; nz++)
		{
			int other = owner[nx, nz];
			if (other >= 0 && other != islandId) return false;
		}
		return true;
	}

	private static void PickFarthestPair(List<IslandSpec> islands, out int indexA, out int indexB)
	{
		indexA = 0;
		indexB = Math.Min(1, islands.Count - 1);
		float best = -1f;
		for (int i = 0; i < islands.Count; i++)
		for (int j = i + 1; j < islands.Count; j++)
		{
			float d = islands[i].Center.DistanceSquaredTo(islands[j].Center);
			if (d > best)
			{
				best = d;
				indexA = i;
				indexB = j;
			}
		}
	}

	private static bool[,] BuildBlockedByOtherIslands(int[,] owner, int w, int h, int islandId, int channelGap)
	{
		var blocked = new bool[w, h];
		for (int x = 0; x < w; x++)
		for (int z = 0; z < h; z++)
		{
			int other = owner[x, z];
			if (other < 0 || other == islandId) continue;
			int minX = Mathf.Max(0, x - channelGap);
			int maxX = Mathf.Min(w - 1, x + channelGap);
			int minZ = Mathf.Max(0, z - channelGap);
			int maxZ = Mathf.Min(h - 1, z + channelGap);
			for (int nx = minX; nx <= maxX; nx++)
			for (int nz = minZ; nz <= maxZ; nz++)
			{
				blocked[nx, nz] = true;
			}
		}
		return blocked;
	}

	private bool TryPlaceRoomOnIsland(
		MapData map,
		RoomCluster cluster,
		IslandSpec island,
		int[,] owner,
		RandomNumberGenerator rng,
		out Vector2I placement)
	{
		int w = map.Width;
		int h = map.Height;
		var blocked = BuildBlockedByOtherIslands(owner, w, h, island.Id, MinIslandChannel);
		var mapCenter = new Vector2(w * 0.5f, h * 0.5f);
		return TryFindBestPlacementAcrossRotations(
			map, cluster,
			rm => EnumerateIslandCandidates(map, rm, island),
			(pos, rm, connectors) =>
			{
				if (!AllExternalConnectorsPlayable(map, pos, connectors)) return float.NegativeInfinity;
				int ownedTiles = 0;
				for (int rx = 0; rx < rm.Width; rx++)
				for (int rz = 0; rz < rm.Height; rz++)
				{
					if (rm.IsEmpty(rx, rz)) continue;
					int mx = pos.X + rx, mz = pos.Y + rz;
					if (mx < 2 || mx >= w - 2 || mz < 2 || mz >= h - 2 || blocked[mx, mz]) return float.NegativeInfinity;
					if (owner[mx, mz] == island.Id) ownedTiles++;
				}
				if (ownedTiles == 0) return float.NegativeInfinity;

				// Score higher when connectors point out across the island or toward map center rather than wall-hugging edges.
				float dIsland = RectCenter(pos, rm).DistanceTo(island.Center);
				float facing = ScoreInwardConnectors(pos, rm, connectors, mapCenter);
				return ownedTiles * 4f - dIsland * 1.5f + facing * 2.5f + rng.RandfRange(0f, 1.5f);
			},
			scoreTolerance: 3f,
			buffer: RoomBuffer,
			rng: rng,
			out placement);
	}

	private static IEnumerable<Vector2I> EnumerateIslandCandidates(MapData map, MapData rm, IslandSpec island)
	{
		int minX = Mathf.Max(2, Mathf.FloorToInt(island.Center.X) - rm.Width - 2);
		int maxX = Mathf.Min(map.Width - rm.Width - 2, Mathf.CeilToInt(island.Center.X) + 2);
		int minZ = Mathf.Max(2, Mathf.FloorToInt(island.Center.Y) - rm.Height - 2);
		int maxZ = Mathf.Min(map.Height - rm.Height - 2, Mathf.CeilToInt(island.Center.Y) + 2);
		for (int x = minX; x <= maxX; x++)
		for (int z = minZ; z <= maxZ; z++)
		{
			yield return new Vector2I(x, z);
		}
	}

	private static void ExpandAnchorTerrace(
		MapData map,
		MapData rm,
		Vector2I placement,
		IslandSpec island,
		int[,] owner,
		int channelGap)
	{
		int w = map.Width;
		int h = map.Height;

		// Ensure tiles occupied by the room count as belonging to this island so connectors and adjacent aprons stay valid.
		for (int rx = 0; rx < rm.Width; rx++)
		for (int rz = 0; rz < rm.Height; rz++)
		{
			if (rm.IsEmpty(rx, rz)) continue;
			int mx = placement.X + rx, mz = placement.Y + rz;
			if (mx >= 0 && mx < w && mz >= 0 && mz < h && owner[mx, mz] < 0)
			{
				owner[mx, mz] = island.Id;
			}
		}

		// Open at least a 1-2 tile volcanic terrace outside every external doorway so shrines overlook open stone.
		foreach (var (tile, dir) in RoomCluster.GetExternalConnectors(rm))
		{
			var exit = placement + tile + dir;
			var perp = new Vector2I(dir.Y, -dir.X);
			Vector2I[] terrace = [exit, exit + dir, exit + perp, exit - perp];
			foreach (var p in terrace)
			{
				if (CanClaimTileForIsland(owner, w, h, p.X, p.Y, island.Id, channelGap)
					&& map.IsEmpty(p.X, p.Y))
				{
					owner[p.X, p.Y] = island.Id;
					island.Tiles.Add(p);
				}
			}
		}
	}
}
