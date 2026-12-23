// Godot vectors are managed value types; these tests never construct engine objects.
#pragma warning disable GdUnit0501
namespace RogueGauntlet.Tests;

using System.Linq;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>Pure C# invariants for MapTile.Basin wall rules, BasinTiling pinch smoothing, and liquid/bridge resolution.</summary>
[TestSuite]
public class BasinTilingTest
{
	private static MapData NewBasinMap(int width, int height)
	{
		var map = new MapData(width, height);
		map.ResetToBorderedEmpty();
		return map;
	}

	[TestCase]
	public void BasinWallVisibilityAndWalkabilityContract()
	{
		var map = NewBasinMap(7, 7);
		map.SetOpenGround(2, 3);
		map.SetTile(3, 3, MapTile.Basin);
		map.SetTile(4, 3, MapTile.Room);
		map.SetConnector(3, 4, [Vector2I.Up]);

		// Corridor/OpenGround <-> Basin is open (no wall), explorable, and flying-only over open basin.
		AssertBool(map.HasWallToward(2, 3, Vector2I.Right)).IsFalse();
		AssertBool(map.HasWallToward(3, 3, Vector2I.Left)).IsFalse();
		AssertBool(map.IsExplorable(3, 3)).IsTrue();
		AssertBool(map.IsOpen(3, 3, flying: false)).IsFalse();
		AssertBool(map.IsOpen(3, 3, flying: true)).IsTrue();

		// Room <-> Basin and Connector <-> Basin are walled; Basin <-> Empty is walled.
		AssertBool(map.HasWallToward(3, 3, Vector2I.Right)).IsTrue();
		AssertBool(map.HasWallToward(4, 3, Vector2I.Left)).IsTrue();
		AssertBool(map.HasWallToward(3, 4, Vector2I.Up)).IsTrue();
		AssertBool(map.HasWallToward(3, 3, Vector2I.Down)).IsTrue();
		AssertBool(map.HasWallToward(3, 3, Vector2I.Up)).IsTrue();

		// Converting a basin tile into a bridge makes it walkable ground while keeping HasLiquid true.
		map.SetTile(3, 3, MapTile.Bridge);
		AssertBool(map.IsBridge(3, 3)).IsTrue();
		AssertBool(map.IsBasin(3, 3)).IsFalse();
		AssertBool(map.IsCorridor(3, 3)).IsFalse();
		AssertBool(map.IsPassage(3, 3)).IsTrue();
		AssertBool(map.IsWalkable(3, 3)).IsTrue();
		AssertBool(BasinTiling.HasLiquid(map, 3, 3)).IsTrue();

		// Bridge <-> Corridor is open, Bridge <-> Room is walled, Bridge <-> Connector opens only on sanctioned sides.
		AssertBool(map.HasWallToward(3, 3, Vector2I.Left)).IsFalse();
		AssertBool(map.HasWallToward(3, 3, Vector2I.Right)).IsTrue();
		AssertBool(map.HasWallToward(4, 3, Vector2I.Left)).IsTrue();
		AssertBool(map.HasWallToward(3, 4, Vector2I.Up)).IsFalse();
		AssertBool(map.HasWallToward(3, 3, Vector2I.Down)).IsFalse();
		map.SetConnector(3, 2, [Vector2I.Left]);
		AssertBool(map.HasWallToward(3, 2, Vector2I.Down)).IsTrue();
		AssertBool(map.HasWallToward(3, 3, Vector2I.Up)).IsTrue();
		map.SetTile(3, 2, MapTile.Basin);
		AssertBool(map.HasWallToward(3, 3, Vector2I.Up)).IsFalse();
		AssertBool(map.HasWallToward(3, 2, Vector2I.Down)).IsFalse();
	}

