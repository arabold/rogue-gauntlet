namespace RogueGauntlet.Tests;

using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The Vigil Eye shoots a hero standing at range with its Focus Ray, and whoever strikes it in melee is paralyzed for two
/// seconds, while a crossbow bolt is safe.
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class VigilEyeTest
{
	private const string Eye = "res://scenes/enemies/eye/vigil_eye.tscn";
	private const string Crossbow = "res://scenes/items/weapons/crossbow_common.tres";
	private const string Sword = "res://scenes/items/weapons/shortsword_common.tres";

	[TestCase]
	public async Task TheFocusRayHitsAHeroStandingAtRange()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var hero = harness.Player;
		TestFactories.SpawnHarnessMonster(harness, Eye, 8);
		hero.HurtBoxComponent.Armor = 0;
		await TestFactories.AwaitPhysicsFrames(runner);
		float health = hero.HealthComponent.CurrentHealth;

		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => hero.HealthComponent.CurrentHealth < health, 2);
	}

	[TestCase]
	public async Task AMeleeHitParalyzesTheHeroForTwoSecondsAndABoltDoesNot()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var hero = harness.Player;
		var eye = TestFactories.SpawnHarnessMonster(harness, Eye, 1.8f);
		var paralyzed = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/paralyzed.tres");

		AssertBool(harness.ExecuteCommand("equip", Crossbow)).IsTrue();
		float health = eye.HealthComponent.CurrentHealth;
		harness.Attack();
		await TestFactories.AwaitPhysicsUntil(runner, () => eye.HealthComponent.CurrentHealth < health, 3);
		AssertBool(hero.BuffController.HasCondition(paralyzed)).IsFalse();

		AssertBool(harness.ExecuteCommand("equip", Sword)).IsTrue();
		await TestFactories.AwaitPhysicsSeconds(runner, .6f);
		health = eye.HealthComponent.CurrentHealth;
		harness.Attack();
		await TestFactories.AwaitPhysicsUntil(runner, () => hero.BuffController.HasCondition(paralyzed), 3);
		ulong heldAt = Engine.GetPhysicsFrames();
		AssertFloat(eye.HealthComponent.CurrentHealth).IsLess(health);
		AssertBool(hero.ActionGate.IsHardStatusLocked).IsTrue();
		AssertBool(harness.ExecuteCommand("attack")).IsFalse();

		await TestFactories.AwaitPhysicsUntil(runner, () => !hero.BuffController.HasCondition(paralyzed), 2.5f);
		float seconds = (Engine.GetPhysicsFrames() - heldAt) / (float)Engine.PhysicsTicksPerSecond;
		AssertFloat(seconds).IsEqualApprox(2, .05f);
		AssertBool(hero.ActionGate.IsStatusLocked).IsFalse();
	}
}
