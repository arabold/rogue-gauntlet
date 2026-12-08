namespace RogueGauntlet.Tests;

using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Tests the player component that turns the Confused state into gameplay: confusion turning movement input. It
/// subscribes in <c>_Ready</c>, so the test adds it to the tree; physics steps are invoked directly so the test controls
/// time.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public partial class StatusEffectComponentTest
{
	private static Window Root => ((SceneTree)Engine.GetMainLoop()).Root;

	[TestCase]
	public void ConfusionTurnsMovementOnlyWhileConfused()
	{
		var input = AutoFree(new InputComponent());
		var buffs = AutoFree(new BuffController());
		var confusion = AutoFree(new ConfusionComponent { Input = input, Buffs = buffs });
		confusion.ConfigureRandom(11);
		Root.AddChild(confusion);
		AssertBool(confusion.IsPhysicsProcessing()).IsFalse();

		buffs.ApplyBuff(new StateEffect { State = ActorState.Confused, Seconds = 5, Look = new StatusCondition() });
		AssertBool(confusion.IsPhysicsProcessing()).IsTrue();
		input.InputDirection = Vector3.Forward;
		confusion._PhysicsProcess(0.25);
		AssertFloat(input.InputDirection.AngleTo(Vector3.Forward)).IsGreater(0f);
		AssertFloat(input.InputDirection.Length()).IsEqualApprox(1f, 0.001f);

		// Standing still stays still, and the stagger stops as soon as the confusion ends.
		input.InputDirection = Vector3.Zero;
		confusion._PhysicsProcess(0.25);
		AssertVector(input.InputDirection).IsEqual(Vector3.Zero);
		buffs.ClearBuffs();
		AssertBool(confusion.IsPhysicsProcessing()).IsFalse();
		Root.RemoveChild(confusion);
	}
}
