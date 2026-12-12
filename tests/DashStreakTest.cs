namespace RogueGauntlet.Tests;

using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// A dodge streaks only while it travels. A Trail3D limited by lifetime builds no path headless (one limited by length
/// does), so this checks when the streak emits, not the path it leaves.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class DashStreakTest
{
	[TestCase]
	public async Task PlayerDodgeStreaksOnlyWhileItTravels()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var player = (await TestFactories.SettleCombatHarness(runner)).Player;
		var effects = player.GetNode<MovementEffectsComponent>("MovementEffectsComponent");
		// Headless nothing is on screen, so drop the on-screen gate that would skip the streak.
		effects.ScreenVisibility = null;

		AssertBool(player.IsOnFloor()).IsTrue();
		AssertBool(effects.Streak.Emitting).IsFalse();
		// Sideways, clear of the practice dummy ahead.
		AssertObject(player.DodgeComponent.TryDodge(Vector3.Right)).IsEqual(DefenseRequestResult.Success);
		await TestFactories.AwaitPhysicsFrames(runner, 3);
		AssertBool(effects.Streak.Emitting).IsTrue();

		await TestFactories.AwaitPhysicsUntil(runner, () => !player.DodgeComponent.IsDodging);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertBool(effects.Streak.Emitting).IsFalse();
	}
}