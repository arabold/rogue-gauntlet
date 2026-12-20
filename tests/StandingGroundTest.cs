namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Standing-ground fields pool cleanly, outlive focus cancellation, skip flyers when GroundBorne is set, enforce
/// side-partitioned active caps without evicting opposing hazards or HoldWhileInside puddles, and apply status-only
/// effects through Effect.ApplyDosed.
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class StandingGroundTest
{
	private const string FireWallVisual = "res://scenes/magic/fire/fire_wall.tscn";
	private const string FireVisual = "res://scenes/magic/fire/flame_burst.tscn";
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

		var slow = new StateEffect { State = ActorState.Slowed, AmountByLevel = [2.0f], Look = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/chilled.tres") };
		var def = new AreaDamageDefinition
		{
			SpellName = "Test Frost Patch",
			Element = DamageElement.Water,
			Effects = [slow],
			RadiusByLevel = [4.0f],
			DamageScaleByLevel = [1.0f],
		};
		var profile = new StandingGroundProfile
		{
			Shape = StandingGroundShape.Circle,
			VisualScene = TestFactories.Load<PackedScene>(FireVisual),
			RadiusByLevel = [4.0f],
			DurationByLevel = [4.0f],
			TickInterval = 0.25f,
			AppliesStatusOnly = true,
			GroundBorne = true
		};

		AssertBool(AreaCastLifecycle.TryCaptureFrame(harness.Player, new SpellCastContext(harness.Player, null, SpellTargetIntent.Hostile,
			new SpellPower(1, new AttackStats(10, 10, 0))), harness.Player, new RandomNumberGenerator { Seed = 1 }, out var cast)).IsTrue();

		var field = LingeringAreaField.SpawnStandingGround(harness.Player, harness.Player, cast, def, profile,
			new SpellPower(1, new AttackStats(10, 10, 0)), cast.Origin, cast.Facing);
		AssertObject(field).IsNotNull();

		await TestFactories.AwaitPhysicsUntil(runner, () => walker.Slowed, 1.5f);
		AssertBool(walker.Slowed).IsTrue();
		AssertBool(flyer.Slowed).IsFalse();
		AssertInt(directHits).IsEqual(0);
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

		var spell = TestFactories.GetSpell<LingeringAreaSpell>(harness, "Fire Wall");
		var profile = ((StandingGroundDelivery)spell.Definition.Delivery).Profile;
		var monsterDef = new LingeringAreaDefinition
		{
			SpellName = "Monster Flame Strip",
			Element = DamageElement.Fire,
			DamageScaleByLevel = [0.5f],
			Effects = spell.Definition.Effects,
			Delivery = new StandingGroundDelivery { Profile = profile }
		};
		AssertBool(AreaCastLifecycle.TryCaptureFrame(monster, new SpellCastContext(monster, null, SpellTargetIntent.Hostile,
			new SpellPower(1, new AttackStats(5, 5, 0))), monster, new RandomNumberGenerator { Seed = 2 }, out var mCast)).IsTrue();
		var monsterVisual = TestFactories.Load<PackedScene>(FireWallVisual).Instantiate<FireWallVisual>();
		monsterVisual.ConfigureWall(1, 4, 1.25f, 8f);
		var monsterWall = LingeringAreaField.SpawnStandingGroundStrip(monster, monster, mCast, monsterDef,
			(StandingGroundDelivery)monsterDef.Delivery, profile, new SpellPower(1, new AttackStats(5, 5, 0)),
			monsterVisual, monster.GlobalPosition, Vector3.Right, Vector3.Forward, 2, 0.625f,
			AreaVisibility.Capture(mCast.World, monster.GlobalPosition, 4, 64));

		for (int i = 0; i < StandingGroundCap.MaxPerSide + 2; i++)
			AssertBool(TestFactories.CastSpell(harness, spell.DisplayName, 1)).IsTrue();

		await TestFactories.AwaitPhysicsFrames(runner, 2);
		var fields = runner.Scene().GetTree().GetNodesInGroup(StandingGroundCap.GroupName).OfType<LingeringAreaField>().ToArray();
		int heroFields = fields.Count(f => f.IsPlayerSide && !f.HasEnded);
		AssertInt(heroFields).IsEqual(StandingGroundCap.MaxPerSide);
		AssertBool(GodotObject.IsInstanceValid(monsterWall) && !monsterWall.HasEnded).IsTrue();
		AssertBool(GodotObject.IsInstanceValid(puddle) && !puddle.HasEnded).IsTrue();

		ScenePool.Despawn(puddle);
	}

	[TestCase]
	public void MagicStaffGrantsTierScaledCrystalResistance()
	{
		var fireCrystal = TestFactories.Load<SpellCrystal>("res://scenes/items/crystals/crystal_fireball.tres").Definition;
		var arcaneCrystal = TestFactories.Load<SpellCrystal>("res://scenes/items/crystals/crystal_life_drain.tres").Definition;

		var tier1 = (MagicStaff)TestFactories.Load<MagicStaff>("res://scenes/items/weapons/wand.tres").Duplicate();
		var tier2 = (MagicStaff)TestFactories.Load<MagicStaff>("res://scenes/items/weapons/staff_skeleton.tres").Duplicate();
		var tier5 = (MagicStaff)TestFactories.Load<MagicStaff>("res://scenes/items/weapons/staff/staff_archmage.tres").Duplicate();

		tier1.Crystal = fireCrystal;
		tier2.Crystal = fireCrystal;
		tier5.Crystal = fireCrystal;

		AssertBool(tier1.StatModifiers.Any(m => m.Stat == StatType.FireResistance)).IsFalse();
		AssertFloat(tier2.StatModifiers.First(m => m.Stat == StatType.FireResistance).Value).IsEqualApprox(0.05f, 0.0001f);
		AssertFloat(tier5.StatModifiers.First(m => m.Stat == StatType.FireResistance).Value).IsEqualApprox(0.20f, 0.0001f);

		tier5.Socket(arcaneCrystal);
		AssertBool(tier5.StatModifiers.Any(m => m.Stat == StatType.FireResistance)).IsFalse();
		AssertBool(tier5.StatModifiers.Any(m => m.Stat == StatType.EarthResistance || m.Stat == StatType.AirResistance || m.Stat == StatType.WaterResistance)).IsFalse();
	}
}
