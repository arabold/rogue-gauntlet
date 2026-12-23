namespace RogueGauntlet.Tests;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Tactical combat seam tests: 2H 3rd-step combo guard-break &amp; riposte flow, player-only polearm reach + defense
/// threat scaling, and FallingStrikeDelivery landing rings matching contact guardability.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public partial class TacticalCombatSeamsTest
{
	private const string TwoHandedAxe = "res://scenes/items/weapons/battleaxe_starter.tres";
	private const string Spear = "res://scenes/items/weapons/polearm/spear_steel_t1.tres";
	private const string TwoHandedSword = "res://scenes/items/weapons/greatsword/greatblade_curved.tres";
	private const string OrcSpearmanScene = "res://scenes/enemies/orc/orc_spearman.tscn";
	private const string OrcSpearmanCombat = "res://scenes/enemies/orc/orc_spearman_combat.tres";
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

	private static async Task ChainThreeStepCombo(ISceneRunner runner, Player player, List<DamageOutcome> outcomes)
	{
		var atk = player.AttackController;
		player.ActionManager.TryPerformPrimary();
		await TestFactories.AwaitPhysicsUntil(runner, () => atk.ComboStep == 0 && atk.Phase == ActorActionPhase.Recovery, 3);
		AssertBool(player.ActionManager.TryChainPrimary()).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => atk.ComboStep == 1 && atk.Phase == ActorActionPhase.Recovery, 3);
		AssertBool(player.ActionManager.TryChainPrimary()).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => outcomes.Count >= 3, 4);
	}

	[TestCase]
	public async Task TwoHandedComboThirdStepBreaksHeldGuardWhenRipostesDisabled()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		AssertBool(harness.ExecuteCommand("equip", TwoHandedAxe)).IsTrue();
		var warrior = TestFactories.SpawnHarnessMonster(harness, TestFactories.WarriorScene, 2.2f);
		warrior.HealthComponent.SetHealth(500, 500);
		ConfigureNonParryGuard(warrior, riposteEnabled: false);

		var outcomes = TestFactories.RecordOutcomes(warrior.HurtBoxComponent);
		harness.Player.Stats.BaseStrength = 14;
		await ChainThreeStepCombo(runner, harness.Player, outcomes);

		AssertInt((int)outcomes[0]).IsEqual((int)DamageOutcome.Blocked);
		AssertInt((int)outcomes[1]).IsEqual((int)DamageOutcome.Blocked);
		AssertInt((int)outcomes[2]).IsEqual((int)DamageOutcome.GuardBroken);
		AssertBool(warrior.GuardComponent.IsGuarding).IsFalse();
	}

	[TestCase]
	public async Task TwoHandedComboWithRiposteEnabledSurvivesCounterAndFinisherLandsUnblocked()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		AssertBool(harness.ExecuteCommand("equip", TwoHandedAxe)).IsTrue();
		harness.Player.Stats.BaseStrength = 14;
		harness.Player.HealthComponent.SetHealth(400, 400);
		var warrior = TestFactories.SpawnHarnessMonster(harness, TestFactories.WarriorScene, 2.2f);
		warrior.HealthComponent.SetHealth(500, 500);
		ConfigureNonParryGuard(warrior, riposteEnabled: true);

		bool riposteTriggered = false;
		warrior.DefenseController.RiposteTriggered += () => riposteTriggered = true;
		var outcomes = TestFactories.RecordOutcomes(warrior.HurtBoxComponent);
		await ChainThreeStepCombo(runner, harness.Player, outcomes);

		AssertBool(riposteTriggered).IsTrue();
		AssertInt((int)outcomes[0]).IsEqual((int)DamageOutcome.Blocked);
		AssertInt((int)outcomes[2]).IsEqual((int)DamageOutcome.Damaged);
	}

	[TestCase]
	public async Task PlayerSpearOutreachesTwoHandedSwordAndMonstersReactBeyondOldMarginWhileOrcStabStaysShorter()
	{
		var spearWeapon = TestFactories.Load<Weapon>(Spear);
		var swordWeapon = TestFactories.Load<Weapon>(TwoHandedSword);
		var orcCombat = TestFactories.Load<EnemyCombatProfile>(OrcSpearmanCombat);
		var orcStab = orcCombat.Actions.OfType<MonsterAttackAction>().First(a => a.ResourceName == "Spear stab");
		AssertFloat(spearWeapon.MeleeContact.Reach).IsGreater(orcStab.Attack.MeleeContact.Reach);

		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		// Place Orc Spearman 3.7 m ahead: beyond 2H Sword reach, within Player Spear aim-assist & reach.
		var orc = TestFactories.SpawnHarnessMonster(harness, OrcSpearmanScene, 3.7f);
		orc.HealthComponent.SetHealth(500, 500);
		orc.DefenseController.Mode = EnemyDefenseMode.Dodge;
		orc.DefenseController.ReactionDelay = 0.01f;

		AssertBool(harness.ExecuteCommand("equip", TwoHandedSword)).IsTrue();
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertObject(harness.Player.AttackController.FindMeleeAimAssistTarget(swordWeapon.MeleeContact.Reach)).IsNull();

		AssertBool(harness.ExecuteCommand("equip", Spear)).IsTrue();
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertObject(harness.Player.AttackController.FindMeleeAimAssistTarget(spearWeapon.MeleeContact.Reach)).IsSame(orc);

		// Move Orc Spearman to 4.5 m: past the old 4.3 m second check, still inside EffectiveMeleeThreatRange (4.9 m).
		TestFactories.PlaceAt(orc, harness.Player.Position + Vector3.Forward * 4.5f);
		bool dodged = false;
		orc.DodgeComponent.DodgeStarted += _ => dodged = true;
		harness.Attack();
		await TestFactories.AwaitPhysicsUntil(runner, () => !harness.Player.AttackController.IsAttacking, 2);
		AssertBool(dodged).IsTrue();
	}

	[TestCase]
	public async Task FallingStrikeDeliveryMarksLandingSpotsWithThreatTierAndSuppressesCasterCircle()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var delivery = new FallingStrikeDelivery
		{
			LeadTime = 0.4f,
			GroundAtCastOrigin = false,
			DefenseTraits = AttackDefenseTraits.Dodgeable,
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
			new SpellPower(1, new AttackStats(10, 10, 0))), new RandomNumberGenerator { Seed = 7 })).IsTrue();
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		var spawnedMarker = harness.Player.GetChildren().SelectMany(c => c.GetChildren()).OfType<StrikeLandingMarker>().FirstOrDefault();
		AssertObject(spawnedMarker).IsNotNull();
		AssertInt((int)spawnedMarker.ThreatTier).IsEqual((int)AttackThreatTier.Unblockable);
		await TestFactories.AwaitTargetedSpellSettled(runner, spell);
	}
}
