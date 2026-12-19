namespace RogueGauntlet.Tests;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

/// <summary>
/// Runtime verification for open-basin floor generation: Mines Underground Lake (depths 16–20, including shop depth)
/// and Sanctum Lava Islands (depths 24–25, the gatekeeper floor on its own lava plan). Checks pinches, basin/bridge counts, connectivity, doorway clearance,
/// ground vs. flying ClearanceGrid walkability, open-basin discovery sightlines, and MapGenerationHarness loading.
/// </summary>
[TestSuite, RequireGodotRuntime]
public class BasinFloorTest
{
	private const string UndergroundLakeProfilePath = "res://scenes/levels/generators/floor_profiles/underground_lake.tres";
	private const string LavaIslandsProfilePath = "res://scenes/levels/generators/floor_profiles/lava_islands.tres";

	[TestCase]
	public async Task UndergroundLakeAndLavaIslandsSweepRealmsCleanly()
	{
		var lakeProfile = TestFactories.Load<FloorProfile>(UndergroundLakeProfilePath);
		var lavaProfile = TestFactories.Load<FloorProfile>(LavaIslandsProfilePath);
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var _ = runner;

		for (uint i = 0; i < 12; i++)
		{
			uint depth = 16u + (i % 5u); // Mines depths 16-20 (includes depth 16 shop!)
			ulong seed = 4100u + i;
			TestFactories.Regenerate(level, seed, depth, lakeProfile);
			AssertBasinFloorContracts(level, BasinKind.Lake, $"underground_lake seed={seed} depth={depth}");
		}

		for (uint i = 0; i < 12; i++)
		{
			uint depth = 24u + (i % 2u); // Sanctum depths 24-25; the Horned Demon's floor 25 builds its own lava plan
			ulong seed = 5200u + i;
			TestFactories.Regenerate(level, seed, depth, depth == 25 ? null : lavaProfile);
			AssertBasinFloorContracts(level, BasinKind.Lava, $"lava_islands seed={seed} depth={depth}");
		}
	}

	[TestCase]
	public async Task OpenBasinAffectsClearanceGridAndDiscoverySightlines()
	{
		var lakeProfile = TestFactories.Load<FloorProfile>(UndergroundLakeProfilePath);
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var _ = runner;

		TestFactories.Regenerate(level, 4107u, 17u, lakeProfile);

		var floor = level.Floor;
		var map = floor.Map;
		var ground = floor.Clearance;
		var flying = floor.AirClearance;

		Vector2I? centerBasinTile = null;
		Vector2I? bridgeTile = null;
		Vector2I? shorePairA = null;
		Vector2I? shorePairB = null;
		Vector3? cornerHeadlandWorld = null;

		for (int x = 1; x < map.Width - 1; x++)
		for (int z = 1; z < map.Height - 1; z++)
		{
			if (map.IsBasin(x, z))
			{
				var piece = BasinTiling.ResolveLiquidPiece(map, x, z).Kind;
				if (piece == BasinPieceKind.Center)
				{
					centerBasinTile ??= new Vector2I(x, z);
				}
				else if (piece == BasinPieceKind.Corner && cornerHeadlandWorld == null)
				{
					int landX = !BasinTiling.HasLiquid(map, x - 1, z) && map.IsCorridor(x - 1, z) ? -1
						: !BasinTiling.HasLiquid(map, x + 1, z) && map.IsCorridor(x + 1, z) ? 1 : 0;
					int landZ = !BasinTiling.HasLiquid(map, x, z - 1) && map.IsCorridor(x, z - 1) ? -1
						: !BasinTiling.HasLiquid(map, x, z + 1) && map.IsCorridor(x, z + 1) ? 1 : 0;
					if (landX != 0 && landZ != 0)
					{
						cornerHeadlandWorld = (Vector3)map.TileToWorld(x, z) + new Vector3(landX * 1.45f, 0f, landZ * 1.45f);
					}
				}
				if (shorePairA == null)
				{
					foreach (var dir in MapData.CardinalOffsets)
					{
						var shore = new Vector2I(x, z) + dir;
						if (map.IsWithinBounds(shore.X, shore.Y) && map.IsCorridor(shore.X, shore.Y))
						{
							shorePairA = shore;
							shorePairB = new Vector2I(x, z);
							break;
						}
					}
				}
			}
			else if (map.IsBridge(x, z))
			{
				bridgeTile ??= new Vector2I(x, z);
			}
		}

		AssertBool(centerBasinTile.HasValue).IsTrue();
		AssertBool(cornerHeadlandWorld.HasValue).IsTrue();
		AssertBool(bridgeTile.HasValue).IsTrue();
		AssertBool(shorePairA.HasValue && shorePairB.HasValue).IsTrue();

		// Deep water blocks ground actors while flyers pass over; bridges and dry shore corner headlands are ground-traversable.
		Vector3 basinWorld = map.TileToWorld(centerBasinTile.Value);
		Vector3 bridgeWorld = map.TileToWorld(bridgeTile.Value);
		AssertFloat(ground.ClearanceAt(ground.CellAt(basinWorld))).IsLessEqual(0f);
		AssertFloat(flying.ClearanceAt(flying.CellAt(basinWorld))).IsGreaterEqual(0.4f);
		AssertFloat(ground.ClearanceAt(ground.CellAt(bridgeWorld))).IsGreaterEqual(0.4f);
		AssertFloat(ground.ClearanceAt(ground.CellAt(cornerHeadlandWorld.Value))).IsGreaterEqual(0.4f);

		// Open basin allows sightlines directly from shore onto water/lava.
		AssertBool(level.Discovery.CanSeeAcross(shorePairA.Value, shorePairB.Value)).IsTrue();
	}

