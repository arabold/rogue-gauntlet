namespace RogueGauntlet.Tests;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>What a gatekeeper's entrance promises the hero: nobody is there early, nobody fights during it, and only a deliberate hold skips it.</summary>
[TestSuite, RequireGodotRuntime]
public class GatekeeperEntranceTest
{
	private static readonly StringName Attack = "primary_action";

	[AfterTest]
	public void ReleaseControls()
	{
		Input.ActionRelease(Attack);
		((SceneTree)Engine.GetMainLoop()).Paused = false;
	}

	/// <summary>Every realm's gatekeeper: untouchable and alone until the door shuts, then the game waits until all of them stand.</summary>
	[TestCase(5u)]
	[TestCase(10u)]
	[TestCase(15u)]
	[TestCase(20u)]
	[TestCase(23u)]
	[TestCase(25u)]
	public async Task TheFightStartsOnceEveryoneStands(uint depth)
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var scope = runner;
		var (boss, hero, tree) = Stage(level, depth);
		int company = level.Floor.GatekeeperCompany.Count;
		var early = Monsters(level);
		var stage = EntranceStage.Near(boss);
		float health = boss.HealthComponent.CurrentHealth;

		AssertInt(company).OverrideFailureMessage("this floor's gatekeeper has no company to bring").IsGreater(0);
		AssertBool(boss.IsHiddenFromHero && boss.HurtBoxComponent.Invulnerable && boss.CollisionLayer == 0)
			.OverrideFailureMessage("the gatekeeper is in play before its entrance").IsTrue();
		AssertInt(stage?.Chains.Length ?? 0).OverrideFailureMessage("the minotaur is not chained up").IsEqual(depth == 10 ? 2 : 0);
		AssertBool(stage?.Wall != null).OverrideFailureMessage("the golem has no wall to break out of").IsEqual(depth == 20);
		AssertBool(stage?.Chains.Any(chain => !chain.IsHolding) == true || stage?.Wall?.IsStanding == false)
			.OverrideFailureMessage("the landmark shows the entrance has happened").IsFalse();

		WalkIn(level, hero);
		await TestFactories.AwaitPhysicsUntil(runner, () => tree.Paused, 2);
		var stood = hero.GlobalPosition;
		await TestFactories.AwaitPhysicsUntil(runner, () => Monsters(level).Count == early.Count + company, 6);
		AssertBool(tree.Paused).OverrideFailureMessage("the game went on before the entrance ended").IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => !tree.Paused, 10);

		AssertVector(hero.GlobalPosition).IsEqualApprox(stood, Vector3.One * .05f);
		foreach (var monster in Monsters(level).Except(early).Append(boss))
		{
			AssertBool(monster.EnemyBehaviorComponent.CurrentAction == EnemyAction.Spawning).OverrideFailureMessage($"{monster.Name} is still arriving").IsFalse();
			AssertBool(monster.EnemyBehaviorComponent.AIEnabled && monster.CanProcess()).IsTrue();
		}
		AssertBool(boss.IsHiddenFromHero || boss.HurtBoxComponent.Invulnerable || boss.CollisionLayer == 0)
			.OverrideFailureMessage("the gatekeeper never joined the fight").IsFalse();
		AssertFloat(boss.HealthComponent.CurrentHealth).IsEqual(health);
		AssertFloat(boss.Pivot.GetNode<Node3D>("Model").GlobalPosition.DistanceTo(boss.GlobalPosition))
			.OverrideFailureMessage("the gatekeeper's body is not where it fights").IsLess(.1f);
		AssertLandmarkIsSpent(stage);
	}

	/// <summary>A button held since before the cutscene, or merely tapped, changes nothing; a hold skips to the end, company included.</summary>
	[TestCase(10u)]
	[TestCase(20u)]
	public async Task OnlyADeliberateHoldSkips(uint depth)
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var scope = runner;
		var (boss, hero, tree) = Stage(level, depth);
		var stage = EntranceStage.Near(boss);
		int all = Monsters(level).Count + level.Floor.GatekeeperCompany.Count;
		var entrance = level.Encounters.Entrance;

		WalkIn(level, hero);
		await TestFactories.AwaitPhysicsFrames(runner, 5);
		Input.ActionPress(Attack);
		await TestFactories.AwaitPhysicsUntil(runner, () => tree.Paused, 2);
		await TestFactories.AwaitPhysicsSeconds(runner, entrance.SkipPrompt.HoldSeconds + .3f);
		AssertBool(boss.IsOffstage && tree.Paused).OverrideFailureMessage("a button held since before the cutscene skipped it").IsTrue();
		Input.ActionRelease(Attack);
		await TestFactories.AwaitPhysicsFrames(runner, 3);

		Input.ActionPress(Attack);
		await TestFactories.AwaitPhysicsSeconds(runner, .2f);
		Input.ActionRelease(Attack);
		await TestFactories.AwaitPhysicsFrames(runner, 3);
		AssertBool(boss.IsOffstage).OverrideFailureMessage("a tap skipped the cutscene").IsTrue();

		Input.ActionPress(Attack);
		await TestFactories.AwaitPhysicsUntil(runner, () => !tree.Paused, entrance.SkipPrompt.HoldSeconds + entrance.SkippedReturnSeconds + .2f);
		AssertBool(boss.IsOffstage).IsFalse();
		AssertInt(Monsters(level).Count).OverrideFailureMessage("the skip left the company out").IsEqual(all);
		AssertBool(Input.IsActionPressed(Attack)).OverrideFailureMessage("the hold that skipped would also swing").IsFalse();
		AssertLandmarkIsSpent(stage);
	}

	/// <summary>Leaving in mid-entrance must not leave the game paused.</summary>
	[TestCase]
	public async Task ATornDownFloorResumesTheGame()
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var scope = runner;
		var (_, hero, tree) = Stage(level, 23);
		WalkIn(level, hero);
		await TestFactories.AwaitPhysicsUntil(runner, () => tree.Paused, 2);

		level.Encounters.Entrance.Free();

		AssertBool(tree.Paused).IsFalse();
	}

	private static (EnemyBase Boss, Player Hero, SceneTree Tree) Stage(Level level, uint depth)
	{
		TestFactories.Regenerate(level, 11, depth);
		var hero = level.GetTree().GetNodesInGroup("player").OfType<Player>().Single();
		hero.InputController.SetPhysicsProcess(false);
		return (TestFactories.Gatekeeper(level), hero, level.GetTree());
	}

	private static List<EnemyBase> Monsters(Level level) => TestFactories.Monsters(level);

	/// <summary>Watched or skipped, no chain holds the minotaur in the fight and the golem's wall stays open.</summary>
	private static void AssertLandmarkIsSpent(EntranceStage stage)
	{
		AssertBool(stage?.Chains.Any(chain => chain.IsHolding) == true).OverrideFailureMessage("a chain still holds the gatekeeper").IsFalse();
		if (stage?.Wall is not { } wall) return;
		AssertBool(wall.IsStanding).OverrideFailureMessage("the wall outlived the entrance").IsFalse();
		AssertBool(wall.Hidden.All(node => node.IsVisibleInTree())).IsTrue();
	}

	private static void WalkIn(Level level, Player hero)
	{
		var room = level.Floor.GatekeeperRoom;
		var wayIn = room.Doors.First(door => door != room.WayOut);
		wayIn.Open();
		TestFactories.PlaceAt(hero, wayIn.GlobalPosition + wayIn.GlobalBasis.Z.Normalized() * 1.2f);
	}
}