	[TestCase]
	public void SmoothRemovesIsolatedPuddlesAndDiagonalPinchesWithoutBreakingWalkability()
	{
		var map = NewBasinMap(9, 9);
		// Isolated 1-tile puddle surrounded by OpenGround -> promoted to OpenGround.
		for (int x = 1; x <= 3; x++)
		for (int z = 1; z <= 3; z++)
		{
			map.SetOpenGround(x, z);
		}
		map.SetTile(2, 2, MapTile.Basin);

		// Diagonal pinch: plus-shaped basin where (6,4) touches two diagonal OpenGround tips.
		for (int x = 5; x <= 7; x++)
		for (int z = 4; z <= 7; z++)
		{
			map.SetOpenGround(x, z);
		}
		map.SetTile(6, 5, MapTile.Basin);
		map.SetTile(5, 5, MapTile.Basin);
		map.SetTile(7, 5, MapTile.Basin);
		map.SetTile(6, 4, MapTile.Basin);
		map.SetTile(6, 6, MapTile.Basin);
		AssertBool(BasinTiling.IsPinched(map, 6, 5)).IsTrue();

		BasinTiling.Smooth(map);

		// Isolated puddle promoted cleanly; no remaining basin tile is pinched.
		AssertBool(map.IsOpenGround(2, 2)).IsTrue();
		for (int x = 1; x < map.Width - 1; x++)
		for (int z = 1; z < map.Height - 1; z++)
		{
			if (map.IsBasin(x, z))
			{
				AssertBool(BasinTiling.IsPinched(map, x, z)).IsFalse();
			}
		}

		// Every OpenGround tile on the perimeter stays connected.
		var reached = AccessSolutionValidator.Reachable(map, new Vector2I(1, 1), new System.Collections.Generic.HashSet<Vector2I>());
		AssertBool(reached.Contains(new Vector2I(3, 3))).IsTrue();
	}

	[TestCase]
	public void ResolvesAllLiquidPiecesAndOrientations()
	{
		var map = NewBasinMap(9, 9);
		// 3x3 basin pool from (2,2)..(4,4) minus diagonal (2,2) protruding? Let's test 3x3 pool first:
		for (int x = 2; x <= 4; x++)
		for (int z = 2; z <= 4; z++)
		{
			map.SetTile(x, z, MapTile.Basin);
		}
		AssertLiquid(map, 3, 3, BasinPieceKind.Center, 0f);
		AssertLiquid(map, 3, 2, BasinPieceKind.Edge, 0f);
		AssertLiquid(map, 4, 3, BasinPieceKind.Edge, -90f);
		AssertLiquid(map, 3, 4, BasinPieceKind.Edge, 180f);
		AssertLiquid(map, 2, 3, BasinPieceKind.Edge, 90f);
		AssertLiquid(map, 2, 2, BasinPieceKind.Corner, 0f);
		AssertLiquid(map, 4, 2, BasinPieceKind.Corner, -90f);
		AssertLiquid(map, 4, 4, BasinPieceKind.Corner, 180f);
		AssertLiquid(map, 2, 4, BasinPieceKind.Corner, 90f);

		// InnerCorner: fill 3x3 around (3,3) except one diagonal corner.
		var icMap = NewBasinMap(7, 7);
		for (int x = 2; x <= 4; x++)
		for (int z = 2; z <= 4; z++)
		{
			icMap.SetTile(x, z, MapTile.Basin);
		}
		icMap.SetOpenGround(2, 2);
		AssertLiquid(icMap, 3, 3, BasinPieceKind.InnerCorner, 0f);
		icMap.SetTile(2, 2, MapTile.Basin);
		icMap.SetOpenGround(4, 2);
		AssertLiquid(icMap, 3, 3, BasinPieceKind.InnerCorner, -90f);
		icMap.SetTile(4, 2, MapTile.Basin);
		icMap.SetOpenGround(4, 4);
		AssertLiquid(icMap, 3, 3, BasinPieceKind.InnerCorner, 180f);
		icMap.SetTile(4, 4, MapTile.Basin);
		icMap.SetOpenGround(2, 4);
		AssertLiquid(icMap, 3, 3, BasinPieceKind.InnerCorner, 90f);

		// Runners & RunnerEnds.
		var runnerMap = NewBasinMap(9, 9);
		runnerMap.SetTile(2, 2, MapTile.Basin);
		runnerMap.SetTile(3, 2, MapTile.Basin);
		runnerMap.SetTile(4, 2, MapTile.Basin);
		AssertLiquid(runnerMap, 2, 2, BasinPieceKind.RunnerEnd, 0f);
		AssertLiquid(runnerMap, 3, 2, BasinPieceKind.Runner, 0f);
		AssertLiquid(runnerMap, 4, 2, BasinPieceKind.RunnerEnd, 180f);

		var vRunnerMap = NewBasinMap(9, 9);
		vRunnerMap.SetTile(4, 2, MapTile.Basin);
		vRunnerMap.SetTile(4, 3, MapTile.Basin);
		vRunnerMap.SetTile(4, 4, MapTile.Basin);
		AssertLiquid(vRunnerMap, 4, 2, BasinPieceKind.RunnerEnd, -90f);
		AssertLiquid(vRunnerMap, 4, 3, BasinPieceKind.Runner, 90f);
		AssertLiquid(vRunnerMap, 4, 4, BasinPieceKind.RunnerEnd, 90f);
	}

