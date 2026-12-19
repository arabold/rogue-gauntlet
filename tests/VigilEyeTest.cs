namespace RogueGauntlet.Tests;

using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The Vigil Eye shoots a hero standing at range with its Focus Ray; up close it flares (<see cref="CloseRangeBurstTest"/>).
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class VigilEyeTest
{
	private const string Eye = "res://scenes/enemies/eye/vigil_eye.tscn";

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
}
