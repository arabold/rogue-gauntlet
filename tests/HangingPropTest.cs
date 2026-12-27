namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Things that hang from the ceiling: they take no floor from the room below, and clear the view while the hero is
/// under or behind them.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class HangingPropTest
{
	[TestCase]
	public void AChandelierHangsOverTheFurnitureInTheMiddleOfTheRoom()
	{
		var office = TestFactories.Load<RoomType>("res://scenes/levels/rooms/room_types/warden_office.tres");
		int over = 0;
		for (ulong seed = 1; seed <= 6; seed++)
		{
			var blueprint = RoomAssembler.Build(office, seed, new RoomAssemblyOptions { Look = office.Looks[0] });
			foreach (var hanging in blueprint.Pieces.Where(piece => piece.Prop.Mount == PropMount.Ceiling))
			{
				var area = RoomBlueprint.XZ(hanging.Envelope);
				if (blueprint.Pieces.Any(piece => piece.Prop.Mount == PropMount.Floor && RoomBlueprint.XZ(piece.Envelope).Intersects(area))) over++;
				AssertBool(blueprint.WallBoxes.Any(wall => RoomBlueprint.XZ(wall).Intersects(area)))
					.OverrideFailureMessage($"seed {seed}: {hanging.Prop.Id} hangs into a wall").IsFalse();
			}
			blueprint.Room.Free();
		}
		AssertInt(over).IsGreater(0);
	}

	[TestCase]
	public async Task AChandelierClearsTheViewOnlyWhileItWouldHideTheHero()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		var hero = harness.GetTree().GetFirstNodeInGroup("player") as Player;
		var chandelier = TestFactories.Load<PackedScene>("res://scenes/props/hanging/chandelier_lit.tscn").Instantiate<Node3D>();
		harness.AddChild(chandelier);
		var hanging = chandelier.GetNode<HangingPropComponent>("HangingPropComponent");
		var towardCamera = harness.GetViewport().GetCamera3D().GlobalBasis.Z with { Y = 0 };
		var foot = hero.GlobalPosition with { Y = 0 };

		// Metres the chandelier hangs from the hero, toward the camera.
		foreach (var (distance, cleared) in new[] { (0f, true), (6f, false), (2.5f, true), (-3f, false) })
		{
			chandelier.GlobalPosition = foot + towardCamera.Normalized() * distance;
			await TestFactories.AwaitPhysicsSeconds(runner, .6f);
			AssertBool(hanging.IsCleared).OverrideFailureMessage($"{distance} m toward the camera").IsEqual(cleared);
			AssertBool(hanging.Visual.Visible).OverrideFailureMessage($"{distance} m toward the camera").IsEqual(!cleared);
		}
	}
}