	[TestCase]
	public void ResolvesAllBridgePiecesAndOrientations()
	{
		// Single East-West span between OpenGround banks.
		var singleMap = NewBasinMap(7, 7);
		singleMap.SetTile(3, 2, MapTile.Basin);
		singleMap.SetTile(3, 4, MapTile.Basin);
		singleMap.SetOpenGround(2, 3);
		singleMap.SetOpenGround(4, 3);
		singleMap.SetTile(3, 3, MapTile.Bridge);
		AssertBridge(singleMap, 3, 3, BridgePieceKind.Single, 0f);
		AssertInt(GridTurns.FromDegrees(0f)).IsEqual(GridTurns.Turn0);
		AssertInt(GridTurns.FromDegrees(90f)).IsEqual(GridTurns.Turn90);
		AssertInt(GridTurns.FromDegrees(180f)).IsEqual(GridTurns.Turn180);
		AssertInt(GridTurns.FromDegrees(-90f)).IsEqual(GridTurns.Turn270);

		// Horizontal End + Straight + End.
		var hMap = NewBasinMap(9, 7);
		hMap.SetOpenGround(1, 3);
		hMap.SetTile(2, 3, MapTile.Bridge);
		hMap.SetTile(3, 3, MapTile.Bridge);
		hMap.SetTile(4, 3, MapTile.Bridge);
		hMap.SetOpenGround(5, 3);
		AssertBridge(hMap, 2, 3, BridgePieceKind.End, 0f);
		AssertBridge(hMap, 3, 3, BridgePieceKind.Straight, 0f);
		AssertBridge(hMap, 4, 3, BridgePieceKind.End, 180f);

		// Vertical End + Straight + End.
		var vMap = NewBasinMap(7, 9);
		vMap.SetOpenGround(3, 1);
		vMap.SetTile(3, 2, MapTile.Bridge);
		vMap.SetTile(3, 3, MapTile.Bridge);
		vMap.SetTile(3, 4, MapTile.Bridge);
		vMap.SetOpenGround(3, 5);
		AssertBridge(vMap, 3, 2, BridgePieceKind.End, -90f);
		AssertBridge(vMap, 3, 3, BridgePieceKind.Straight, 90f);
		AssertBridge(vMap, 3, 4, BridgePieceKind.End, 90f);

		// Turn, Tee, Cross.
		var turnMap = NewBasinMap(7, 7);
		turnMap.SetTile(3, 3, MapTile.Bridge);
		turnMap.SetTile(2, 3, MapTile.Bridge);
		turnMap.SetTile(3, 2, MapTile.Bridge);
		AssertBridge(turnMap, 3, 3, BridgePieceKind.Turn, 0f);

		var teeMap = NewBasinMap(7, 7);
		teeMap.SetTile(3, 3, MapTile.Bridge);
		teeMap.SetTile(2, 3, MapTile.Bridge);
		teeMap.SetTile(4, 3, MapTile.Bridge);
		teeMap.SetTile(3, 2, MapTile.Bridge);
		AssertBridge(teeMap, 3, 3, BridgePieceKind.Tee, 0f);

		var crossMap = NewBasinMap(7, 7);
		crossMap.SetTile(3, 3, MapTile.Bridge);
		crossMap.SetTile(2, 3, MapTile.Bridge);
		crossMap.SetTile(4, 3, MapTile.Bridge);
		crossMap.SetTile(3, 2, MapTile.Bridge);
		crossMap.SetTile(3, 4, MapTile.Bridge);
		AssertBridge(crossMap, 3, 3, BridgePieceKind.Cross, 0f);
	}

