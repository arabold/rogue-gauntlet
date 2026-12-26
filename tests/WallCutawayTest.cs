namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>The walls that hide the hero come down and stand again: which ones, for how long, and what goes with them.</summary>
[TestSuite]
[RequireGodotRuntime]
public class WallCutawayTest
{
	/// <summary>Longer than a wall takes to sink or rise.</summary>
	private const float Settled = .6f;

	/// <summary>
	/// A doorway comes down over its whole width with the door closed or open, a secret one breaks like the wall it
	/// passes for until it is found, and the debug switch stands everything up again at once.
	/// </summary>
	[TestCase]
	public async Task ADoorwayComesDownWholeAndKeepsItsSecret()
	{
		var (runner, level) = await TestFactories.LoadLevel(TestFactories.ProfileWithSecrets(1));
		using var scope = runner;
		level.Generate();
		TestFactories.RemoveFloorMonsters(level);
		var stage = new Stage(level);
		var door = level.Floor.Doors.First(pair => pair.Door.Secret?.IsSecret == true).Door;
		Vector3 along = door.GlobalBasis.X.Normalized() * 1.9f, center = door.GlobalPosition;
		Vector3[] across = [center - along, center, center + along];
		try
		{
			await stage.StandBehind(runner, center, door.GlobalBasis.Z);
			AssertBool(across.All(point => stage.Cutaway.AmountAt(point) > .9f)).OverrideFailureMessage("The hidden door stands").IsTrue();
			AssertBool(across.All(stage.Cutaway.IsStoneAt)).OverrideFailureMessage("The broken disguise has no stone").IsTrue();

			door.Secret.Restore(true);
			await TestFactories.AwaitPhysicsFrames(runner, 2);
			AssertFloat(stage.Cutaway.AmountAt(center)).IsGreater(.9f);
			AssertBool(stage.Cutaway.IsStoneAt(center)).OverrideFailureMessage("A found door breaks like a wall").IsFalse();

			door.IsOpen = true;
			SignalBus.EmitDoorOpened(door); // Takes the leaf out of the wall mask, so only the frame is left to cut.
			await TestFactories.AwaitPhysicsSeconds(runner, Settled);
			AssertBool(across.All(point => stage.Cutaway.AmountAt(point) > .9f)).OverrideFailureMessage("The open door's lintel stands").IsTrue();

			GameDebug.WallCutawayEnabled = false;
			await TestFactories.AwaitPhysicsFrames(runner, 2);
			AssertFloat(stage.Cutaway.AmountAt(center)).IsEqual(0);
			GameDebug.WallCutawayEnabled = true;
			await TestFactories.AwaitPhysicsSeconds(runner, Settled);
			AssertFloat(stage.Cutaway.AmountAt(center)).IsGreater(.9f);

			// In front of the wall, toward the camera, nothing hides the hero.
			await stage.StandBehind(runner, center - door.GlobalBasis.Z.Normalized() * 8, door.GlobalBasis.Z);
			AssertFloat(stage.Cutaway.AmountAt(center)).IsEqual(0);
		}
		finally
		{
			GameDebug.WallCutawayEnabled = true;
		}
	}

	/// <summary>Partitions a room places as props come down too, and a wall's sconce goes out of view with it.</summary>
	[TestCase]
	public async Task PartitionsComeDownAndFlamesGoWithTheirWall()
	{
		using var pool = (RoomPool)TestFactories.RoomPool().Duplicate();
		pool.Rooms = [.. new[] { "partitioned_depot", "chapel" }.Select(id => TestFactories.Load<RoomType>($"res://scenes/levels/rooms/room_types/{id}.tres"))];
		var profile = TestFactories.CreateFloorProfile();
		var (runner, level) = await TestFactories.LoadLevel(profile, pool);
		using var scope = runner;
		// A small floor may draw chapels only, so take the first seed whose floor has both a partition and a sconce.
		ulong seed = 0;
		do TestFactories.Regenerate(level, ++seed, 1, profile);
		while (seed < 10 && (level.Floor.Partitions.Count == 0
			|| !level.Floor.LightFixtures.Any(fixture => fixture.SceneFilePath.EndsWith("sconce_lit.tscn"))));
		TestFactories.RemoveFloorMonsters(level);
		var stage = new Stage(level);

		var partition = level.Floor.Partitions[0];
		Vector2 middle = partition.Aggregate(Vector2.Zero, (sum, point) => sum + point) / partition.Length;
		var bounds = partition.Aggregate(new Rect2(middle, Vector2.Zero), (rect, point) => rect.Expand(point));
		var wall = new Vector3(middle.X, 0, middle.Y);
		await stage.StandBehind(runner, wall, bounds.Size.X > bounds.Size.Y ? Vector3.Back : Vector3.Right);
		AssertFloat(stage.Cutaway.AmountAt(wall)).IsGreater(.9f);
		AssertBool(stage.Cutaway.IsStoneAt(wall)).IsTrue();

		// A sconce's scene stands on the floor plane, though its model and flame hang on the wall. Its front faces the room.
		var sconce = level.Floor.LightFixtures.First(fixture => fixture.SceneFilePath.EndsWith("sconce_lit.tscn"));
		var standing = level.Floor.LightFixtures.Where(fixture => fixture.SceneFilePath.EndsWith("candelabra_lit.tscn")).ToArray();
		await stage.StandBehind(runner, sconce.GlobalPosition, sconce.GlobalBasis.Z);
		AssertBool(sconce.FlameHidden).IsTrue();
		AssertBool(standing.Any(fixture => fixture.FlameHidden)).IsFalse();
		await stage.StandBehind(runner, sconce.GlobalPosition + sconce.GlobalBasis.Z.Normalized() * 3, -sconce.GlobalBasis.Z);
		AssertBool(sconce.FlameHidden).IsFalse();
	}

