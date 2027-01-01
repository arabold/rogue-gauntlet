namespace RogueGauntlet.Tests;

using System.Linq;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>The light on usable things says "you can do something here", so it must go when they cannot be used.</summary>
[TestSuite, RequireGodotRuntime]
public class InteractiveLightTest
{
	[TestCase]
	public void ADoorIsLitOnlyWhileItWaitsToBeOpened()
	{
		var door = TestFactories.Load<PackedScene>("res://scenes/props/door.tscn").Instantiate<Door>();
		TestFactories.AddToSceneTree(door);
		AssertBool(IsLit(door)).IsTrue();

		door.Seal("Sealed");
		AssertBool(IsLit(door)).OverrideFailureMessage("a sealed door looks usable").IsFalse();
		door.Unseal();
		AssertBool(IsLit(door)).IsTrue();

		door.Open();
		AssertBool(IsLit(door)).OverrideFailureMessage("an open door still calls for attention").IsFalse();

		door.IsOpen = false;
		AssertBool(IsLit(door)).IsTrue();
		door.IsOpen = true;
		AssertBool(IsLit(door)).OverrideFailureMessage("a door opened by its property keeps its light").IsFalse();
	}

	[TestCase]
	public void AnUndiscoveredSecretDoorIsNotGivenAway()
	{
		var door = TestFactories.Load<PackedScene>("res://scenes/props/door.tscn").Instantiate<Door>();
		TestFactories.AddToSceneTree(door);
		var wall = new MeshLibrary();
		wall.CreateItem(0);
		wall.SetItemMesh(0, new BoxMesh { Size = new Vector3(Room.TileSize, 3, .5f) });
		door.Secret.InitializeRoomDoor(wall, 0, new SecretDetectionProfile(), 1);
		AssertBool(IsLit(door)).IsFalse();
		door.Secret.Restore(true);
		AssertBool(IsLit(door)).IsTrue();
	}

	[TestCase]
	public void AnOpenedChestLosesItsLight()
	{
		var chest = TestFactories.Load<PackedScene>("res://scenes/props/chest.tscn").Instantiate<Chest>();
		TestFactories.AddToSceneTree(chest);
		AssertBool(IsLit(chest)).IsTrue();
		chest.RestoreOpenState();
		AssertBool(IsLit(chest)).IsFalse();
	}

	/// <summary>Finding the way is the point of a dark floor, so usable things show there only where the torch shines.</summary>
	[TestCase]
	public void OnlyTheTorchItselfLightsUsableThingsOnADarkFloor()
	{
		var light = TestFactories.Load<PackedScene>("res://scenes/player/player_light.tscn").Instantiate<PlayerLight>();
		TestFactories.AddToSceneTree(light);
		foreach (var profile in new[] { light.Normal, light.Lit, light.Dark })
			AssertThat(profile.HighlightLayers & VisualHelper.InteractiveLightRenderLayer).IsEqual(0u);
	}

	private static bool IsLit(Node node) => node.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()
		.Any(mesh => (mesh.Layers & VisualHelper.InteractiveLightRenderLayer) != 0);
}