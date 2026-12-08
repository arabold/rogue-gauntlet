namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>Frozen condition ownership, controls and presentation on real player and monster scenes.</summary>
[TestSuite, RequireGodotRuntime]
public partial class ActorFrozenStatusTest
{
	/// <summary>A freeze under <paramref name="look"/>: Stunned, held by its source for 0 seconds.</summary>
	private static StateEffect Freeze(StatusCondition look, float seconds = 0) =>
		new() { State = ActorState.Stunned, Look = look, Seconds = seconds };

	/// <summary>
	/// Freezing interrupts the current action, locks out new ones and holds the pose under the frozen visual until its last
	/// source lets go; gameplay never depends on the visual, so a monster without it freezes the same way.
	/// </summary>
	[TestCase]
	public async Task FreezingLocksActionsAndHoldsThePoseUntilTheLastSourceLetsGo()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var condition = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/frozen.tres");
		var freeze = Freeze(condition);
		var player = harness.Player;
		var frozen = player.GetNode<FrozenStatusComponent>("FrozenStatusComponent");
		var gate = player.ActionGate;
		bool interrupted = false;
		gate.CancelCurrent(ActionInterruptReason.Invalidated);
		AssertInt((int)gate.TryAcquire(ActorActionKind.PrimaryAttack, ActorActionPhase.WindUp, _ => interrupted = true, out _))
			.IsEqual((int)ActorActionRequestResult.Success);
		var first = new object();
		var second = new object();
		AssertBool(player.BuffController.Hold(freeze, first, true)).IsTrue();
		AssertBool(player.BuffController.Hold(freeze, second, true)).IsTrue();
		AssertBool(interrupted).IsTrue();
		AssertInt((int)gate.TryAcquire(ActorActionKind.Dodge, ActorActionPhase.Active, null, out _)).IsEqual((int)ActorActionRequestResult.Disabled);
		AssertInt((int)frozen.Animation.ProcessMode).IsEqual((int)Node.ProcessModeEnum.Disabled);
		AssertInt(frozen.Effects.LeaseCount).IsEqual(1);
		player.BuffController.RemoveStatuses(first);
		AssertBool(gate.IsStatusLocked).IsTrue();
		player.BuffController.RemoveStatuses(second);
		AssertBool(gate.IsStatusLocked).IsFalse();
		AssertInt((int)frozen.Animation.ProcessMode).IsNotEqual((int)Node.ProcessModeEnum.Disabled);
		AssertInt(frozen.Effects.LeaseCount).IsEqual(0);

