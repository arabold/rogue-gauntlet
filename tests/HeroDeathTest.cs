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

	/// <summary>Coins a living hero would collect neither fly to a dead one nor pay out, so the recorded run's gold stands.</summary>
	[TestCase]
	public async Task LootStaysWhereItLiesOnceTheHeroIsDead()
	{
		const string Coins = "res://scenes/items/gold/gold.tres";
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var hero = harness.Player;
		LootableItem Drop(float distance)
		{
			var coins = TestFactories.Pickup(Coins, 5);
			coins.Position = hero.GlobalPosition + Vector3.Right * distance;
			harness.Arena.AddChild(coins);
			return coins;
		}

		int before = hero.Stats.Gold;
		Drop(2);
		await TestFactories.AwaitPhysicsUntil(runner, () => hero.Stats.Gold > before, 3);
		int gold = hero.Stats.Gold;
		AssertInt(gold).IsGreater(before);

		hero.HealthComponent.TakeDamage(hero.HealthComponent.CurrentHealth);
		AssertBool(hero.IsDead).IsTrue();
		LootableItem near = Drop(2), underfoot = Drop(0);
		Vector3 rest = near.GlobalPosition;
		await TestFactories.AwaitPhysicsSeconds(runner, 2);
		AssertInt(hero.Stats.Gold).IsEqual(gold);
		AssertBool(near.IsCollected || underfoot.IsCollected).IsFalse();
		AssertVector(near.GlobalPosition).IsEqual(rest);
	}

	/// <summary>Monsters fighting the hero leave the body alone: none starts another attack or squeaks a warning at it.</summary>
	[TestCase]
	public async Task MonstersStopAttackingADeadHero()
	{
		var squeak = TestFactories.Load<SoundCueProfile>("res://scenes/enemies/rat/sounds/rat_attack_voice.tres");
		var (runner, harness, rat) = await TestFactories.StageHarnessMonster(TestFactories.RatScene, 1.2f);
		using var scope = runner;
		using var sounds = new CueLog();
		await TestFactories.AwaitPhysicsUntil(runner, () => sounds.Count(squeak, rat) > 0, 5);

		var hp = harness.Player.HealthComponent;
		hp.TakeDamage(hp.CurrentHealth);
		AssertBool(harness.Player.IsDead).IsTrue();
		int warned = sounds.Count(squeak, rat);
		await TestFactories.AwaitPhysicsSeconds(runner, 6);
		AssertInt(sounds.Count(squeak, rat)).IsEqual(warned);
		AssertObject(rat.EnemyBehaviorComponent.Target).IsNull();
	}
}