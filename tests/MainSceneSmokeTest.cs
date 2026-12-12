namespace RogueGauntlet.Tests;

using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The gameplay scene boots through the whole startup pipeline (autoloads, level generation and the spawn point placing
/// the player) and its camera answers the real input. <see cref="DarkLevelTest"/> also boots it and drives the debug menu.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class MainSceneSmokeTest
{
	/// <summary>The booted scene has a player; zoom limits and simultaneous orbiting work through the real input and camera wiring.</summary>
	[TestCase]
	public async Task MainSceneSpawnsThePlayerAndCameraZoomClampsWhileRotating()
	{
		using ISceneRunner runner = TestFactories.LoadScene("res://scenes/main/main.tscn");
		await TestFactories.AwaitPhysicsSeconds(runner, .2f);
		var main = (Main)runner.Scene();
		var player = (Node3D)main.GetTree().GetFirstNodeInGroup("player");
		AssertObject(player).OverrideFailureMessage("Generation spawned no player").IsNotNull();
		var rig = main.GetNode<GameCameraRig>("GameCamera");
		rig.SetProcess(false);
		Camera3D camera = rig.Camera;
		var pcam = rig.PhantomCamera;
		AssertFloat(camera.Size).IsEqualApprox(20f, 0.001f);

		try
		{
			Basis before = pcam.GlobalBasis;
			Input.ActionPress("camera_zoom_in");
			Input.ActionPress("camera_rotate_right");
			rig._Process(0.25);
			AssertFloat(camera.Size).IsEqualApprox(17f, 0.001f);
			AssertBool(pcam.GlobalBasis.IsEqualApprox(before)).IsFalse();
			rig._Process(2);
			AssertFloat(camera.Size).IsEqualApprox(10f, 0.001f);
			Input.ActionRelease("camera_rotate_right");
			Input.ActionPress("camera_zoom_out");
			rig._Process(0.25);
			AssertFloat(camera.Size).IsEqualApprox(10f, 0.001f);
			Input.ActionRelease("camera_zoom_in");
			rig._Process(0.25);
			AssertFloat(camera.Size).IsEqualApprox(13f, 0.001f);
			rig._Process(3);
			AssertFloat(camera.Size).IsEqualApprox(32f, 0.001f);
			Input.ActionRelease("camera_zoom_out");
			AssertBool((pcam.GlobalPosition - player.GlobalPosition).Normalized().IsEqualApprox(pcam.GlobalBasis.Z)).IsTrue();
			rig.SetProcess(true);
			await TestFactories.AwaitPhysicsFrames(runner, 3);
			AssertFloat(camera.Size).IsEqualApprox(32f, 0.001f);

			// Start with two unused fingers on the world. Small twists during a pinch should not turn it.
			Viewport viewport = main.GetViewport();
			void Touch(int index, Vector2 point, bool pressed) =>
				viewport.PushInput(new InputEventScreenTouch { Index = index, Position = point, Pressed = pressed }, true);
			void Drag(Vector2 point) => viewport.PushInput(new InputEventScreenDrag { Index = 5, Position = point }, true);
			Basis heading = pcam.GlobalBasis;
			Touch(2, new Vector2(600, 400), true);
			Touch(5, new Vector2(800, 400), true);
			Drag(new Vector2(900, 405));
			AssertFloat(camera.Size).IsLess(32f);
			AssertBool(pcam.GlobalBasis.IsEqualApprox(heading)).IsTrue();
			Drag(new Vector2(600, 700));
			AssertBool(pcam.GlobalBasis.IsEqualApprox(heading)).IsFalse();
			Drag(new Vector2(1500, 400));
			AssertFloat(camera.Size).IsEqualApprox(10f, 0.001f);
			Touch(2, new Vector2(600, 400), false);
			Drag(new Vector2(800, 400));
			AssertFloat(camera.Size).IsEqualApprox(10f, 0.001f);
			Touch(5, new Vector2(800, 400), false);
		}
		finally
		{
			Input.ActionRelease("camera_zoom_in");
			Input.ActionRelease("camera_zoom_out");
			Input.ActionRelease("camera_rotate_right");
		}
	}
}