	/// <summary>
	/// Lava spits blobs only out of open lava the hero has explored, never next to a shore or bridge, and keeps at most its
	/// cap of blobs, and so of lights, in flight.
	/// </summary>
	[TestCase]
	public async Task LavaEruptsFromExploredOpenLavaWithinItsLightBudget()
	{
		var lavaProfile = TestFactories.Load<FloorProfile>(LavaIslandsProfilePath);
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var _ = runner;
		TestFactories.Regenerate(level, 5200u, 24u, lavaProfile);

		var map = level.Floor.Map;
		var lava = level.MapGenerator.FloorContent.GetNode<LavaEruptions>("LavaEruptions");
		var sites = lava.Sites;
		AssertInt(sites.Count).OverrideFailureMessage("The lava lake has no open lava to erupt from.").IsGreater(0);
		AssertArray(sites.Where(site => !IsOpenLava(map, site)).ToArray())
			.OverrideFailureMessage("An eruption site borders a shore or bridge.").IsEmpty();
		// Erupting as often as it may packs every launch against the cap and keeps the waits short.
		lava.MinInterval = lava.MaxInterval = .1f;
		lava.Initialize([.. sites], level.Seed);

		Vector3 view = sites[sites.Count / 2];
		var camera = TestFactories.AddToSceneTree(new Camera3D { Current = true, PhysicsInterpolationMode = Node.PhysicsInterpolationModeEnum.Off });
		camera.LookAtFromPosition(view + new Vector3(0, 12, 9), view);

		var blobs = new HashSet<(ulong Id, Vector3 Launch)>();
		var strays = new List<Vector3>();
		int mostInFlight = 0;
		bool Watch(int wanted)
		{
			var flying = lava.GetChildren().OfType<LavaEruption>().ToList();
			mostInFlight = Mathf.Max(mostInFlight, flying.Count);
			foreach (var blob in flying)
			{
				if (!blobs.Add((blob.GetInstanceId(), blob.GlobalPosition))) continue;
				if (!IsOpenLava(map, blob.GlobalPosition)) strays.Add(blob.GlobalPosition);
				if (!IsOpenLava(map, blob.Landing)) strays.Add(blob.Landing);
			}
			return blobs.Count >= wanted;
		}

		// The fog still hides the lake: it lies still.
		ulong fogged = Engine.GetPhysicsFrames() + (ulong)Engine.PhysicsTicksPerSecond;
		await TestFactories.AwaitPhysicsUntil(runner, () => Watch(1) || Engine.GetPhysicsFrames() >= fogged);
		AssertInt(blobs.Count).OverrideFailureMessage("Lava erupted under the fog.").IsEqual(0);

		level.Discovery.RevealAll();
		await TestFactories.AwaitPhysicsUntil(runner, () => Watch(4), 10);
		AssertArray(strays.ToArray()).OverrideFailureMessage("A blob left or landed off open lava.").IsEmpty();
		AssertInt(mostInFlight).OverrideFailureMessage("More blobs, and lights, flew at once than the cap allows.")
			.IsLessEqual(lava.MaxLive);
	}

	/// <summary>Whether <paramref name="point"/> lies in a lava tile ringed by lava on all eight sides.</summary>
	private static bool IsOpenLava(MapData map, Vector3 point)
	{
		Vector2I tile = map.WorldToTile(point);
		for (int x = -1; x <= 1; x++)
		for (int z = -1; z <= 1; z++)
			if (!map.IsWithinBounds(tile.X + x, tile.Y + z) || !map.IsBasin(tile.X + x, tile.Y + z)) return false;
		return true;
	}

