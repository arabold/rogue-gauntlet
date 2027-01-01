namespace RogueGauntlet.Tests;

using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>A dead hero stays dead, whatever still burns, heals or pays out after the fall.</summary>
[TestSuite]
[RequireGodotRuntime]
public class HeroDeathTest
{
	/// <summary>A monster burning to death after the hero fell pays no level, and its level's health raises nobody.</summary>
	[TestCase]
	public async Task NothingAfterDeathLevelsOrHealsTheHero()
	{
		var (runner, harness, rat) = await TestFactories.StageHarnessMonster(TestFactories.RatScene, 4, ai: false);
		using var scope = runner;
		var hero = harness.Player;
		var hp = hero.HealthComponent;
		rat.DeathComponent.RewardsEnabled = true;
		rat.DeathComponent.Xp = hero.Stats.Leveling.XpToReach(hero.Stats.XpLevel + 3) - hero.Stats.Xp;
		rat.HealthComponent.CurrentHealth = 1;
		var (level, xp) = (hero.Stats.XpLevel, hero.Stats.Xp);
		rat.BuffController.ApplyBuff(new HealthOverTime { Points = -5, Seconds = 5, Element = DamageElement.Fire });

		hp.TakeDamage(hp.CurrentHealth);
		AssertBool(hero.IsDead).IsTrue();
		AssertBool(rat.IsDead).IsFalse();
		await TestFactories.AwaitPhysicsUntil(runner, () => rat.IsDead, 5);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertObject((hero.Stats.XpLevel, hero.Stats.Xp)).IsEqual((level, xp));
		AssertBool(hero.IsDead).IsTrue();

		hp.Heal(hp.MaxHealth);
		hero.Stats.RaiseAttribute(StatType.Vitality, 5);
		hero.Stats.LevelUp();
		AssertBool(hero.IsDead).IsTrue();
		AssertFloat(hero.Stats.Health).IsLessEqual(0);
	}
}