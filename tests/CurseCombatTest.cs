namespace RogueGauntlet.Tests;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite, RequireGodotRuntime]
public class CurseCombatTest
{
	[TestCase]
	public async Task CracksAndVolatilityPersistButOnlyImpactsCrackArmor()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var hero = (await TestFactories.SettleCombatHarness(runner)).Player;
		TestFactories.Equip(hero, TestFactories.Load<Item>("res://scenes/items/weapons/longsword.tres"), EquipmentSlot.WeaponHand);
		TestFactories.Equip(hero, TestFactories.Load<Item>("res://scenes/items/armor/shield/shield_wooden.tres"), EquipmentSlot.ShieldHand);
		var shield = (EquipableItem)hero.Inventory.EquippedItems[EquipmentSlot.ShieldHand].Item;
		var sword = hero.Inventory.EquippedWeapon;
		float armor = hero.Stats.Armor;
		AssertFloat(armor).IsGreater(0);
		shield.Curse = TestFactories.Load<CurseProfile>("res://scenes/items/curse_profiles/brittleness.tres");
		shield.IsBargain = true;
		sword.Curse = TestFactories.Load<CurseProfile>("res://scenes/items/curse_profiles/volatility.tres");
		hero.Curses.Reconcile();
		AssertFloat(hero.Stats.Armor).IsEqualApprox(armor * 1.25f, .001f);
		var hit = new DamageContext { Amount = 2, Faction = DamageSourceFlags.Environment, BypassArmor = true,
			DeliveryKind = DamageDeliveryKind.Hazard };
		hero.ResolveDamage(hit with { DeliveryKind = DamageDeliveryKind.Status });
		AssertInt(hero.Curses.Cracks).IsEqual(0);
		hero.ResolveDamage(hit);
		AssertFloat(hero.Stats.Armor).IsEqualApprox(armor, .001f);
		for (int i = 0; i < 4; i++)
		{
			var receipt = hero.Stats.WeaponStrike(sword, null).Payment;
			receipt.RecordHit(hero, default, hero.GlobalPosition);
			receipt.RecordHit(hero, default, hero.GlobalPosition);
		}
		var save = PlayerSaveCodec.Capture(hero, false);
		PlayerSaveCodec.Apply(hero, save);
		sword = hero.Inventory.EquippedWeapon;
		AssertInt(sword.VolatilityHits).IsEqual(4);
		AssertInt(hero.Curses.Cracks).IsEqual(1);
		float before = hero.Stats.Health;
		hero.Stats.WeaponStrike(sword, null).Payment.RecordHit(hero, default, hero.GlobalPosition);
		AssertInt(sword.VolatilityHits).IsEqual(0);
		await TestFactories.AwaitPhysicsUntil(runner, () => hero.Stats.Health < before, 2);
		AssertFloat(hero.Stats.Health).IsEqualApprox(before - hero.Stats.MaxHealth * .1f, .01f);
		AssertInt(hero.Curses.Cracks).IsEqual(2);
		await TestFactories.AwaitPhysicsUntil(runner, () => hero.Curses.Cracks == 0, 4.2f);
		AssertFloat(hero.Stats.Armor).IsEqualApprox(armor * 1.25f, .001f);
	}

	[TestCase]
	public async Task OnlyTheOriginalKillPaysAndTheEchoReturnsAtHalfHealth()
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using (runner)
		{
			TestFactories.Regenerate(level, 23, 1);
			var original = TestFactories.Monsters(level).First(m => m.DeathComponent.ReturnScene != null);
			var hero = TestFactories.Load<PackedScene>("res://scenes/player/player.tscn").Instantiate<Player>();
			level.AddWorldNode(hero, original.GlobalPosition + Vector3.Right * 4);
			hero.InputController.SetPhysicsProcess(false);
			TestFactories.Equip(hero, TestFactories.Load<Item>("res://scenes/items/weapons/longsword.tres"), EquipmentSlot.WeaponHand);
			var sword = hero.Inventory.EquippedWeapon;
			sword.Curse = (CurseProfile)TestFactories.Load<CurseProfile>("res://scenes/items/curse_profiles/restlessdead.tres").Duplicate();
			sword.Curse.Drawback = 1;
			sword.IsBargain = true;
			hero.Curses.Reconcile();
			int expected = hero.Stats.Xp + Mathf.RoundToInt(original.DeathComponent.Xp * 1.2f);
			original.HealthComponent.TakeDamage(original.HealthComponent.MaxHealth, hero);
			AssertInt(hero.Stats.Xp).IsEqual(expected);
			EnemyBase Echo() => TestFactories.Monsters(level).SingleOrDefault(e => e.DeathComponent.IsEcho);
			await TestFactories.AwaitPhysicsUntil(runner, () => Echo() != null, 2.4f);
			var echo = Echo();
			AssertFloat(echo.HealthComponent.Fraction).IsEqualApprox(.5f, .001f);
			AssertBool(echo.HasMeta("persistent_id")).IsFalse();
			echo.HealthComponent.TakeDamage(echo.HealthComponent.MaxHealth, hero);
			AssertInt(hero.Stats.Xp).IsEqual(expected);
			AssertBool(echo.DeathComponent.RewardsEnabled).IsFalse();

			// A summoner standing in an ordinary pack stays dead: a second life would call more minions.
			var spawn = new SpawnPoint { SpawnOnStart = false, OrdinaryEnemy = true, PersistentId = "test:summoner",
				Scenes = [TestFactories.Load<PackedScene>("res://scenes/enemies/skeleton/skeleton_mage.tscn")] };
			level.AddChild(spawn);
			var summoner = (EnemyBase)spawn.Spawn(animate: false);
			summoner.HealthComponent.TakeDamage(summoner.HealthComponent.MaxHealth, hero);
			await TestFactories.AwaitPhysicsSeconds(runner, 2.4f);
			AssertBool(TestFactories.Monsters(level).Any(e => e.DeathComponent.IsEcho && !e.HealthComponent.IsDead)).IsFalse();
		}
	}

	[TestCase]
	public async Task BothHandsPayOnceAndOnlyTheBargainHandGainsDamage()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		var hero = harness.Player;
		var hp = hero.HealthComponent;
		var profile = TestFactories.Load<CurseProfile>("res://scenes/items/curse_profiles/bloodthirst.tres");
		TestFactories.Equip(hero, TestFactories.Load<Item>("res://scenes/items/weapons/longsword.tres"), EquipmentSlot.WeaponHand);
		TestFactories.Equip(hero, TestFactories.Load<Item>("res://scenes/items/weapons/dagger.tres"), EquipmentSlot.ShieldHand);
		var main = hero.Inventory.EquippedWeapon;
		var second = hero.Inventory.EquippedOffhandWeapon;
		AttackStats Strike() => hero.Stats.WeaponStrike(main, second);
		hp.Heal(hp.MaxHealth);
		float full = hp.CurrentHealth;
		var clean = Strike();
		AssertFloat(clean.OffhandMin).IsGreater(0);
		main.Curse = second.Curse = profile;
		second.IsBargain = true;
		var strike = Strike();
		AssertFloat(strike.MinDamage).IsEqualApprox(clean.MinDamage + clean.OffhandMin * .2f, .001f);
		AssertFloat(strike.OffhandMax).IsEqualApprox(clean.OffhandMax * 1.2f, .001f);
		var losses = new List<string>();
		var costs = new List<IReadOnlyDictionary<string, object>>();
		void Capture(Node source, string id, IReadOnlyDictionary<string, object> fields)
		{
			if (id == "effect.damage_number" && source.GetParent() == hero) losses.Add((string)fields["text"]);
			if (source == hero && id == "curse.hp_cost") costs.Add(fields);
		}
		CombatTrace.Recorded += Capture;
		try
		{
			hero.InputController.SetPhysicsProcess(false);
			hero.MovementComponent.SetPhysicsProcess(false);
			var target = TestFactories.ResetPracticeTarget(harness);
			harness.PracticeTarget.Position = hero.Position + Vector3.Forward;
			hero.MovementComponent.SetLookAtDirection(Vector3.Forward);
			await TestFactories.AwaitPhysicsFrames(runner);
			harness.Attack();
			await TestFactories.AwaitPhysicsUntil(runner, () => target.CurrentHealth < target.MaxHealth, 2);
			AssertFloat(hp.CurrentHealth).IsEqualApprox(full * .99f, .001f);
			AssertArray(losses.ToArray()).ContainsExactly($"−{full * .01f:0.##}");
			AssertInt(costs.Count).IsEqual(2);
			AssertBool(costs.All(c => (string)c["family"] == "bloodthirst")).IsTrue();
			AssertArray(costs.Select(c => (string)c["instance"]).ToArray()).ContainsExactly(main.InstanceId, second.InstanceId);
			AssertArray(costs.Select(c => (string)c["variant"]).ToArray()).ContainsExactly("ordinary", "bargain");
			AssertBool(costs[0]["execution"].Equals(costs[1]["execution"])).IsTrue();
			hp.CurrentHealth = 1 + full * .0075f;
			AssertFloat(Strike().MinDamage).IsEqualApprox(clean.MinDamage, .001f);
			main.LiftCurse();
			second.LiftCurse();
			strike.Payment.RecordHit(hero, default);
			AssertFloat(hp.CurrentHealth).IsEqual(1);
			hp.CurrentHealth = 10;
			strike.Scaled(.5f).Payment.RecordHit(hero, default);
			AssertFloat(hp.CurrentHealth).IsEqual(10);
		}
		finally { CombatTrace.Recorded -= Capture; }
	}

	[TestCase]
	public async Task DarknessNarrowsVisionOnceAndOnlyTheBargainRaisesCriticalDamage()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		var hero = harness.Player;
		var tool = harness.Items;
		var ring = TestFactories.Load<Item>("res://scenes/items/jewelry/ring/ring_strength_1.tres");
		tool.Quality = ItemQuality.Normal;
		EquipableItem DarknessRing(SpawnCurse variant)
		{
			tool.Curse = variant;
			var item = (EquipableItem)tool.Create(ring);
			item.Curse = tool.CreationPolicy.CurseProfiles.Single(p => p.Family == CurseFamily.Darkness);
			return item;
		}
		var driver = harness.ScreenEffects.DarknessCurse;
		driver.FadeTime = 0;
		float range = hero.Lighting.Highlight.OmniRange;
		AssertBool(driver.Effect.Visible).IsFalse();
		using var random = new RandomNumberGenerator { Seed = 1 };
		float CriticalHit() => (hero.Stats.ResolveDirectAttack(null) with { MinDamage = 10, MaxDamage = 10, CritChance = 1 }).Roll(random).Amount;
		AssertBool(tool.Give(DarknessRing(SpawnCurse.Ordinary), true)).IsTrue();
		AssertFloat(CriticalHit()).IsEqual(20);
		AssertFloat(driver.Effect.Intensity).IsEqual(.6f);
		var first = hero.Inventory.Items.Last();
		AssertBool(tool.Give(DarknessRing(SpawnCurse.Bargain), false)).IsTrue();
		var second = hero.Inventory.Items.Last();
		AssertBool(hero.Inventory.Equip(second, EquipmentSlot.RightRing).Success).IsTrue();
		AssertFloat(hero.Lighting.Highlight.OmniRange).IsEqual(range);
		AssertFloat(driver.Effect.Intensity).IsEqual(.6f);
		AssertFloat(CriticalHit()).IsEqualApprox(23, .001f);
		hero.Inventory.ChangeItem<EquipableItem>(second, item => item.LiftCurse());
		AssertFloat(CriticalHit()).IsEqual(20);
		AssertFloat(hero.Lighting.Highlight.OmniRange).IsEqual(range);
		AssertFloat(driver.Effect.Intensity).IsEqual(.6f);
		hero.Inventory.ChangeItem<EquipableItem>(first, item => item.LiftCurse());
		AssertBool(driver.Effect.Visible).IsFalse();
	}
}