	/// <summary>A prop hangs on a wall or stands on the floor as a whole, however high some of its parts are.</summary>
	[TestCase("furnishings/bunk_bed", false)]
	[TestCase("furnishings/chopping_block", false)]
	[TestCase("furnishings/mine_lantern_post_lit", false)]
	[TestCase("furnishings/mine_lantern_wall_lit", true)]
	[TestCase("furnishings/sconce_lit", true)]
	public void APropGoesWithItsWallAsAWhole(string scene, bool mounted)
	{
		var prop = TestFactories.AddToSceneTree(TestFactories.Load<PackedScene>($"res://scenes/props/{scene}.tscn").Instantiate<Node3D>());
		foreach (var part in prop.FindChildren("*", nameof(MeshInstance3D), true, false).OfType<MeshInstance3D>())
			AssertBool(DungeonSurfaceFinish.IsMounted(part)).OverrideFailureMessage($"{part.Name} parts from its prop").IsEqual(mounted);
		prop.Free();
	}

	/// <summary>A camera near the horizon sees far less over a wall, so walls farther from the hero come down as well.</summary>
	[TestCase]
	public async Task ALowCameraCutsWallsFartherAway()
	{
		var (runner, level) = await TestFactories.LoadLevel(TestFactories.ProfileWithDoors());
		using var scope = runner;
		level.Generate();
		TestFactories.RemoveFloorMonsters(level);
		var stage = new Stage(level);
		var door = level.Floor.Doors[0].Door;
		Vector3 inward = level.Floor.Map.WorldToTile(door.GlobalPosition + door.GlobalBasis.Z.Normalized() * 11) is var tile
			&& level.Floor.Map.IsRoom(tile.X, tile.Y) ? door.GlobalBasis.Z : -door.GlobalBasis.Z;
		await stage.StandBehind(runner, door.GlobalPosition, inward, distance: 11, pitch: 18);
		AssertFloat(stage.Cutaway.AmountAt(door.GlobalPosition)).IsGreater(.5f);
	}

	/// <summary>
	/// A gatekeeper's two-storey door hides ground farther behind it than a wall does. It comes down whole, ornaments and
	/// open leaves included, for the hero behind it, and stands whole before one in front of it, open or not.
	/// </summary>
	[TestCase]
	public async Task ATallDoorStandsOrSinksAsOnePiece()
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var scope = runner;
		TestFactories.Regenerate(level, 12345, TestFactories.GarrisonGatekeeperDepth);
		TestFactories.RemoveFloorMonsters(level);
		var stage = new Stage(level);
		var door = level.Floor.Rooms.Single(region => region.WayOut != null).WayOut;
		Vector3 center = door.GlobalPosition, along = door.GlobalBasis.X.Normalized(), room = door.GlobalBasis.Z.Normalized();
		Vector3[] whole = [center, center - along * 1.6f, center + along * 1.6f, center - along * 2.8f, center + along * 2.8f, center - along - room];
		door.Unseal();
		door.Open();

		await stage.StandBehind(runner, center + room * 3, -room, distance: 0);
		AssertBool(whole.All(point => stage.Cutaway.AmountAt(point) == 0)).OverrideFailureMessage("The door sinks before the hero").IsTrue();
		// Past what an ordinary wall hides from this camera.
		await stage.StandBehind(runner, center, -room, distance: 5);
		AssertBool(whole.All(point => stage.Cutaway.AmountAt(point) > .9f)).OverrideFailureMessage("The door hides the hero").IsTrue();
	}

	/// <summary>A stand-in hero on a generated floor and a camera of the test's own.</summary>
	private sealed class Stage
	{
		public WallCutaway Cutaway { get; }
		private readonly Node3D _hero = new() { Name = "Hero" };
		private readonly Camera3D _camera = new();

		public Stage(Level level)
		{
			Cutaway = level.Discovery.Cutaway;
			foreach (var player in level.GetTree().GetNodesInGroup("player")) player.RemoveFromGroup("player");
			_hero.AddToGroup("player");
			level.AddChild(_hero);
			level.AddChild(_camera);
			_camera.MakeCurrent();
		}

		/// <summary>Puts the hero <paramref name="distance"/> metres past <paramref name="wall"/>, seen across it.</summary>
		public async Task StandBehind(ISceneRunner runner, Vector3 wall, Vector3 away, float distance = 1.3f, float pitch = 50)
		{
			away = (away with { Y = 0 }).Normalized();
			_hero.GlobalPosition = (wall with { Y = 0 }) + away * distance;
			_hero.ResetPhysicsInterpolation();
			float tilt = Mathf.DegToRad(pitch);
			Vector3 toCamera = -away * Mathf.Cos(tilt) + Vector3.Up * Mathf.Sin(tilt);
			_camera.LookAtFromPosition(_hero.GlobalPosition + toCamera * 20, _hero.GlobalPosition);
			_camera.MakeCurrent();
			await TestFactories.AwaitPhysicsSeconds(runner, Settled);
		}
	}
}
