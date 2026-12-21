namespace RogueGauntlet.Tests;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;

/// <summary>Combat-suite helpers shared by the harness tests.</summary>
public static partial class TestFactories
{
	/// <summary>
	/// Stages a harness duel: checks <paramref name="monster"/> spawned valid, gives the hero a deep, unarmored health pool,
	/// faces the two at each other and returns the monster's damaging contacts on the hero as they land.
	/// </summary>
	public static List<CombatContactFeedback> FaceOff(CombatHarness harness, EnemyBase monster)
	{
		var hero = harness.Player;
		GdUnit4.Assertions.AssertBool(monster.DefinitionValid).IsTrue();
		hero.HealthComponent.SetHealth(400, 400);
		hero.HurtBoxComponent.Armor = 0;
		hero.MovementComponent.SetLookAtDirection(Vector3.Forward);
		monster.MovementComponent.SetLookAtDirection(Vector3.Back);
		var hits = new List<CombatContactFeedback>();
		hero.HurtBoxComponent.ContactResolved += (in CombatContactFeedback contact) =>
		{
			if (contact.Outcome == DamageOutcome.Damaged && contact.Context.OwnerNode == monster) hits.Add(contact);
		};
		return hits;
	}

	/// <summary>
	/// Returns the harness's practice target to full health, full poise and no stagger. A broken poise staggers the target,
	/// and a staggered defender takes extra damage, so tests that land several hits reset it between them.
	/// </summary>
	/// <summary>
	/// Turns <paramref name="monster"/> to face <paramref name="target"/>, then prepares and starts its first ranged
	/// attack action at <paramref name="hit"/>; false when the controller refuses it.
	/// </summary>
	public static async Task<bool> StartRangedAttack(ISceneRunner runner, EnemyBase monster, Node3D target, AttackStats hit)
	{
		monster.MovementComponent.SetLookAtDirection((target.GlobalPosition - monster.GlobalPosition) with { Y = 0 });
		monster.LookAt(target.GlobalPosition with { Y = monster.GlobalPosition.Y });
		await AwaitPhysicsFrames(runner, 2);
		var action = monster.Definition.Behavior.Combat.Actions.OfType<MonsterAttackAction>().First(candidate => candidate.Attack.IsRanged);
		var controller = monster.AttackController;
		return controller.TryPrepareAttack(action.Attack, action.Style, action.Duration, out var attack)
			&& controller.StartAttack(attack, hit, 4);
	}

	/// <summary>The live slime patch nearest <paramref name="point"/>, or null.</summary>
	public static LingeringAreaField NearestPatch(Node scene, Vector3 point) =>
		scene.GetTree().Root.FindChildren("*", "", true, false).OfType<LingeringAreaField>().Where(patch => patch.IsPhysicsProcessing())
			.OrderBy(patch => patch.GlobalPosition.DistanceTo(point)).FirstOrDefault();

	public static HealthComponent ResetPracticeTarget(CombatHarness harness)
	{
		var target = (CombatPracticeTarget)harness.PracticeTarget;
		target.ActionGate.ResetForSimulation();
		target.HurtBox.Poise?.Restore();
		target.Health.SetHealth(target.Health.MaxHealth, target.Health.MaxHealth);
		return target.Health;
	}
}
