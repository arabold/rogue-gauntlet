namespace RogueGauntlet.Tests;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The Prison's ghost: every chilling touch that lands while the hero is still chilled deepens the chill a step, from
/// a slight slow to a brief freeze, and healing ends it. Its drift through shut doors is covered by
/// <see cref="MonsterChaseTest"/>.
/// </summary>
[TestSuite, RequireGodotRuntime]
public class GhostTest
{
	private const string Ghost = "res://scenes/enemies/undead/ghost.tscn";

	[TestCase]
	public async Task SuccessiveTouchesDeepenTheChillToAFreezeThatHealingEnds()
	{
		var (runner, harness, _) = await TestFactories.StageHarnessMonster(Ghost, 1.2f);
		using var scope = runner;
		var hero = harness.Player;
		StatusCondition[] steps =
		[
			TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/slowed_1.tres"),
			TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/slowed_2.tres"),
			TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/slowed_3.tres"),
			TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/frozen.tres"),
		];
		var healing = TestFactories.Load<Buff>("res://scenes/buffs/healing_potion_small.tres");
		float pace = hero.MovementComponent.LocomotionSpeed;

		// The deepest step the hero is under after each change, and the hero's pace under each slow.
		var reached = new List<int>();
		var paces = new List<float>();
		bool Record()
		{
			int deepest = System.Array.FindLastIndex(steps, hero.BuffController.HasCondition);
			if (deepest >= 0 && (reached.Count == 0 || reached[^1] != deepest))
			{
				reached.Add(deepest);
				paces.Add(hero.MovementComponent.LocomotionSpeed);
			}
			return hero.Frozen;
		}
		await TestFactories.AwaitPhysicsUntil(runner, Record, 15);

		AssertArray(reached.ToArray()).ContainsExactly(0, 1, 2, 3);
		AssertBool(paces[0] < pace && paces[1] < paces[0] && paces[2] < paces[1])
			.OverrideFailureMessage($"Paces under each slow: {string.Join(", ", paces.Take(3))} from {pace}").IsTrue();
		AssertBool(hero.ActionGate.IsStatusLocked).IsTrue();

		harness.ExecuteCommand("automation", value: 0);
		hero.BuffController.ApplyBuff(healing);
		AssertBool(hero.Frozen).IsFalse();
		AssertBool(hero.Slowed).IsFalse();
		AssertFloat(hero.MovementComponent.LocomotionSpeed).IsEqualApprox(pace, 0.01f);
	}
}
