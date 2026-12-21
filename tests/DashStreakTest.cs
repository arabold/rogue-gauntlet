namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Dodges and travelling monster attacks smear only while they travel. A Trail3D limited by lifetime builds no path
/// headless (one limited by length does), so this checks when the smear emits, not the path it leaves.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class DashStreakTest
{
	[TestCase]
	public async Task DodgesAndTravellingLungesSmearOnlyWhileTheyTravel()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		var player = harness.Player;
		var rat = TestFactories.SpawnHarnessMonster(harness, TestFactories.RatScene, 4);
		await TestFactories.AwaitPhysicsUntil(runner, () => player.IsOnFloor() && rat.IsOnFloor());
		var heroSmear = Smear(player);
		var ratSmear = Smear(rat);
		AssertBool(heroSmear.Emitting || ratSmear.Emitting).IsFalse();

		// Side by side and apart: the hero dodges left, the rat rushes right along its travelling attack.
		rat.MovementComponent.SetLookAtDirection(Vector3.Right);
		var rush = rat.Definition.Behavior.Combat.Actions.OfType<MonsterAttackAction>().Single(a => a.ResourceName == "rush");
		AssertBool(rat.AttackController.TryPrepareAttack(rush.Attack, rush.Style, rush.Duration, out var prepared)
			&& rat.AttackController.StartAttack(prepared, new AttackStats(2, 2, 0), 4)).IsTrue();
		AssertObject(player.DodgeComponent.TryDodge(Vector3.Left)).IsEqual(DefenseRequestResult.Success);
		await TestFactories.AwaitPhysicsFrames(runner, 3);
		AssertBool(heroSmear.Emitting).IsTrue();
		AssertBool(ratSmear.Emitting).IsFalse();

		await TestFactories.AwaitPhysicsUntil(runner, () => rat.AttackController.IsTravelling, 1);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertBool(ratSmear.Emitting).IsTrue();

		await TestFactories.AwaitPhysicsUntil(runner, () => !player.DodgeComponent.IsDodging && !rat.AttackController.IsAttacking, 2);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertBool(heroSmear.Emitting).IsFalse();
		AssertBool(ratSmear.Emitting).IsFalse();
	}

	/// <summary>The actor's smear, with the on-screen gate dropped: headless, nothing is on screen.</summary>
	private static Trail3D Smear(Node actor)
	{
		var effects = actor.GetNode<MovementEffectsComponent>("MovementEffectsComponent");
		effects.ScreenVisibility = null;
		return effects.Streak;
	}
}