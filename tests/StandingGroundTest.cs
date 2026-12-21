namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Standing-ground fields pool cleanly, outlive focus cancellation, skip flyers when GroundBorne is set, enforce
/// side-partitioned active caps without evicting opposing hazards or HoldWhileInside puddles, respect profile-owned
/// effects (<see cref="StandingGroundProfile.InheritParentEffects"/>), and apply status-only effects through Effect.ApplyDosed.
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class StandingGroundTest
{
	private const string GooPatchScene = "res://scenes/enemies/gelatinous_cube/goo_patch.tscn";

	[TestCase]
	public async Task GroundBorneStandingGroundSkipsFlyersAndAppliesStatusWithoutDirectHits()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;

		var walker = TestFactories.SpawnCombatMonster(harness.Arena, new Vector3(1.5f, 0, 0), "Walker");
		var flyer = TestFactories.SpawnCombatMonster(harness.Arena, new Vector3(-1.5f, 0, 0), "Flyer", "res://scenes/enemies/bat/giant_bat.tscn");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(walker);
		TestFactories.PrepareCombatMonster(flyer);

		int directHits = 0;
		walker.HurtBoxComponent.DamageResolved += (outcome, _, _) =>
		{
			if ((DamageOutcome)outcome == DamageOutcome.Damaged) directHits++;
		};

		var frostDef = TestFactories.Load<AreaDamageDefinition>("res://scenes/magic/water/frost_nova_definition.tres");
		AssertBool(AreaCastLifecycle.TryCaptureFrame(harness.Player, new SpellCastContext(harness.Player, null, SpellTargetIntent.Hostile,
			new SpellPower(1, new AttackStats(10, 10, 0))), harness.Player, new RandomNumberGenerator { Seed = 1 }, out var cast)).IsTrue();

		var field = LingeringAreaField.SpawnStandingGround(harness.Player, harness.Player, cast, frostDef, frostDef.Ground,
			new SpellPower(2, new AttackStats(10, 10, 0)), cast.Origin, cast.Facing);
		AssertObject(field).IsNotNull();

		await TestFactories.AwaitPhysicsUntil(runner, () => walker.Slowed, 1.5f);
		AssertBool(walker.Slowed).IsTrue();
		AssertBool(walker.Frozen).IsFalse(); // InheritParentEffects=false: frost ground chills without freezing.
		AssertBool(TestFactories.IsMarked(walker)).IsFalse();
		AssertBool(flyer.Slowed).IsFalse();
		AssertInt(directHits).IsEqual(0);
	}

	[TestCase]
	public async Task TremorQuakingGroundSlowsWithoutDamagePushOrStagger()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;

		var walker = TestFactories.SpawnCombatMonster(harness.Arena, new Vector3(1.5f, 0, 0), "Walker");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(walker);

		var tremorDef = TestFactories.Load<AreaDamageDefinition>("res://scenes/magic/earth/tremor_combat.tres");
		AssertBool(AreaCastLifecycle.TryCaptureFrame(harness.Player, new SpellCastContext(harness.Player, null, SpellTargetIntent.Hostile,
			new SpellPower(2, new AttackStats(10, 10, 0))), harness.Player, new RandomNumberGenerator { Seed = 1 }, out var cast)).IsTrue();

		var field = LingeringAreaField.SpawnStandingGround(harness.Player, harness.Player, cast, tremorDef, tremorDef.Ground,
			new SpellPower(2, new AttackStats(10, 10, 0)), cast.Origin, cast.Facing);
		AssertObject(field).IsNotNull();

		await TestFactories.AwaitPhysicsSeconds(runner, 1.5f);
		AssertBool(walker.BuffController.HasState(ActorState.Slowed)).IsTrue();
		AssertFloat(walker.HealthComponent.CurrentHealth).IsEqual(50);
		field.End();
		AssertBool(walker.BuffController.HasState(ActorState.Slowed)).IsFalse();
		AssertBool(walker.MovementComponent.IsPushed).IsFalse();
		AssertFloat(walker.HurtBoxComponent.Poise.Current).IsEqual(walker.HurtBoxComponent.Poise.Maximum);
	}

	[TestCase]
	public async Task StandingGroundCapEvictsSameSideOnlyAndIgnoresHoldPatches()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;

		var monster = TestFactories.SpawnCombatMonster(harness.Arena, new Vector3(8, 0, 0), "Caster");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(monster);

		var puddle = ScenePool.Spawn<LingeringAreaField>(TestFactories.Load<PackedScene>(GooPatchScene), harness.Arena);
		puddle.GlobalPosition = new Vector3(-6, 0, 0);

		var fireballDef = TestFactories.Load<TargetedSpellDefinition>("res://scenes/magic/fire/fireball_combat.tres");
		var profile = fireballDef.Ground;
		var monsterDef = new AreaDamageDefinition
		{
			SpellName = "Monster Flame Patch",
			Element = DamageElement.Fire,
			DamageScaleByLevel = [0.5f],
			Effects = fireballDef.Effects,
			Ground = profile
		};
		AssertBool(AreaCastLifecycle.TryCaptureFrame(monster, new SpellCastContext(monster, null, SpellTargetIntent.Hostile,
			new SpellPower(1, new AttackStats(5, 5, 0))), monster, new RandomNumberGenerator { Seed = 2 }, out var mCast)).IsTrue();
		var monsterField = LingeringAreaField.SpawnStandingGround(monster, monster, mCast, monsterDef, profile,
			new SpellPower(1, new AttackStats(5, 5, 0)), monster.GlobalPosition, monster.GlobalPosition);

		AssertBool(AreaCastLifecycle.TryCaptureFrame(harness.Player, new SpellCastContext(harness.Player, null, SpellTargetIntent.Hostile,
			new SpellPower(1, new AttackStats(5, 5, 0))), harness.Player, new RandomNumberGenerator { Seed = 3 }, out var pCast)).IsTrue();
		var sharedVisibility = AreaVisibility.Capture(pCast.World, pCast.Origin, 4, 64);
		for (int i = 0; i < StandingGroundCap.MaxPerSide + 2; i++)
		{
			LingeringAreaField.SpawnStandingGround(harness.Player, harness.Player, pCast, fireballDef, profile,
				new SpellPower(1, new AttackStats(5, 5, 0)), new Vector3(-3 - i * 0.2f, 0, 0), Vector3.Forward,
				sharedVisibility: sharedVisibility);
		}

		await TestFactories.AwaitPhysicsFrames(runner, 2);
		var fields = runner.Scene().GetTree().GetNodesInGroup(StandingGroundCap.GroupName).OfType<LingeringAreaField>().ToArray();
		int heroFields = fields.Count(f => f.IsPlayerSide && !f.HasEnded);
		AssertInt(heroFields).IsEqual(StandingGroundCap.MaxPerSide);
		AssertBool(GodotObject.IsInstanceValid(monsterField) && !monsterField.HasEnded).IsTrue();
		AssertBool(GodotObject.IsInstanceValid(puddle) && !puddle.HasEnded).IsTrue();

		ScenePool.Despawn(puddle);
	}

	[TestCase]
	public void MagicStaffGrantsTierScaledCrystalResistance()
	{
		var fireCrystal = TestFactories.Load<SpellCrystal>("res://scenes/items/crystals/crystal_fireball.tres").Definition;
		var waterCrystal = TestFactories.Load<SpellCrystal>("res://scenes/items/crystals/crystal_frost_nova.tres").Definition;

		var tier1 = (MagicStaff)TestFactories.Load<MagicStaff>("res://scenes/items/weapons/wand.tres").Duplicate();
		var tier2 = (MagicStaff)TestFactories.Load<MagicStaff>("res://scenes/items/weapons/staff_skeleton.tres").Duplicate();
		var tier5 = (MagicStaff)TestFactories.Load<MagicStaff>("res://scenes/items/weapons/staff/staff_archmage.tres").Duplicate();

		tier1.Crystal = fireCrystal;
		tier2.Crystal = fireCrystal;
		tier5.Crystal = fireCrystal;

		AssertBool(tier1.StatModifiers.Any(m => m.Stat == StatType.FireResistance)).IsFalse();
		AssertFloat(tier2.StatModifiers.First(m => m.Stat == StatType.FireResistance).Value).IsEqualApprox(0.05f, 0.0001f);
		AssertFloat(tier5.StatModifiers.First(m => m.Stat == StatType.FireResistance).Value).IsEqualApprox(0.20f, 0.0001f);

		tier5.Socket(waterCrystal);
		AssertBool(tier5.StatModifiers.Any(m => m.Stat == StatType.FireResistance)).IsFalse();
		AssertFloat(tier5.StatModifiers.First(m => m.Stat == StatType.WaterResistance).Value).IsEqualApprox(0.20f, 0.0001f);
	}

	[TestCase]
	public async Task TremorPushesACenteredTargetAlongTheCastersFacing()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var target = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(1, 0, 0), "Centered");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(target);
		target.GlobalPosition = harness.Player.GlobalPosition;
		Vector3 facing = (-harness.Player.GlobalBasis.Z).Horizontal().Normalized();
		AssertBool(TestFactories.CastSpell(harness, "Tremor", 1, seed: 6)).IsTrue();
		target.MovementComponent._PhysicsProcess(1.0 / 60);
		AssertFloat(target.MovementComponent.Velocity.Dot(facing)).IsGreater(0.9f);
	}

	[TestCase]
	public async Task TremorForcesAFrozenActorOutwardWhileStillUnableToAct()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var monster = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(2, 0, 0), "Frozen");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(monster);
		monster.Frozen = true;
		Vector3 before = monster.GlobalPosition;
		AssertBool(TestFactories.CastSpell(harness, "Tremor", 1, seed: 3)).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => monster.HealthComponent.CurrentHealth < 50, 2);
		monster.MovementComponent.SetPhysicsProcess(true);
		await TestFactories.AwaitPhysicsUntil(runner, () => monster.GlobalPosition.X > before.X + 0.05f, 2);
		AssertBool(monster.Frozen).IsTrue();
		AssertBool(monster.ActionGate.IsStatusLocked).IsTrue();
	}

	[TestCase]
	public async Task StatusGroundSkipsInvulnerableTargetsAndMatchesBodyEdges()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;

		var frostDef = TestFactories.Load<AreaDamageDefinition>("res://scenes/magic/water/frost_nova_definition.tres");
		var tremorDef = TestFactories.Load<AreaDamageDefinition>("res://scenes/magic/earth/tremor_combat.tres");
		float frostRadius = frostDef.Ground.RadiusAt(2);
		Vector3 origin = harness.Player.GlobalPosition;

		var invulnerable = TestFactories.SpawnCombatMonster(harness.Arena, origin + new Vector3(1.5f, 0, 0), "Invulnerable");
		// Center sits outside the 3.5 m patch while its 0.5 m body overlaps it, exercising footprint visibility.
		var edgeOverlap = TestFactories.SpawnCombatMonster(harness.Arena, origin + new Vector3(-(frostRadius + 0.2f), 0, 0), "EdgeOverlap");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(invulnerable);
		TestFactories.PrepareCombatMonster(edgeOverlap);
		invulnerable.HurtBoxComponent.Invulnerable = true;

		AssertBool(AreaCastLifecycle.TryCaptureFrame(harness.Player, new SpellCastContext(harness.Player, null, SpellTargetIntent.Hostile,
			new SpellPower(2, new AttackStats(10, 10, 0))), harness.Player, new RandomNumberGenerator { Seed = 1 }, out var cast)).IsTrue();

		var frostField = LingeringAreaField.SpawnStandingGround(harness.Player, harness.Player, cast, frostDef, frostDef.Ground,
			new SpellPower(2, new AttackStats(10, 10, 0)), cast.Origin, cast.Facing);
		var tremorField = LingeringAreaField.SpawnStandingGround(harness.Player, harness.Player, cast, tremorDef, tremorDef.Ground,
			new SpellPower(2, new AttackStats(10, 10, 0)), cast.Origin, cast.Facing);
		AssertObject(frostField).IsNotNull();
		AssertObject(tremorField).IsNotNull();

		await TestFactories.AwaitPhysicsUntil(runner, () => edgeOverlap.Slowed, 1.5f);
		AssertBool(edgeOverlap.Slowed).IsTrue();
		AssertBool(invulnerable.Slowed).IsFalse();
	}
}
