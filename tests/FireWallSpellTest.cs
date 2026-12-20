namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Fire Wall places a world-owned static burning strip ahead of the caster, scales width and damage by tier, stops at
/// non-walkable tiles, hits flyers, outlives focus cancellation, and shares tick cooldowns across coexisting walls.
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class FireWallSpellTest
{
	[TestCase]
	public async Task FireWallDamagesAndIgnitesEnemiesInsideAndScalesWidthWithTier()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;

		// Player faces -Z by default; ForwardOffset is 3.0 m ahead at (0, 0, -3).
		harness.Player.GlobalRotation = Vector3.Zero;
		var inside = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(0, 0, -3), "Inside");
		var t1Flank = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(2.6f, 0, -3), "T1Flank");
		var wideFlank = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(11.0f, 0, -3), "WideFlank");
		var outside = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(0, 0, 2.5f), "Outside");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(inside);
		TestFactories.PrepareCombatMonster(t1Flank);
		TestFactories.PrepareCombatMonster(wideFlank);
		TestFactories.PrepareCombatMonster(outside);

		var spell = TestFactories.GetSpell<LingeringAreaSpell>(harness, "Fire Wall");

		// Level 1 (width 6.0 m, half-width 3.0 to the body's edge): hits center and 2.6 m flank, misses 11 m wide flank and behind-caster enemy.
		AssertBool(TestFactories.CastSpell(harness, spell.DisplayName, 1)).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => inside.HealthComponent.CurrentHealth < 50 && inside.Burning && t1Flank.HealthComponent.CurrentHealth < 50);
		AssertFloat(wideFlank.HealthComponent.CurrentHealth).IsEqual(50);
		AssertFloat(outside.HealthComponent.CurrentHealth).IsEqual(50);

		float level1Damage = 50 - inside.HealthComponent.CurrentHealth;
		// World-owned standing ground outlives focus cancellation; clear active fields manually before starting the Level 5 check.
		spell.Cancel();
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		var activeWalls = runner.Scene().GetTree().GetNodesInGroup(StandingGroundCap.GroupName).OfType<LingeringAreaField>().ToArray();
		AssertInt(activeWalls.Length).IsEqual(1);
		foreach (var wall in activeWalls) wall.End();
		await TestFactories.AwaitPhysicsUntil(runner, () => !inside.Burning, 3.0f);
		float settled = inside.HealthComponent.CurrentHealth;
		await TestFactories.AwaitPhysicsSeconds(runner, 1.0f);
		AssertFloat(inside.HealthComponent.CurrentHealth).IsEqual(settled);

		inside.HealthComponent.SetHealth(50, 50);

		// Level 5 (unlimited width, clamped only by arena walls): catches both center and 11 m flank, dealing higher damage.
		AssertBool(TestFactories.CastSpell(harness, spell.DisplayName, 5)).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => inside.HealthComponent.CurrentHealth < 50 && wideFlank.HealthComponent.CurrentHealth < 50);
		AssertFloat(50 - inside.HealthComponent.CurrentHealth).IsGreater(level1Damage);
		AssertFloat(outside.HealthComponent.CurrentHealth).IsEqual(50);
	}

	[TestCase]
	public async Task FireWallTierFiveStopsAtNonWalkableBoundary()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;

		harness.Arena.Bounds = new Rect2(-10, -20, 16, 40);
		harness.Arena.RebuildNavigation();
		harness.Player.GlobalRotation = Vector3.Zero;

		var insideLeft = TestFactories.SpawnCombatMonster(harness.Arena, new Vector3(-8.5f, 0, -3), "InsideLeft");
		var insideRight = TestFactories.SpawnCombatMonster(harness.Arena, new Vector3(4.5f, 0, -3), "InsideRight");
		var pastNonWalkable = TestFactories.SpawnCombatMonster(harness.Arena, new Vector3(9.5f, 0, -3), "PastEdge");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(insideLeft);
		TestFactories.PrepareCombatMonster(insideRight);
		TestFactories.PrepareCombatMonster(pastNonWalkable);

		var spell = TestFactories.GetSpell<LingeringAreaSpell>(harness, "Fire Wall");
		AssertBool(TestFactories.CastSpell(harness, spell.DisplayName, 5)).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () =>
			insideLeft.HealthComponent.CurrentHealth < 50 && insideLeft.Burning
			&& insideRight.HealthComponent.CurrentHealth < 50 && insideRight.Burning);

		AssertFloat(pastNonWalkable.HealthComponent.CurrentHealth).IsEqual(50);
		AssertBool(pastNonWalkable.Burning).IsFalse();
	}

	[TestCase]
	public async Task FireWallDamagesAndIgnitesFlyingMonstersSameAsWalkers()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		harness.Player.GlobalRotation = Vector3.Zero;

		var walker = TestFactories.SpawnCombatMonster(harness.Arena, new Vector3(-1.2f, 0, -3), "Walker");
		var flyer = TestFactories.SpawnCombatMonster(harness.Arena, new Vector3(1.2f, 0, -3), "Flyer", "res://scenes/enemies/bat/giant_bat.tscn");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(walker);
		TestFactories.PrepareCombatMonster(flyer);

		var spell = TestFactories.GetSpell<LingeringAreaSpell>(harness, "Fire Wall");
		AssertBool(TestFactories.CastSpell(harness, spell.DisplayName, 1)).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () =>
			walker.HealthComponent.CurrentHealth < 50 && walker.Burning
			&& flyer.HealthComponent.CurrentHealth < 50 && flyer.Burning);

		AssertFloat(flyer.HealthComponent.CurrentHealth).IsLess(50);
		AssertBool(flyer.Burning).IsTrue();
	}

	[TestCase]
	public async Task OverlappingFireWallsCoexistWithoutDoubleTickingSameTarget()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		harness.Player.GlobalRotation = Vector3.Zero;

		var target = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(0, 0, -3), "Target");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(target);

		int directHits = 0;
		// Filter out Burning DoT ticks (~0.56) to count direct Fire Wall contact ticks (~2.96 / ~4.44) over 0.7 s.
		target.HurtBoxComponent.DamageResolved += (outcome, amount, _) =>
		{
			if ((DamageOutcome)outcome == DamageOutcome.Damaged && amount >= 1.5f) directHits++;
		};

		var spell = TestFactories.GetSpell<LingeringAreaSpell>(harness, "Fire Wall");
		AssertBool(TestFactories.CastSpell(harness, spell.DisplayName, 1)).IsTrue();
		AssertBool(TestFactories.CastSpell(harness, spell.DisplayName, 1)).IsTrue();
		await TestFactories.AwaitPhysicsSeconds(runner, 0.7f);

		int wallCount = runner.Scene().GetTree().GetNodesInGroup(StandingGroundCap.GroupName).OfType<LingeringAreaField>().Count();
		AssertInt(wallCount).IsEqual(2);
		AssertInt(directHits).IsBetween(1, 2);
	}
}