		var monster = TestFactories.SpawnHarnessMonster(harness, TestFactories.MinionScene);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		monster.GetNode<FrozenStatusComponent>("FrozenStatusComponent").Effects = null;
		var source = new object();
		AssertBool(monster.BuffController.Hold(freeze, source, true)).IsTrue();
		AssertBool(monster.ActionGate.IsStatusLocked).IsTrue();
		monster.BuffController.RemoveStatuses(source);
		AssertBool(monster.ActionGate.IsStatusLocked).IsFalse();
	}

	/// <summary>
	/// The dazed halo marks an actor that cannot act when nothing else shows why: a long stagger (a flinch shows nothing), a
	/// confusion, or a stun whose look the actor lacks. A web shows the halo on a monster but its own look on the hero; frost
	/// shows its own look on both.
	/// </summary>
	[TestCase]
	public async Task TheDazedHaloShowsWhenNoLookOfItsOwnExplainsTheDaze()
	{
		var (runner, harness, monster) = await TestFactories.StageHarnessMonster(TestFactories.MinionScene, 3, ai: false);
		using (runner)
		{
			var dazed = TestFactories.Load<WorldEffectDefinition>("res://scenes/effects/world/dazed/dazed.tres");
			var webbed = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/webbed.tres");
			var frozen = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/frozen.tres");
			var confused = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/confused.tres");
			var player = harness.Player;
			var source = new object();
			bool Halo(WorldEffectHost host) => host.InstancesRoot.GetChildren().OfType<WorldEffectInstance>()
				.Any(effect => effect.Definition == dazed && !effect.IsEnding && !effect.IsQueuedForDeletion());
			void Hold(ActorState state, StatusCondition look, bool enabled)
			{
				AssertBool(monster.BuffController.HoldState(state, look, source, enabled)).IsTrue();
				AssertBool(player.BuffController.HoldState(state, look, source, enabled)).IsTrue();
			}

			Hold(ActorState.Stunned, webbed, true);
			AssertBool(Halo(monster.WorldEffects)).IsTrue();
			AssertBool(Halo(player.WorldEffects)).IsFalse();
			Hold(ActorState.Stunned, webbed, false);
			AssertBool(Halo(monster.WorldEffects)).IsFalse();

			Hold(ActorState.Stunned, frozen, true);
			AssertBool(Halo(monster.WorldEffects) || Halo(player.WorldEffects)).IsFalse();
			Hold(ActorState.Stunned, frozen, false);

			Hold(ActorState.Confused, confused, true);
			AssertBool(Halo(monster.WorldEffects) && Halo(player.WorldEffects)).IsTrue();
			Hold(ActorState.Confused, confused, false);
			AssertBool(Halo(monster.WorldEffects) || Halo(player.WorldEffects)).IsFalse();

			var gate = monster.ActionGate;
			AssertBool(gate.TryStagger(0.2f)).IsTrue();
			AssertBool(Halo(monster.WorldEffects)).IsFalse();
			await TestFactories.AwaitPhysicsUntil(runner, () => !gate.IsStaggered, 1);
			AssertBool(gate.TryStagger(1)).IsTrue();
			AssertBool(Halo(monster.WorldEffects)).IsTrue();
			await TestFactories.AwaitPhysicsUntil(runner, () => !gate.IsStaggered, 2);
			AssertBool(Halo(monster.WorldEffects)).IsFalse();
		}
	}

	[TestCase]
	public async Task ThawingResumesThePoseInsteadOfReplayingTheSpawn()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		TestFactories.SpawnHarnessMonster(harness, TestFactories.MinionScene);
		var monster = harness.Monster;
		var frozen = monster.GetNode<FrozenStatusComponent>("FrozenStatusComponent");
		var playback = (AnimationNodeStateMachinePlayback)frozen.Animation.Get("parameters/playback");
		// Skip the spawn and stand-up clips once it stands on the floor: the harness monster is already out of its spawn action.
		await TestFactories.AwaitPhysicsUntil(runner, monster.IsOnFloor, 1);
		playback.Start("Idle");
		await TestFactories.AwaitPhysicsUntil(runner, () => playback.GetCurrentNode() == "Idle", 1);
		var condition = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/frozen.tres");
		var source = new object();
		AssertBool(monster.BuffController.Hold(Freeze(condition), source, true)).IsTrue();
		await TestFactories.AwaitPhysicsFrames(runner, 5);
		monster.BuffController.RemoveStatuses(source);
		await TestFactories.AwaitPhysicsFrames(runner, 5);
		AssertString(playback.GetCurrentNode()).IsEqual("Idle");
	}

	[TestCase]
	public async Task FrozenActorCanTakeDamageAndDeathEndsTheStatus()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		TestFactories.SpawnHarnessMonster(harness, TestFactories.MinionScene);
		await TestFactories.AwaitPhysicsFrames(runner, 5);
		var monster = harness.Monster;
		var frozen = monster.GetNode<FrozenStatusComponent>("FrozenStatusComponent");
		var condition = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/frozen.tres");
		AssertInt((int)monster.BuffController.ApplyBuff(Freeze(condition, 10))).IsEqual((int)BuffApplication.Applied);
		monster.HurtBoxComponent.Armor = 0;
		float poise = monster.HurtBoxComponent.Poise.Current;
		float health = monster.HealthComponent.CurrentHealth;
		var hit = new DamageContext { Amount = 1, Faction = DamageSourceFlags.Player, OwnerNode = harness.Player,
			IncomingDirection = Vector3.Right, PoiseDamage = 100, Knockback = 10 };
		AssertInt((int)monster.ResolveDamage(in hit).Outcome).IsEqual((int)DamageOutcome.Damaged);
		// A held actor is Vulnerable, so the hit lands harder.
		AssertFloat(monster.HealthComponent.CurrentHealth)
			.IsEqualApprox(health - StateEffect.VulnerableDamageScale, .001);
		AssertFloat(monster.HurtBoxComponent.Poise.Current).IsEqual(poise);
		Vector3 position = monster.GlobalPosition;
		monster.MovementComponent.SetInputDirection(Vector3.Right);
		monster.MovementComponent.Push(Vector3.Right, 10);
		await TestFactories.AwaitPhysicsFrames(runner, 5);
		AssertFloat(monster.GlobalPosition.X).IsEqualApprox(position.X, .01);
		monster.HealthComponent.TakeDamage(monster.HealthComponent.CurrentHealth + 1);
		AssertBool(monster.HealthComponent.IsDead).IsTrue();
		AssertBool(frozen.ActionGate.IsStatusLocked).IsFalse();
		await TestFactories.AwaitPhysicsFrames(runner, 3);
		AssertBool(monster.BuffController.HasCondition(condition)).IsFalse();
		AssertInt((int)monster.BuffController.ApplyBuff(Freeze(condition, 1))).IsEqual((int)BuffApplication.Rejected);
	}
}