	/// <summary>
	/// The shore's island floor never meets the realm's corridor floor across an open edge, so the corners and gaps the
	/// shore walk left show no dark seam; only a one-wide tunnel leaving the shore keeps the corridor floor.
	/// </summary>
	private static void AssertShoreFloorSeams(MapGenerator generator, MapData map, string label)
	{
		var grid = generator.FloorGridMap;
		var island = generator.CurrentProfile.Basin.IslandFloor.Large.Keys.Select(grid.MeshLibrary.FindItemByName).ToHashSet();
		bool IsIsland(Vector2I tile) => island.Contains(grid.GetCellItem(map.TileToWorld(tile.X, tile.Y)));
		bool IsTunnel(Vector2I tile) =>
			(map.HasWallToward(tile.X, tile.Y, Vector2I.Left) && map.HasWallToward(tile.X, tile.Y, Vector2I.Right))
			|| (map.HasWallToward(tile.X, tile.Y, Vector2I.Up) && map.HasWallToward(tile.X, tile.Y, Vector2I.Down));

		int shore = 0;
		for (int x = 0; x < map.Width; x++)
		for (int z = 0; z < map.Height; z++)
		{
			var tile = new Vector2I(x, z);
			if (!map.IsCorridor(x, z)) continue;
			if (!IsIsland(tile))
			{
				AssertBool(map.IsOpenGround(x, z)).OverrideFailureMessage($"{label}: open shore ground {tile} has corridor floor").IsFalse();
				continue;
			}
			shore++;
			AssertBool(map.IsWalledCorridor(x, z) && IsTunnel(tile))
				.OverrideFailureMessage($"{label}: one-wide tunnel {tile} took the shore's floor").IsFalse();
			foreach (var direction in MapData.CardinalOffsets)
			{
				var next = tile + direction;
				if (!map.IsWithinBounds(next.X, next.Y) || !map.IsCorridor(next.X, next.Y) || IsIsland(next)
					|| map.HasWallToward(x, z, direction)) continue;
				AssertBool(IsTunnel(next))
					.OverrideFailureMessage($"{label}: corridor floor at {next} meets the shore's floor at {tile} across an open edge")
					.IsTrue();
			}
		}
		AssertInt(shore).OverrideFailureMessage($"{label}: no shore floor laid").IsGreater(0);
	}

	private static void AssertBasinFloorContracts(Level level, BasinKind expectedKind, string label)
	{
		var generator = level.MapGenerator;
		var floor = level.Floor;
		var map = floor.Map;

		AssertBool(floor.BasinKind == expectedKind).OverrideFailureMessage($"{label}: expected {expectedKind}").IsTrue();
		AssertArray(TestFactories.ConnectivityFailures(generator).ToArray())
			.OverrideFailureMessage($"{label}: connectivity failure")
			.IsEmpty();
		AssertBool(floor.Rooms.Count >= 2).OverrideFailureMessage($"{label}: too few rooms").IsTrue();
		AssertBool(floor.Arrival != null).OverrideFailureMessage($"{label}: missing arrival").IsTrue();
		AssertBool(floor.Descent != null).OverrideFailureMessage($"{label}: missing descent").IsTrue();
		AssertBool(floor.StairLandings.Count > 0).OverrideFailureMessage($"{label}: missing stair landings").IsTrue();
		AssertBool(floor.StairLandings.All(floor.IsReachable)).OverrideFailureMessage($"{label}: stair landing unreachable").IsTrue();

		int basinCount = 0;
		int bridgeCount = 0;
		for (int x = 0; x < map.Width; x++)
		for (int z = 0; z < map.Height; z++)
		{
			if (map.IsBasin(x, z))
			{
				basinCount++;
				AssertBool(BasinTiling.IsPinched(map, x, z))
					.OverrideFailureMessage($"{label}: pinched basin tile at ({x}, {z})")
					.IsFalse();
			}
			if (map.IsBridge(x, z))
			{
				bridgeCount++;
				Vector3I cell = map.TileToWorld(x, z);
				AssertInt(generator.FloorGridMap.GetCellItem(cell))
					.OverrideFailureMessage($"{label}: missing bridge cell at ({x}, {z})")
					.IsGreaterEqual(0);
			}
		}

		AssertInt(basinCount).OverrideFailureMessage($"{label}: no basin tiles generated").IsGreater(0);
		AssertInt(bridgeCount).OverrideFailureMessage($"{label}: no bridge tiles generated").IsGreater(0);
		AssertShoreFloorSeams(generator, map, label);

		// Every open connector must exit onto a walkable corridor (or open ground dock / bridge), never onto unbridged basin.
		foreach (var room in floor.Rooms)
		{
			foreach (var conn in room.ConnectorTiles)
			{
				foreach (var dir in MapData.CardinalOffsets)
				{
					if (!map.IsConnectorOpenToward(conn.X, conn.Y, dir)) continue;
					var exit = conn + dir;
					AssertBool(map.IsWithinBounds(exit.X, exit.Y) && map.IsWalkable(exit.X, exit.Y))
						.OverrideFailureMessage($"{label}: connector {conn}->{dir} opens onto non-walkable {map.Tiles[exit.X, exit.Y]}")
						.IsTrue();
				}
			}
		}
	}
}
