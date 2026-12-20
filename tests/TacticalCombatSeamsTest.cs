namespace RogueGauntlet.Tests;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Slice 1 contract tests: 2H 3rd-step combo guard-break & riposte flow, player-only spear reach + defense threat
/// scaling, dormant ambusher defense inhibition, TargetDistanceCondition, and FallingStrikeDelivery landing rings.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public partial class TacticalCombatSeamsTest
{
	private const string TwoHandedAxe = "res://scenes/items/weapons/battleaxe_starter.tres";
	private const string Spear = "res://scenes/items/weapons/polearm/spear_steel_t1.tres";
	private const string TwoHandedSword = "res://scenes/items/weapons/greatsword/greatblade_curved.tres";
	private const string OrcSpearmanCombat = "res://scenes/enemies/orc/orc_spearman_combat.tres";
	private const string GargoyleStatueScene = "res://scenes/enemies/gargoyle/gargoyle_statue.tscn";
	private const string LandingMarkerScenePath = "res://scenes/combat/strike_landing_marker.tscn";
	private const string RockfallVisualPath = "res://scenes/magic/earth/rockfall.tscn";

	private static void ConfigureNonParryGuard(EnemyBase warrior, bool riposteEnabled)
	{
		var guardDef = (GuardDefinition)warrior.GuardComponent.GuardDef.Duplicate();
		guardDef.CanParry = false;
		warrior.GuardComponent.GuardDef = guardDef;
		warrior.DefenseController.Mode = EnemyDefenseMode.GuardParry;
		warrior.DefenseController.RiposteEnabled = riposteEnabled;
		warrior.DefenseController.ReactionDelay = 0.01f;
		warrior.DefenseController.GuardHoldDuration = 4.0f;
	}

	[TestCase]
	public async Task TwoHandedComboThirdStepBreaksHeldGuardWhenRipostesDisabled()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		TestFactories.MovePracticeTargetAway(harness);
		AssertBool(harness.ExecuteCommand("equip", TwoHandedAxe)).IsTrue();
		var warrior = TestFactories.SpawnHarnessMonster(harness, TestFactories.WarriorScene, 2.2f);
		warrior.HealthComponent.SetHealth(500, 500);
		ConfigureNonParryGuard(warrior, riposteEnabled: false);

		var outcomes = new List<DamageOutcome>();
		warrior.HurtBoxComponent.DamageResolved += (outcome, _, _) => outcomes.Add((DamageOutcome)outcome);

		var atk = harness.Player.AttackController;
		harness.Player.Stats.BaseStrength = 14;
		harness.Player.ActionManager.TryPerformPrimary();
		await TestFactories.AwaitPhysicsUntil(runner, () => atk.ComboStep == 0 && atk.Phase == ActorActionPhase.Recovery, 3);
		AssertBool(harness.Player.ActionManager.TryChainPrimary()).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => atk.ComboStep == 1 && atk.Phase == ActorActionPhase.Recovery, 3);
		AssertBool(harness.Player.ActionManager.TryChainPrimary()).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => outcomes.Count >= 3, 4);

		AssertInt((int)outcomes[0]).IsEqual((int)DamageOutcome.Blocked);
		AssertInt((int)outcomes[1]).IsEqual((int)DamageOutcome.Blocked);
		AssertInt((int)outcomes[2]).IsEqual((int)DamageOutcome.GuardBroken);
		AssertBool(warrior.GuardComponent.IsGuarding).IsFalse();
	}

	[TestCase]
	public async Task TwoHandedComboWithRiposteEnabledSurvivesCounterAndFinisherLandsUnblocked()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		TestFactories.MovePracticeTargetAway(harness);
		AssertBool(harness.ExecuteCommand("equip", TwoHandedAxe)).IsTrue();
		harness.Player.Stats.BaseStrength = 14;
		harness.Player.HealthComponent.SetHealth(400, 400);
		var warrior = TestFactories.SpawnHarnessMonster(harness, TestFactories.WarriorScene, 2.2f);
		warrior.HealthComponent.SetHealth(500, 500);
		ConfigureNonParryGuard(warrior, riposteEnabled: true);

		bool riposteTriggered = false;
		warrior.DefenseController.RiposteTriggered += () => riposteTriggered = true;
		var outcomes = new List<DamageOutcome>();
		warrior.HurtBoxComponent.DamageResolved += (outcome, _, _) => outcomes.Add((DamageOutcome)outcome);

		var atk = harness.Player.AttackController;
		harness.Player.ActionManager.TryPerformPrimary();
		await TestFactories.AwaitPhysicsUntil(runner, () => atk.ComboStep == 0 && atk.Phase == ActorActionPhase.Recovery, 3);
		AssertBool(harness.Player.ActionManager.TryChainPrimary()).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => atk.ComboStep == 1 && atk.Phase == ActorActionPhase.Recovery, 3);
		AssertBool(harness.Player.ActionManager.TryChainPrimary()).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => outcomes.Count >= 3, 4);

		AssertBool(riposteTriggered).IsTrue();
		AssertInt((int)outcomes[0]).IsEqual((int)DamageOutcome.Blocked);
		AssertInt((int)outcomes[2]).IsEqual((int)DamageOutcome.Damaged);
	}

	[TestCase]
	public async Task PlayerSpearOutreachesTwoHandedSwordAndMonstersReactAtLongRangeWhileOrcSpearmanStays32()
	{
		var spearWeapon = TestFactories.Load<Weapon>(Spear);
		var swordWeapon = TestFactories.Load<Weapon>(TwoHandedSword);
		var orcCombat = TestFactories.Load<EnemyCombatProfile>(OrcSpearmanCombat);
		AssertFloat(spearWeapon.MeleeContact.Reach).IsEqualApprox(3.9f, .001f);
		AssertFloat(swordWeapon.MeleeContact.Reach).IsEqualApprox(3.1f, .001f);
		var orcStab = orcCombat.Actions.OfType<MonsterAttackAction>().First(a => a.ResourceName == "Spear stab");
		AssertFloat(orcStab.Attack.MeleeContact.Reach).IsEqualApprox(3.2f, .001f);

		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		TestFactories.MovePracticeTargetAway(harness);
		// Place warrior 3.7 m ahead: beyond 2H Sword reach (3.1 m), within Player Spear aim-assist & reach (3.9 m).
		var warrior = TestFactories.SpawnHarnessMonster(harness, TestFactories.WarriorScene, 3.7f);
		warrior.HealthComponent.SetHealth(500, 500);
		warrior.DefenseController.Mode = EnemyDefenseMode.Dodge;
		warrior.DefenseController.ReactionDelay = 0.01f;
		warrior.DefenseController.DodgeComponent = new DodgeComponent
		{
			Name = "TestDodge",
			Actor = warrior,
			MovementComponent = warrior.MovementComponent,
			ActionGate = warrior.ActionGate,
			DodgeDef = TestFactories.Load<DodgeDefinition>("res://scenes/combat/definitions/humanoid_dodge.tres")
		};
		warrior.AddChild(warrior.DefenseController.DodgeComponent);
		warrior.HurtBoxComponent.RegisterDefenseEvaluator(warrior.DefenseController.DodgeComponent);

		AssertBool(harness.ExecuteCommand("equip", TwoHandedSword)).IsTrue();
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertObject(harness.Player.AttackController.FindMeleeAimAssistTarget(swordWeapon.MeleeContact.Reach)).IsNull();

		AssertBool(harness.ExecuteCommand("equip", Spear)).IsTrue();
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertObject(harness.Player.AttackController.FindMeleeAimAssistTarget(spearWeapon.MeleeContact.Reach)).IsSame(warrior);

		// Move warrior to 4.1 m: past default MeleeThreatDistance (3.8 m), still inside EffectiveMeleeThreatRange (4.9 m).
		TestFactories.PlaceAt(warrior, harness.Player.Position + Vector3.Forward * 4.1f);
		bool dodged = false;
		warrior.DefenseController.DodgeComponent.DodgeStarted += _ => dodged = true;
		harness.Attack();
		await TestFactories.AwaitPhysicsUntil(runner, () => !harness.Player.AttackController.IsAttacking, 2);
		AssertBool(dodged).IsTrue();
	}

	[TestCase]
	public async Task DormantGargoyleStatueDoesNotDefendBeforeWaking()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		TestFactories.MovePracticeTargetAway(harness);
		var statue = TestFactories.SpawnHarnessMonster(harness, GargoyleStatueScene, 2.5f);
		statue.AmbushComponent.WakeDelay = 5.0f;
		var dodge = new DodgeComponent
		{
			Name = "TestDodge",
			Actor = statue,
			MovementComponent = statue.MovementComponent,
			ActionGate = statue.ActionGate,
			DodgeDef = TestFactories.Load<DodgeDefinition>("res://scenes/combat/definitions/humanoid_dodge.tres")
		};
		var defense = new EnemyDefenseController
		{
			Name = "EnemyDefenseController",
			Enemy = statue,
			DodgeComponent = dodge,
			Mode = EnemyDefenseMode.Dodge,
			Target = harness.Player
		};
		statue.AddChild(dodge);
		statue.AddChild(defense);
		statue.DefenseController = defense;

		bool dodged = false;
		dodge.DodgeStarted += _ => dodged = true;

		AssertBool(statue.AmbushComponent.IsDormant).IsTrue();
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		harness.Attack();
		await TestFactories.AwaitPhysicsFrames(runner, 5);
		AssertBool(dodged).IsFalse();
	}

	[TestCase]
	public void TargetDistanceConditionGatesOnHorizontalRange()
	{
		var enemy = TestFactories.AddToSceneTree(new EnemyBase { Position = Vector3.Zero });
		var target = TestFactories.AddToSceneTree(new Node3D { Position = new Vector3(0, 0, -6.0f) });
		var ctx = new EnemyContext(enemy, null, null, null, new EnemyBehaviorProfile(), _ => { });
		var far = new TargetDistanceCondition { MinimumDistance = 4.8f, RequireLineOfSight = false };
		AssertBool(far.IsMet(ctx, enemy)).IsFalse();

		ctx.Target = target;
		AssertBool(far.IsMet(ctx, enemy)).IsTrue();
		target.Position = new Vector3(0, 0, -3.0f);
		AssertBool(far.IsMet(ctx, enemy)).IsFalse();
		enemy.QueueFree();
		target.QueueFree();
	}

	[TestCase]
	public async Task FallingStrikeDeliveryMarksLandingSpotsAndSuppressesCasterCircle()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		TestFactories.MovePracticeTargetAway(harness);
		var delivery = new FallingStrikeDelivery
		{
			LeadTime = 0.4f,
			GroundAtCastOrigin = false,
			LandingMarkerScene = TestFactories.Load<PackedScene>(LandingMarkerScenePath)
		};
		var spell = new TargetedSpell
		{
			VisualRoot = harness.Player,
			VisualScene = TestFactories.Load<PackedScene>(RockfallVisualPath),
			Definition = new TargetedSpellDefinition
			{
				SpellName = "Test Rock",
				Delivery = delivery,
				TargetsByLevel = [1],
				DamageScaleByLevel = [1f],
				Radius = 16f,
				HitRadius = 2.2f
			}
		};
		harness.Player.AddChild(spell);
		AssertInt((int)spell.Warning(1).Shape).IsEqual((int)AttackWarningShape.None);

		var enemy = TestFactories.SpawnHarnessMonster(harness, TestFactories.WarriorScene, 6.0f);
		enemy.HealthComponent.SetHealth(500, 500);
		AssertBool(spell.Cast(new SpellCastContext(harness.Player, null, SpellTargetIntent.Hostile,
			new SpellPower(1, new AttackStats(10, 10, 0))), new RandomNumberGenerator())).IsTrue();
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		var spawnedMarker = harness.Player.GetChildren().SelectMany(c => c.GetChildren()).OfType<StrikeLandingMarker>().FirstOrDefault();
		AssertObject(spawnedMarker).IsNotNull();
		await TestFactories.AwaitTargetedSpellSettled(runner, spell);
	}
}
