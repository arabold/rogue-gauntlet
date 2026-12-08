namespace RogueGauntlet.Tests;

using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>Warnings retain their native meshes while their shape, pose, tint and fade remain correct.</summary>
[TestSuite, RequireGodotRuntime]
public class AttackIndicatorReuseTest
{
	[TestCase]
	public void MovingOrTintingAWarnedFootprintKeepsItsMeshAndChangedInputsUpdateItsShape()
	{
		var indicator = TestFactories.AddToSceneTree(new AttackIndicatorComponent { Profile = new AttackIndicatorProfile() });
		Vector2[] footprint = [new(-1, 0), new(1, 0), new(1, -2), new(-1, -2)];
		var frame = new AttackIndicatorFrame(default, AttackIndicatorStage.Aiming, AttackThreatTier.Normal,
			AttackIndicatorShape.Footprint, Vector3.Zero, Vector3.Forward, 2, footprint);
		indicator.Present(frame);
		var mesh = indicator.Mesh;
		for (int i = 0; i < 100; i++)
			indicator.Present(frame with { Origin = Vector3.Right * i, ThreatTier = AttackThreatTier.Heavy });
		AssertObject(indicator.Mesh).IsSame(mesh);
		AssertFloat(indicator.GlobalPosition.X).IsEqual(99);
		footprint[1] = new Vector2(3, 0);
		indicator.Present(frame);
		AssertObject(indicator.Mesh).IsSame(mesh);
		AssertFloat(mesh.GetAabb().End.X).IsEqual(3);

		indicator.Present(frame with { Stage = AttackIndicatorStage.Released });
		indicator.End(default, false);
		AssertBool(indicator.IsProcessing()).IsTrue();
		indicator._Process(1);
		AssertBool(indicator.Visible || indicator.IsProcessing()).IsFalse();
	}

	[TestCase]
	public void AimingAConeOrTurningASpreadNeverRebuildsAMesh()
	{
		var indicator = TestFactories.AddToSceneTree(new AttackIndicatorComponent { Profile = new AttackIndicatorProfile() });
		var cone = new AttackIndicatorFrame(default, AttackIndicatorStage.Aiming, AttackThreatTier.Normal,
			AttackIndicatorShape.Cone, Vector3.Zero, Vector3.Forward, 6, AimProgress: 0, AimHalfAngleDegrees: 30);
		indicator.Present(cone);
		var coneMesh = (ArrayMesh)indicator.Mesh;
		int changes = 0;
		void Count() => changes++;
		coneMesh.Changed += Count;
		for (int i = 1; i <= 60; i++)
			indicator.Present(cone with { Direction = Vector3.Forward.Rotated(Vector3.Up, i * 0.05f), AimProgress = i / 60f });
		indicator.Present(cone with { Stage = AttackIndicatorStage.Committed, Shape = AttackIndicatorShape.Line });
		AssertObject(indicator.Mesh).IsSame(coneMesh);
		// The shader places a lane's vertices, so the culling bounds must still hold the whole reach.
		AssertBool(indicator.CustomAabb.HasPoint(new Vector3(0, 0, -5.9f))).IsTrue();

		Vector3[] Spread(float turn) =>
			[Vector3.Forward.Rotated(Vector3.Up, turn - 0.3f), Vector3.Forward.Rotated(Vector3.Up, turn), Vector3.Forward.Rotated(Vector3.Up, turn + 0.3f)];
		var spread = cone with { Stage = AttackIndicatorStage.Committed, Shape = AttackIndicatorShape.Line, Directions = Spread(0) };
		indicator.Present(spread);
		var spreadMesh = (ArrayMesh)indicator.Mesh;
		spreadMesh.Changed += Count;
		for (int i = 1; i <= 60; i++)
		{
			float turn = i * 0.05f;
			indicator.Present(spread with { Direction = Vector3.Forward.Rotated(Vector3.Up, turn), Directions = Spread(turn) });
		}
		AssertObject(indicator.Mesh).IsSame(spreadMesh);
		coneMesh.Changed -= Count;
		spreadMesh.Changed -= Count;
		AssertInt(changes).IsZero();
	}
}
