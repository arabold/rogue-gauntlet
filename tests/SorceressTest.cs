namespace RogueGauntlet.Tests;

using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The Evil Sorceress, the vampire's court caster: she keeps her distance behind ice lances and freezes a hero who closes
/// in with a frost nova.
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class SorceressTest
{
	private const string SorceressScene = "res://scenes/enemies/sorceress/evil_sorceress.tscn";

	[TestCase]
	public async Task HerIceLanceAndNovaBothFreezeTheHero()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var hero = harness.Player;
		var sorceress = TestFactories.SpawnHarnessMonster(harness, SorceressScene, 7);
		var hits = TestFactories.FaceOff(harness, sorceress);
		await TestFactories.AwaitPhysicsFrames(runner);

		// At range she sends an ice lance.
		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => hits.Count > 0, 4);
		await TestFactories.AwaitPhysicsUntil(runner, () => !sorceress.AttackController.IsAttacking, 3);
		AssertBool(hero.Frozen).IsTrue();
		AssertBool(hero.BuffController.HasCondition(TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/frozen.tres"))).IsTrue();
		AssertBool(hero.ActionGate.IsStatusLocked).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => !hero.Frozen, 2);
		AssertBool(hero.ActionGate.IsStatusLocked).IsFalse();

		// A hero beside her is caught in her nova and frozen.
		int before = hits.Count;
		TestFactories.PlaceAt(sorceress, hero.GlobalPosition + Vector3.Forward * 1.6f);
		await TestFactories.AwaitPhysicsFrames(runner);
		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => hero.Frozen, 3);
		AssertInt(hits.Count).IsGreater(before);
	}
}