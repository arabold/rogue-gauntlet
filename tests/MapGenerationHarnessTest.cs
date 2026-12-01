namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>The map harness previews a realm's floor with the realm's plans or a floor profile from the production generator, and writes the world report.</summary>
[TestSuite, RequireGodotRuntime]
public class MapGenerationHarnessTest
{
	private const string Scene = "res://scenes/debug/maps/map_generation_harness.tscn";

	[TestCase]
	public async Task TheSelectedRealmAndProfileBuildAConnectedFloor()
	{
		using var runner = TestFactories.LoadScene(Scene);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		var harness = (MapGenerationHarness)runner.Scene();
		AssertString(harness.LastError).IsEmpty();
		// A realm other than the first: the floor holds the selected realm's rooms and corridors.
		harness.SelectRealm(1);
		harness.Regenerate();
		await TestFactories.AwaitPhysicsFrames(runner, 1);
		AssertString(harness.LastError).IsEmpty();
		AssertObject(harness.Generator.CurrentRealm).IsSame(harness.Realm);

		// Picking another floor profile previews a floor built from it. Every profile's floors are swept for their
		// contracts in GeneratedFloorSweepTest; here switch proves the picker reaches both basin profiles cleanly.
		AssertInt(harness.Profiles.Count).IsGreaterEqual(4);
		foreach (string suffix in new[] { "/underground_lake.tres", "/lava_islands.tres" })
		{
			int idx = System.Linq.Enumerable.Range(0, harness.Profiles.Count)
				.Single(i => harness.Profiles[i].Path.EndsWith(suffix));
			harness.SelectProfile(idx);
			harness.Regenerate();
			AssertString(harness.LastError).OverrideFailureMessage($"profile {harness.Profiles[idx].Path}: {harness.LastError}").IsEmpty();
			AssertObject(harness.Generator.Profile).IsSame(harness.Profiles[idx].Resource);
			AssertArray(TestFactories.ConnectivityFailures(harness.Generator).ToArray()).IsEmpty();
		}

		// The report button audits the generator's world and writes the report it names.
		harness.WriteWorldReport();
		AssertString(Godot.FileAccess.GetFileAsString(MapGenerationHarness.WorldReportPath)).StartsWith("# World report");
		AssertString(harness.Status.Text).StartsWith("World report: 0 gaps");
	}

	[TestCase]
	public async Task LargeBasinPreviewKeepsRoomsInBoundsAndNeverClipsNorthFloor()
	{
		using var runner = TestFactories.LoadScene(Scene);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		var harness = (MapGenerationHarness)runner.Scene();

		int cathedralIndex = System.Linq.Enumerable.Range(0, harness.Generator.Atlas.Realms.Length)
			.Single(i => harness.Generator.Atlas.Realms[i].Id == "cathedral");
		int lavaIndex = System.Linq.Enumerable.Range(0, harness.Profiles.Count)
			.Single(i => harness.Profiles[i].Path.EndsWith("/lava_islands.tres"));

		harness.SelectRealm(cathedralIndex);
		harness.SelectFloor(1);
		harness.SelectProfile(lavaIndex);
		harness.Seed = 35;
		harness.Regenerate();
		await TestFactories.AwaitPhysicsFrames(runner, 1);

		AssertString(harness.LastError).IsEmpty();
		var map = harness.Generator.Map;
		foreach (var room in harness.Generator.Floor.Rooms)
		{
			foreach (var tile in room.Tiles)
			{
				AssertBool(tile.X >= 1 && tile.X <= map.Width - 2 && tile.Y >= 1 && tile.Y <= map.Height - 2)
					.OverrideFailureMessage($"Room tile {tile} escaped playable interior")
					.IsTrue();
			}
		}

		var bounds = map.WorldBounds;
		var camPos = harness.PreviewCamera.Position;
		foreach (var corner in new Godot.Vector3[]
		{
			new(bounds.Position.X, -1.5f, bounds.Position.Y),
			new(bounds.End.X, -1.5f, bounds.Position.Y),
			new(bounds.Position.X, -1.5f, bounds.End.Y),
			new(bounds.End.X, -1.5f, bounds.End.Y),
		})
		{
			AssertFloat(camPos.DistanceTo(corner)).IsLess(harness.PreviewCamera.Far);
		}
	}

	[TestCase]
	public async Task PrepareUnsavedFloorMatchesHarnessPreviewSeedDepthAndProfile()
	{
		try
		{
			FloorProfile expectedProfile;
			ulong expectedFloorSeed;
			uint expectedDepth;
			int expectedRoomCount;
			uint runSeed = 4107;

			using (var harnessRunner = TestFactories.LoadScene(Scene))
			{
				await TestFactories.AwaitPhysicsFrames(harnessRunner, 2);
				var harness = (MapGenerationHarness)harnessRunner.Scene();

				int minesIndex = System.Linq.Enumerable.Range(0, harness.Generator.Atlas.Realms.Length)
					.Single(i => harness.Generator.Atlas.Realms[i].Id == "mines");
				int lakeIndex = System.Linq.Enumerable.Range(0, harness.Profiles.Count)
					.Single(i => harness.Profiles[i].Path.EndsWith("/underground_lake.tres"));

				harness.SelectRealm(minesIndex);
				harness.SelectFloor(2);
				harness.SelectProfile(lakeIndex);
				harness.Seed = runSeed;
				harness.Regenerate();
				await TestFactories.AwaitPhysicsFrames(harnessRunner, 1);

				AssertString(harness.LastError).IsEmpty();
				expectedProfile = harness.Profiles[lakeIndex].Resource;
				expectedDepth = (uint)harness.Generator.DungeonDepth;
				expectedFloorSeed = harness.Generator.Seed;
				expectedRoomCount = harness.Generator.Floor.Rooms.Count;
				AssertThat(harness.Generator.RunSeed).IsEqual((ulong)runSeed);
			}

			GameSession.Instance.PrepareUnsavedFloor(runSeed, expectedDepth, expectedProfile);
			var (levelRunner, level) = await TestFactories.LoadLevelScene();
			using var _ = levelRunner;
			GameSession.Instance.ConfigureLevel(level);
			level.Generate();
			await TestFactories.AwaitPhysicsFrames(levelRunner, 1);

			AssertThat(level.Depth).IsEqual(expectedDepth);
			AssertThat(level.MapGenerator.RunSeed).IsEqual((ulong)runSeed);
			AssertThat(level.MapGenerator.Seed).IsEqual(expectedFloorSeed);
			AssertObject(level.MapGenerator.CurrentProfile).IsSame(expectedProfile);
			AssertInt(level.Floor.Rooms.Count).IsEqual(expectedRoomCount);
			AssertArray(TestFactories.ConnectivityFailures(level.MapGenerator).ToArray()).IsEmpty();
		}
		finally
		{
			GameSession.Instance.ClearSession();
		}
	}
}