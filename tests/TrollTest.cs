namespace RogueGauntlet.Tests;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The troll, a club-wielding brute that roams the Mines: it calls rocks down on a hero at range, swings its club up
/// close, and its body follows a hero through the doorways of a generated Mines floor.
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class TrollTest
{
	private const string TrollScene = "res://scenes/enemies/troll/troll.tscn";

	[TestCase]
	public async Task RocksFallOnAHeroAtRangeAndTheClubHitsUpClose()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var hero = harness.Player;
		var troll = TestFactories.SpawnHarnessMonster(harness, TrollScene, 7);
		AssertBool(troll.DefinitionValid).IsTrue();
		hero.HealthComponent.SetHealth(400, 400);
		hero.HurtBoxComponent.Armor = 0;
		hero.MovementComponent.SetLookAtDirection(Vector3.Forward);
		troll.MovementComponent.SetLookAtDirection(Vector3.Back);
		var hits = new List<CombatContactFeedback>();
		hero.HurtBoxComponent.ContactResolved += (in CombatContactFeedback contact) =>
		{
			if (contact.Outcome == DamageOutcome.Damaged && contact.Context.OwnerNode == troll) hits.Add(contact);
		};
		await TestFactories.AwaitPhysicsFrames(runner);

		// Out of the club's reach it slams the ground, and only after that readable wind-up do rocks land on the hero.
		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsSeconds(runner, .6f);
		AssertInt(hits.Count).IsEqual(0);
		await TestFactories.AwaitPhysicsUntil(runner, () => hits.Count > 0, 3);
		AssertThat(hits[0].Context.DeliveryKind).IsEqual(DamageDeliveryKind.AreaImpact);
		AssertThat(hits[0].Context.Element).IsEqual(DamageElement.Earth);

		// Up close it swings its club instead.
		await TestFactories.AwaitPhysicsUntil(runner, () => !troll.AttackController.IsAttacking, 3);
		TestFactories.PlaceAt(troll, hero.GlobalPosition + Vector3.Forward * 2.5f);
		await TestFactories.AwaitPhysicsFrames(runner);
		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => hits.Any(hit => hit.Context.DeliveryKind == DamageDeliveryKind.DirectMelee), 3);
	}

	/// <summary>
	/// Unlike the room-bound golem the troll roams, so its body must pass the doors generation builds, between their
	/// jambs and under their lintels: on a Mines floor it chases a target that only a door connects it to, through the door.
	/// </summary>
	[TestCase]
	public async Task FollowsATargetThroughADoorOnAGeneratedMinesFloor()
	{
		var (runner, level) = await TestFactories.GenerateLevel(23, 18);
		using var scope = runner;
		foreach (var door in level.Floor.NavigationGates) door.IsOpen = true;
		foreach (var player in level.GetTree().GetNodesInGroup("player").OfType<Player>()) player.RemoveFromGroup("player");
		await TestFactories.AwaitPhysicsFrames(runner, 1);

		var troll = TestFactories.Load<PackedScene>(TrollScene).Instantiate<EnemyBase>();
		TestFactories.UsePrivateCombatProfile(troll);
		troll.Definition.Behavior.InitialAction = EnemyAction.None;
		var ground = level.NavigationFor(NavigationLayer.Ground);
		Vector3? start = null, goal = null;
		Door passage = null;
		foreach (var door in level.Floor.NavigationGates)
		{
			// The goal lies well past the door, so a troll stopping at its club's reach of it has gone through.
			var across = door.GlobalBasis.Z.Normalized();
			if (!ground.TryFindTraversable(door.GlobalPosition - across * 3, troll.BodyRadius, 1.5f, out var a)
				|| !ground.TryFindTraversable(door.GlobalPosition + across * 6.5f, troll.BodyRadius, 1.5f, out var b)
				|| Beyond(door, a) > -2 || Beyond(door, b) < 5
				|| !ground.TryFindPath(a, b, troll.BodyRadius, new List<Vector2>())) continue;
			door.IsOpen = false;
			await TestFactories.AwaitPhysicsFrames(runner, 1);
			bool throughThisDoor = !ground.TryFindPath(a, b, troll.BodyRadius, new List<Vector2>());
			door.IsOpen = true;
			await TestFactories.AwaitPhysicsFrames(runner, 1);
			if (!throughThisDoor) continue;
			start = a;
			goal = b;
			passage = door;
			break;
		}
		AssertBool(start.HasValue).OverrideFailureMessage("No door alone connects two roomy points on this floor.").IsTrue();

		troll.Position = start.Value + Vector3.Up * .1f;
		level.AddWorldNode(troll);
		var target = new Node3D { Name = "ChaseTarget", Position = goal.Value };
		level.AddWorldNode(target);
		troll.EnemyBehaviorComponent.AIEnabled = false;
		await TestFactories.AwaitPhysicsFrames(runner, 5);
		AssertBool(troll.DefinitionValid).IsTrue();
		troll.EnemyBehaviorComponent.SetTarget(target);
		troll.EnemyBehaviorComponent.SetBehavior(EnemyBehaviorState.Chasing);
		troll.EnemyBehaviorComponent.AIEnabled = true;
		for (int frame = 0; frame < 12 * Engine.PhysicsTicksPerSecond && Beyond(passage, troll.GlobalPosition) <= 1; frame++)
			await TestFactories.AwaitPhysicsFrames(runner, 1);
		AssertFloat(Beyond(passage, troll.GlobalPosition)).OverrideFailureMessage($"The troll stopped at {troll.GlobalPosition}, "
			+ $"{Beyond(passage, troll.GlobalPosition):0.0} m past the door at {passage.GlobalPosition}: {troll.EnemyBehaviorComponent.CurrentBehavior}.")
			.IsGreater(1);
	}

	/// <summary>How far <paramref name="point"/> lies past <paramref name="door"/>, along its leaf's normal.</summary>
	private static float Beyond(Door door, Vector3 point) => (point - door.GlobalPosition).Dot(door.GlobalBasis.Z.Normalized());
}
