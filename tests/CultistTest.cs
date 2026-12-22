namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The Cathedral's cultists: the Bulwark blocks incoming blows with a tower shield, the Arcanist hurls lightning orbs
/// and wards nearby allies, and the Zealot rushes in with a ceremonial mace.
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class CultistTest
{
	private const string BulwarkScene = "res://scenes/enemies/cultist/cultist_bulwark.tscn";
	private const string ArcanistScene = "res://scenes/enemies/cultist/cultist_arcanist.tscn";
	private const string ZealotScene = "res://scenes/enemies/cultist/cultist_zealot.tscn";
	private const string ArcaneWard = "res://scenes/buffs/conditions/arcane_ward.tres";

	[TestCase]
	public async Task BulwarkRaisesGuardToBlockIncomingHitAndStrikesBack()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var hero = harness.Player;
		var bulwark = TestFactories.SpawnHarnessMonster(harness, BulwarkScene, 1.8f);
		var hits = TestFactories.FaceOff(harness, bulwark);
		AssertString(string.Join("; ", MonsterSceneValidator.Validate(bulwark))).IsEmpty();
		await TestFactories.AwaitPhysicsFrames(runner);

		bool blocked = false;
		bulwark.HurtBoxComponent.ContactResolved += (in CombatContactFeedback contact) =>
		{
			if (contact.Outcome == DamageOutcome.Blocked) blocked = true;
		};

		// Keep the harness's passive defense controller from dropping a manually raised guard before the hero swings.
		bulwark.DefenseController.SetPhysicsProcess(false);
		AssertBool(bulwark.GuardComponent.TryBeginGuard(Vector3.Back) == DefenseRequestResult.Success).IsTrue();
		// Wait past the initial parry window so the shield performs a standard block.
		await TestFactories.AwaitPhysicsSeconds(runner, 0.25f);
		AssertBool(harness.ExecuteCommand("attack")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => blocked, 3);
		AssertBool(blocked).OverrideFailureMessage("bulwark shield did not block the incoming attack").IsTrue();

		bulwark.GuardComponent.EndGuard(immediate: true);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => hits.Count > 0, 3);
		AssertInt(hits.Count).IsGreater(0);
	}

	[TestCase]
	public async Task ArcanistCastsLightningOrbAtRangeAndWardsAnAlly()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var arcanist = TestFactories.SpawnHarnessMonster(harness, ArcanistScene, 7.0f);
		var hits = TestFactories.FaceOff(harness, arcanist);
		AssertString(string.Join("; ", MonsterSceneValidator.Validate(arcanist))).IsEmpty();
		await TestFactories.AwaitPhysicsFrames(runner);

		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => hits.Count > 0, 4);
		AssertInt(hits.Count).IsGreater(0);

		AssertBool(harness.Player.WorldEffects.InstancesRoot.GetChildren().OfType<LightningResidue>().Any(effect => effect.Visible)).IsTrue();

		// Wait until the Arcanist finishes casting, then test its Arcane Ward support cast on a Zealot ally.
		await TestFactories.AwaitPhysicsUntil(runner, () => !arcanist.AttackController.IsAttacking, 3);
		harness.Player.HurtBoxComponent.Invulnerable = true;
		var zealot = (EnemyBase)harness.Monsters.Spawn(TestFactories.Load<PackedScene>(ZealotScene), 3.0f);
		var ward = TestFactories.Load<StatusCondition>(ArcaneWard);
		float baseArmor = zealot.HurtBoxComponent.Armor;
		harness.ExecuteCommand("automation", value: 1);

		await TestFactories.AwaitPhysicsUntil(runner, () => zealot.BuffController.HasCondition(ward), 8);
		AssertFloat(zealot.HurtBoxComponent.Armor).IsGreater(baseArmor);
	}

	[TestCase]
	public async Task ArcanistStillFightsWhenHeroClosesWithinStandAndFightRange()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		// Within StandAndFightDistance (2.2 m), shooter tactics refuses retreat so the orb must stay eligible at close range.
		var arcanist = TestFactories.SpawnHarnessMonster(harness, ArcanistScene, 1.8f);
		var hits = TestFactories.FaceOff(harness, arcanist);
		AssertBool(harness.ExecuteCommand("automation", value: 1)).IsTrue();

		await TestFactories.AwaitPhysicsUntil(runner, () => hits.Count > 0, 4);
		AssertInt(hits.Count).IsGreater(0);
	}

	[TestCase]
	public async Task ZealotValidatesAndStrikesWithMace()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var zealot = TestFactories.SpawnHarnessMonster(harness, ZealotScene, 1.8f);
		var hits = TestFactories.FaceOff(harness, zealot);
		AssertString(string.Join("; ", MonsterSceneValidator.Validate(zealot))).IsEmpty();
		await TestFactories.AwaitPhysicsFrames(runner);

		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => hits.Count > 0, 3);
		AssertInt(hits.Count).IsGreater(0);
	}
}