	/// <summary>
	/// The sealed link between two rooms of a group stays closed from both sides, whatever a basin floor lays beside it
	/// afterwards; one open side would let the descent be reached around a gatekeeper.
	/// </summary>
	[TestCase]
	public void SealedLinkStaysClosedToBasinBridgeAndOpenGroundLaidBesideIt()
	{
		var map = NewBasinMap(5, 5);
		Vector2I link = new(2, 2), beside = new(3, 2);
		map.SetTile(link.X, link.Y, MapTile.Corridor);
		map.SealCorridorEdge(link, Vector2I.Right);

		// The orders smoothing and routing lay tiles in: filled, eroded, promoted, refilled with rock and tunneled.
		MapTile?[] laid = [MapTile.Basin, MapTile.Bridge, MapTile.Basin, null, MapTile.Basin, MapTile.Empty, MapTile.Corridor];
		for (int step = 0; step < laid.Length; step++)
		{
			if (laid[step] is MapTile tile) map.SetTile(beside.X, beside.Y, tile);
			else map.SetOpenGround(beside.X, beside.Y);
			string label = $"step {step}: {laid[step]?.ToString() ?? "open ground"}";
			AssertBool(map.HasWallToward(link.X, link.Y, Vector2I.Right)).OverrideFailureMessage($"{label} opens the link outward.").IsTrue();
			if (!map.IsExplorable(beside.X, beside.Y)) continue;
			AssertBool(map.HasWallToward(beside.X, beside.Y, Vector2I.Left)).OverrideFailureMessage($"{label} opens into the link.").IsTrue();
		}
	}

	[TestCase]
	public void ShoreFloorReachesUnwalledCornersButStopsAtSealedEdgesAndTunnels()
	{
		// z  x: 0 1 2 3 4 5 6 7 8 9 10 11
		// 1       ~ ~ ~
		// 2       o o o c c t t b b
		// 3       s s . c c     b b
		// 4       s s
		// ~ water, o the shore walk's open ground, c a corner its routed corridors filled, t a one-wide tunnel leaving
		// it, b ground beyond the tunnel, s a passage sealed off from the shore by a partition edge.
		var map = NewBasinMap(12, 7);
		for (int x = 2; x <= 4; x++)
		{
			map.SetTile(x, 1, MapTile.Basin);
			map.SetOpenGround(x, 2);
		}
		Vector2I[] corner = [new(5, 2), new(6, 2), new(5, 3), new(6, 3)];
		Vector2I[] tunnel = [new(7, 2), new(8, 2)];
		Vector2I[] beyond = [new(9, 2), new(10, 2), new(9, 3), new(10, 3)];
		Vector2I[] sealedOff = [new(2, 3), new(3, 3), new(2, 4), new(3, 4)];
		foreach (var tile in corner.Concat(tunnel).Concat(beyond).Concat(sealedOff)) map.SetTile(tile.X, tile.Y, MapTile.Corridor);
		map.SealCorridorEdge(new Vector2I(2, 2), Vector2I.Down);
		map.SealCorridorEdge(new Vector2I(3, 2), Vector2I.Down);

		var shore = BasinTiling.ShoreCorridors(map);

		AssertArray(shore.OrderBy(tile => tile.X).ThenBy(tile => tile.Y).ToArray())
			.IsEqual(new Vector2I[] { new(2, 2), new(3, 2), new(4, 2), new(5, 2), new(5, 3), new(6, 2), new(6, 3) });
	}

	private static void AssertLiquid(MapData map, int x, int z, BasinPieceKind expectedKind, float expectedDeg)
	{
		var (kind, deg) = BasinTiling.ResolveLiquidPiece(map, x, z);
		AssertBool(kind == expectedKind).IsTrue();
		AssertInt(GridTurns.FromDegrees(deg)).IsEqual(GridTurns.FromDegrees(expectedDeg));
	}

	private static void AssertBridge(MapData map, int x, int z, BridgePieceKind expectedKind, float expectedDeg)
	{
		var (kind, deg) = BasinTiling.ResolveBridgePiece(map, x, z);
		AssertBool(kind == expectedKind).IsTrue();
		AssertInt(GridTurns.FromDegrees(deg)).IsEqual(GridTurns.FromDegrees(expectedDeg));
	}
}