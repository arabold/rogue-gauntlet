namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Boss and caster kit integration tests: Skeleton Mage kit, Forsaken Warden Falling Rock ring, Minotaur Bellow &amp;
/// resistances, Gelatinous Cube two-stage Divide, Stone Golem Seismic Slam, Vampire Overlord
/// Life Drain/bats, and Horned Demon Hellfire Rain unblockable rings + per-strike Burning Ground.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public partial class BossAndCasterKitsTest
{
	private const string SummonedSkeletonScene = "res://scenes/enemies/skeleton/skeleton_summoned.tscn";
	private const string MinotaurScene = "res://scenes/enemies/minotaur/minotaur.tscn";
	private const string CubeScene = "res://scenes/enemies/gelatinous_cube/gelatinous_cube.tscn";
	private const string SummonedBlobScene = "res://scenes/enemies/slime/acid_blob_summoned.tscn";
	private const string GolemScene = "res://scenes/enemies/golem/stone_golem.tscn";
	private const string VampireScene = "res://scenes/enemies/vampire_overlord/vampire_overlord.tscn";
	private const string SummonedBatScene = "res://scenes/enemies/bat/bat_summoned.tscn";
	private const string DemonScene = "res://scenes/enemies/demon/demon.tscn";

	[TestCase]
	public async Task SkeletonMageFiresDeathCoilRaisesMinionsAndEnfeeblesWithWeakened()
	{
		var (runner, harness, mage) = await TestFactories.StageHarnessMonster(TestFactories.MageScene, 7.0f, ai: false);
		using var scope = runner;
		var actions = mage.Definition.Behavior.Combat.Actions;
		var bolt = actions.OfType<MonsterAttackAction>().First(a => a.ResourceName == "Death Coil");
		float heroHp = harness.Player.HealthComponent.CurrentHealth;
		AssertBool(mage.AttackController.TryPrepareAttack(bolt.Attack, bolt.Style, bolt.Duration, out var prepared)
			&& mage.AttackController.StartAttack(prepared, new AttackStats(3, 3, 0), 4)).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => harness.Player.HealthComponent.CurrentHealth < heroHp, 2);
		await TestFactories.AwaitPhysicsUntil(runner, () => !mage.AttackController.IsAttacking, 2);

		var raise = actions.OfType<MonsterSpellAction>().First(a => a.ResourceName == "Raise Minion");
		AssertBool(mage.SpellCaster.TryResolve(raise.Spell, raise, 1, out var summon)).IsTrue();
		AssertInt((int)summon.Warning(1).Shape).IsEqual((int)AttackWarningShape.None);
		var ctx = TestFactories.EnemyContextFor(mage, harness.Player);
		AssertInt((int)raise.TryStart(ctx, harness.Player, out _)).IsEqual((int)ActorActionRequestResult.Success);
		await TestFactories.AwaitPhysicsUntil(runner, () =>
			harness.Arena.GetChildren().OfType<EnemyBase>().Any(e => e.SceneFilePath == SummonedSkeletonScene), 3);
		var risen = harness.Arena.GetChildren().OfType<EnemyBase>().First(e => e.SceneFilePath == SummonedSkeletonScene);
		AssertBool(risen.DeathComponent.RewardsEnabled).IsFalse();
		var origin = risen.GlobalPosition;
		AssertFloat((-risen.GlobalBasis.Z).Dot((harness.Player.GlobalPosition - origin).Horizontal().Normalized())).IsGreater(.99f);
		AssertBool(risen.EnemyBehaviorComponent.TryAttack()).IsFalse();

		await TestFactories.AwaitPhysicsUntil(runner, () => !mage.AttackController.IsAttacking, 2);
		var enfeeble = actions.OfType<MonsterSpellAction>().First(a => a.ResourceName == "Enfeeble");
		AssertInt((int)enfeeble.TryStart(ctx, harness.Player, out _)).IsEqual((int)ActorActionRequestResult.Success);
		var weakened = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/weakened.tres");
		await TestFactories.AwaitPhysicsUntil(runner, () => harness.Player.BuffController.HasCondition(weakened), 2);
		AssertFloat(risen.GlobalPosition.HorizontalDistanceTo(origin)).IsLess(.1f);
		await TestFactories.AwaitPhysicsUntil(runner, () => risen.EnemyBehaviorComponent.CurrentAction != EnemyAction.Spawning, 5);
		AssertBool(harness.Player.BuffController.HasCondition(weakened)).IsTrue();
	}

	[TestCase]
	public async Task FallingRockLocksEachWarningAndRetargetsOnlyAfterLanding()
	{
		var (runner, harness, warden) = await TestFactories.StageHarnessMonster(TestFactories.WardenScene, 12.0f, ai: false);
		using var scope = runner;
		var action = warden.Definition.Behavior.Combat.Actions.OfType<MonsterSpellAction>().First(a => a.ResourceName == "Falling Rock");
		AssertBool(warden.SpellCaster.TryResolve(action.Spell, action, 1, out var spell)).IsTrue();
		var targeted = (TargetedSpell)spell;
		AssertInt((int)targeted.Warning(1).Shape).IsEqual((int)AttackWarningShape.None);

		warden.HealthComponent.TakeDamage(warden.HealthComponent.MaxHealth * 0.55f);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		float startHp = harness.Player.HealthComponent.CurrentHealth;
		var ctx = TestFactories.EnemyContextFor(warden, harness.Player);
		AssertInt((int)action.TryStart(ctx, harness.Player, out _)).IsEqual((int)ActorActionRequestResult.Success);

		StrikeLandingMarker Warning() => targeted.VisualRoot.GetChildren().SelectMany(g => g.GetChildren())
			.OfType<StrikeLandingMarker>().SingleOrDefault(m => m.Visible);
		Vector3 origin = harness.Player.GlobalPosition;
		Vector3 caster = warden.GlobalPosition;
		int slams = 0;
		void CountSlam(in CameraImpulseRequest request)
		{
			if (request.Position.HorizontalDistanceTo(caster) < 5) slams++;
		}
		harness.SubscribeUntilExit(SignalBus.Instance, _ => SignalBus.CameraImpulseRequested += CountSlam,
			_ => SignalBus.CameraImpulseRequested -= CountSlam);
		await TestFactories.AwaitPhysicsUntil(runner, () => Warning() != null, 2);
		AssertInt(slams).IsEqual(1);
		AssertInt((int)Warning().ThreatTier).IsEqual((int)AttackThreatTier.Unblockable);
		TestFactories.PlaceAt(harness.Player, origin + Vector3.Right * 4);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertFloat(Warning().GlobalPosition.HorizontalDistanceTo(origin)).IsLess(.1f);
		await TestFactories.AwaitPhysicsUntil(runner, () => Warning() == null, 1.2f);
		await TestFactories.AwaitPhysicsUntil(runner, () => Warning() != null, 1);
		AssertFloat(Warning().GlobalPosition.HorizontalDistanceTo(harness.Player.GlobalPosition)).IsLess(.1f);
		AssertFloat(harness.Player.HealthComponent.CurrentHealth).IsEqual(startHp);
		TestFactories.PlaceAt(harness.Player, origin);
		await TestFactories.AwaitPhysicsUntil(runner, () => Warning() == null, 1.2f);
		await TestFactories.AwaitPhysicsUntil(runner, () => Warning() != null, 1);
		AssertFloat(harness.Player.HealthComponent.CurrentHealth).IsEqual(startHp);
		await TestFactories.AwaitPhysicsUntil(runner, () => harness.Player.HealthComponent.CurrentHealth < startHp, 2);
		AssertBool(Warning() == null).IsTrue();
		AssertInt(slams).IsEqual(1);
	}

	[TestCase]
	public async Task StoneGolemSeismicSlamHitsTheHero()
	{
		var (runner, harness, golem) = await TestFactories.StageHarnessMonster(GolemScene, 3.0f, ai: false);
		using var scope = runner;
		harness.Player.Stats.BaseMaxHealth = 500;
		harness.Player.HealthComponent.SetHealth(500, harness.Player.Stats.MaxHealth);
		var actions = golem.Definition.Behavior.Combat.Actions;
		var slam = actions.OfType<MonsterAttackAction>().First(a => a.ResourceName == "Seismic Slam");
		float hpBefore = harness.Player.HealthComponent.CurrentHealth;
		AssertBool(golem.AttackController.TryPrepareAttack(slam.Attack, slam.Style, slam.Duration, out var prepared)
			&& golem.AttackController.StartAttack(prepared, new AttackStats(15, 15, 0), 4)).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => harness.Player.HealthComponent.CurrentHealth < hpBefore, 3);
		AssertFloat(harness.Player.HealthComponent.CurrentHealth).IsLess(hpBefore);
		AssertBool(harness.Player.BuffController.HasState(ActorState.Stunned)).IsTrue();
		float distance = harness.Player.GlobalPosition.DistanceTo(golem.GlobalPosition);

		// The ground breaks where its fists land, well ahead of its feet, and clears away again.
		Node3D[] Broken() => harness.GetTree().Root.FindChildren("*", "Node3D", true, false).OfType<Node3D>()
			.Where(n => n is IAreaSpellVisual && !n.IsQueuedForDeletion()).ToArray();
		await TestFactories.AwaitPhysicsUntil(runner, () => Broken().Length > 0, 1);
		Vector3 crater = Broken().Single().GlobalPosition - golem.GlobalPosition;
		AssertFloat(crater.Dot(-golem.GlobalBasis.Z)).IsGreater(1.5f);
		// It throws the hero back and lets go of them before the golem has recovered.
		await TestFactories.AwaitPhysicsUntil(runner, () => !harness.Player.BuffController.HasState(ActorState.Stunned), 1);
		AssertBool(golem.AttackController.IsAttacking).IsTrue();
		AssertFloat(harness.Player.GlobalPosition.DistanceTo(golem.GlobalPosition)).IsGreater(distance + 1.5f);
		await TestFactories.AwaitPhysicsUntil(runner, () => Broken().Length == 0, 4);
	}

	[TestCase]
	public async Task VampireOverlordLifeDrainTethersAndHealsAndCallsBats()
	{
		var (runner, harness, vamp) = await TestFactories.StageHarnessMonster(VampireScene, 6.0f, ai: false);
		using var scope = runner;
		vamp.HealthComponent.SetHealth(vamp.HealthComponent.MaxHealth - 50f, vamp.HealthComponent.MaxHealth);
		float startVampHp = vamp.HealthComponent.CurrentHealth;
		float startHeroHp = harness.Player.HealthComponent.CurrentHealth;
		var drain = vamp.Definition.Behavior.Combat.Actions.OfType<MonsterSpellAction>().First(a => a.ResourceName == "Life Drain");
		AssertBool(vamp.SpellCaster.TryResolve(drain.Spell, drain, 1, out var drainSpell)).IsTrue();
		var lifeDrain = (LifeDrainSpell)drainSpell;
		var ctx = TestFactories.EnemyContextFor(vamp, harness.Player);
		AssertInt((int)drain.TryStart(ctx, harness.Player, out _)).IsEqual((int)ActorActionRequestResult.Success);
		await TestFactories.AwaitPhysicsUntil(runner, () => lifeDrain.VisualRoot.GetChildren().OfType<DrainBeamVisual>().Any(), 3);
		await TestFactories.AwaitPhysicsUntil(runner, () => vamp.HealthComponent.CurrentHealth > startVampHp, 3);
		AssertFloat(harness.Player.HealthComponent.CurrentHealth).IsLess(startHeroHp);
		AssertFloat(vamp.HealthComponent.CurrentHealth).IsGreater(startVampHp);

		await TestFactories.AwaitPhysicsUntil(runner, () => !vamp.AttackController.IsAttacking, 2);
		var callBats = vamp.Definition.Behavior.Combat.Actions.OfType<MonsterSpellAction>().First(a => a.ResourceName == "Call Bats");
		AssertInt((int)callBats.TryStart(ctx, harness.Player, out _)).IsEqual((int)ActorActionRequestResult.Success);
		await TestFactories.AwaitPhysicsUntil(runner, () =>
			harness.Arena.GetChildren().OfType<EnemyBase>().Any(e => e.SceneFilePath == SummonedBatScene), 3);
		var bats = harness.Arena.GetChildren().OfType<EnemyBase>().Where(e => e.SceneFilePath == SummonedBatScene).ToArray();
		foreach (var bat in bats)
		{
			var toHero = (harness.Player.GlobalPosition - bat.GlobalPosition).Horizontal().Normalized();
			AssertFloat((-bat.GlobalBasis.Z).Dot(toHero)).IsGreater(.99f);
			AssertBool(bat.EnemyBehaviorComponent.TryAttack()).IsFalse();
		}
		await TestFactories.AwaitPhysicsUntil(runner, () => bats.All(b => b.EnemyBehaviorComponent.CurrentAction != EnemyAction.Spawning), 2);
	}

	[TestCase]
	public async Task HornedDemonHellfireRainSpawnsUnblockableMarkerMeteorAndPerStrikeBurningGround()
	{
		var (runner, harness, demon) = await TestFactories.StageHarnessMonster(DemonScene, 7.0f, ai: false);
		using var scope = runner;
		harness.Player.Stats.BaseMaxHealth = 500;
		harness.Player.HealthComponent.SetHealth(500, harness.Player.Stats.MaxHealth);
		demon.HealthComponent.TakeDamage(demon.HealthComponent.MaxHealth * 0.55f);
		await TestFactories.AwaitPhysicsFrames(runner, 2);

		var rain = demon.Definition.Behavior.Combat.Actions.OfType<MonsterSpellAction>().First(a => a.ResourceName == "Hellfire Rain");
		AssertBool(demon.SpellCaster.TryResolve(rain.Spell, rain, 1, out var rainSpell)).IsTrue();
		var targeted = (TargetedSpell)rainSpell;
		var ctx = TestFactories.EnemyContextFor(demon, harness.Player);
		AssertInt((int)rain.TryStart(ctx, harness.Player, out _)).IsEqual((int)ActorActionRequestResult.Success);

		StrikeLandingMarker Warning() => targeted.VisualRoot.GetChildren().SelectMany(g => g.GetChildren())
			.OfType<StrikeLandingMarker>().SingleOrDefault(m => m.Visible);
		await TestFactories.AwaitPhysicsUntil(runner, () => Warning() != null, 2);
		AssertInt((int)Warning().ThreatTier).IsEqual((int)AttackThreatTier.Unblockable);
		Vector3 first = Warning().GlobalPosition;
		Vector3 away = (first - demon.GlobalPosition).Normalized();
		Vector3 sidestep = first + away.Cross(Vector3.Up) * 4;
		harness.Player.GlobalPosition = sidestep;
		harness.Player.ResetPhysicsInterpolation();
		await TestFactories.AwaitPhysicsUntil(runner, () => Warning() == null, 2);
		AssertObject(TestFactories.NearestPatch(harness, first)).IsNull();
		await TestFactories.AwaitPhysicsUntil(runner, () => Warning() != null, 2);
		AssertFloat(Warning().GlobalPosition.HorizontalDistanceTo(sidestep)).IsLess(.25f);
		AssertFloat(TestFactories.NearestPatch(harness, first).GlobalPosition.HorizontalDistanceTo(first)).IsLess(.25f);

		// Leaving reach still lets the committed meteor land, but stops any further pursuit.
		harness.Player.GlobalPosition = first + away * 7;
		harness.Player.ResetPhysicsInterpolation();
		await TestFactories.AwaitPhysicsUntil(runner, () => !targeted.IsPhysicsProcessing(), 2);
		AssertFloat(TestFactories.NearestPatch(harness, sidestep).GlobalPosition.HorizontalDistanceTo(sidestep)).IsLess(.25f);

		// Staying in reach on a second cast keeps the rain going for five to ten seconds.
		harness.Player.HurtBoxComponent.Invulnerable = true;
		harness.Player.GlobalPosition = first;
		harness.Player.ResetPhysicsInterpolation();
		AssertInt((int)rain.TryStart(ctx, harness.Player, out _)).IsEqual((int)ActorActionRequestResult.Success);
		await TestFactories.AwaitPhysicsUntil(runner, () => Warning() != null, 2);
		await TestFactories.AwaitPhysicsSeconds(runner, 5);
		AssertBool(targeted.IsPhysicsProcessing()).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => !targeted.IsPhysicsProcessing(), 5);
	}

	[TestCase]
	public async Task CubeDivideAtOneAndTwoThirdsAndMinotaurBellowAndElementalTradeoffsWork()
	{
		var (runner, harness, cube) = await TestFactories.StageHarnessMonster(CubeScene, 5.0f, ai: false);
		using var scope = runner;
		EnemyBase[] Blobs() => harness.Arena.GetChildren().OfType<EnemyBase>().Where(e => e.SceneFilePath == SummonedBlobScene).ToArray();
		var divideFirst = cube.Definition.Behavior.Combat.Actions.OfType<MonsterSpellAction>().First(a => a.ResourceName == "Divide");
		var divideSecond = cube.Definition.Behavior.Combat.Actions.OfType<MonsterSpellAction>().First(a => a.ResourceName == "Divide (Second Split)");

		// Dropping past 1/3 health lost (<= 67%) reaches phase 1 and splits two Acid Blobs.
		cube.HealthComponent.TakeDamage(cube.HealthComponent.MaxHealth * 0.40f);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertInt(cube.HealthPhases.CurrentPhase).IsEqual(1);
		var cubeCtx = TestFactories.EnemyContextFor(cube, harness.Player);
		AssertInt((int)divideFirst.TryStart(cubeCtx, cube, out _)).IsEqual((int)ActorActionRequestResult.Success);
		await TestFactories.AwaitPhysicsUntil(runner, () => Blobs().Length == 2, 3);
		foreach (var blob in Blobs())
		{
			AssertFloat(blob.GlobalBasis.Z.Dot(cube.GlobalBasis.Z)).IsGreater(.99f);
			AssertBool(blob.EnemyBehaviorComponent.TryAttack()).IsFalse();
		}
		await TestFactories.AwaitPhysicsUntil(runner, () => !cube.AttackController.IsAttacking, 2);

		// Dropping past 2/3 health lost (<= 33%) reaches phase 2 and splits two more Acid Blobs (4 alive total).
		cube.HealthComponent.TakeDamage(cube.HealthComponent.MaxHealth * 0.35f);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertInt(cube.HealthPhases.CurrentPhase).IsEqual(2);
		AssertInt((int)divideSecond.TryStart(cubeCtx, cube, out _)).IsEqual((int)ActorActionRequestResult.Success);
		await TestFactories.AwaitPhysicsUntil(runner, () => Blobs().Length == 4, 3);
		await TestFactories.AwaitPhysicsUntil(runner, () => Blobs().All(b => b.EnemyBehaviorComponent.CurrentAction != EnemyAction.Spawning), 2);
		AssertInt(divideFirst.MaxUses).IsEqual(1);
		AssertInt(divideSecond.MaxUses).IsEqual(1);

		var minotaur = TestFactories.SpawnHarnessMonster(harness, MinotaurScene, 6.0f);
		AssertFloat(minotaur.HurtBoxComponent.Resistance(DamageElement.Water)).IsGreater(0f);
		AssertFloat(minotaur.HurtBoxComponent.Resistance(DamageElement.Fire)).IsLess(0f);
		minotaur.HealthComponent.TakeDamage(minotaur.HealthComponent.MaxHealth * 0.55f);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		var bellow = minotaur.Definition.Behavior.Combat.Actions.OfType<MonsterSpellAction>().First(a => a.ResourceName == "Bellow");
		var minCtx = TestFactories.EnemyContextFor(minotaur, harness.Player);
		float speedBefore = minotaur.MovementComponent.LocomotionSpeed;
		AssertInt((int)bellow.TryStart(minCtx, minotaur, out _)).IsEqual((int)ActorActionRequestResult.Success);
		await TestFactories.AwaitPhysicsUntil(runner, () => minotaur.MovementComponent.LocomotionSpeed > speedBefore * 1.15f, 2);
	}
}