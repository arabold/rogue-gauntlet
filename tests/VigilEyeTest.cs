namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The Vigil Eye fires an instant gaze beam at range (`Focus Ray`); up close it flares (<see cref="CloseRangeBurstTest"/>).
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class VigilEyeTest
{
	private const string Eye = "res://scenes/enemies/eye/vigil_eye.tscn";

	[TestCase]
	public async Task TheFocusRayFiresABeamInsteadOfAProjectileAndCanBeSidesteppedAfterAimLock()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var hero = harness.Player;
		var eye = TestFactories.SpawnHarnessMonster(harness, Eye, 8);
		hero.HurtBoxComponent.Armor = 0;
		await TestFactories.AwaitPhysicsFrames(runner);
		float health = hero.HealthComponent.CurrentHealth;

		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => hero.HealthComponent.CurrentHealth < health, 2);
		AssertBool(runner.Scene().GetTree().GetNodesInGroup("projectile").OfType<Projectile>().Any(p => p.IsPhysicsProcessing())).IsFalse();
		AssertBool(harness.Arena.GetChildren().Any(n => n.Name.ToString().Contains("VigilEyeBeam"))).IsTrue();

		// Stepping aside once the eye's aim locks makes the beam miss.
		await TestFactories.AwaitPhysicsUntil(runner, () => eye.EnemyBehaviorComponent.RunningAction == null && !eye.AttackController.IsAttacking, 2);
		eye.EnemyBehaviorComponent.Actions.Tick(10);
		float hpBeforeSecond = hero.HealthComponent.CurrentHealth;
		AssertBool(harness.ExecuteCommand("monster_attack")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => eye.AttackController.HasCommittedFacing, 1.5f);
		TestFactories.PlaceAt(hero, hero.GlobalPosition + Vector3.Right * 3.5f);
		await TestFactories.AwaitPhysicsUntil(runner, () => !eye.AttackController.IsAttacking, 2);
		AssertFloat(hero.HealthComponent.CurrentHealth).IsEqual(hpBeforeSecond);
	}
}
