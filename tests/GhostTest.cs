namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The Prison's ghost: its touch chills the hero to half pace, and touches that land while the hero is still chilled only
/// refresh the chill, never deepen it to a freeze. Healing's cure is covered by <see cref="StatusConditionTest"/>, its
/// drift through shut doors by <see cref="MonsterChaseTest"/>.
/// </summary>
[TestSuite, RequireGodotRuntime]
public class GhostTest
{
	private const string Ghost = "res://scenes/enemies/undead/ghost.tscn";

	[TestCase]
	public async Task TouchesChillTheHeroToHalfPaceAndNeverFreezeIt()
	{
		var (runner, harness, _) = await TestFactories.StageHarnessMonster(Ghost, 1.2f);
		using var scope = runner;
		var hero = harness.Player;
		var chilled = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/chilled.tres");
		float pace = hero.MovementComponent.LocomotionSpeed;
		await TestFactories.AwaitPhysicsUntil(runner, () => hero.BuffController.HasCondition(chilled), 10);
		AssertFloat(hero.MovementComponent.LocomotionSpeed).IsEqualApprox(pace * .5f, .01);

		// Two more touches land; the chill only refreshes.
		float health = hero.HealthComponent.CurrentHealth;
		int touches = 0;
		bool froze = false;
		await TestFactories.AwaitPhysicsUntil(runner, () =>
		{
			froze |= hero.Frozen;
			if (hero.HealthComponent.CurrentHealth < health) { touches++; health = hero.HealthComponent.CurrentHealth; }
			return touches >= 2;
		}, 15);
		AssertBool(froze).IsFalse();
		AssertInt(hero.BuffController.ActiveBuffs.Count(active => active.Effect.Look == chilled)).IsEqual(1);
	}
}