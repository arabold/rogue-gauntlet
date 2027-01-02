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
			// Standing on the body neither stops nor moves its return.
			hero.GlobalPosition = original.GlobalPosition;
			hero.HurtBoxComponent.Invulnerable = true;
			var body = original.GlobalTransform;
			await TestFactories.AwaitPhysicsUntil(runner, () => Echo() != null, 2.4f);
			var echo = Echo();
			AssertFloat(echo.GlobalPosition.DistanceTo(body.Origin)).IsLess(.15f);
			AssertFloat((-echo.GlobalBasis.Z).Dot(-body.Basis.Z)).IsGreater(.99f);
			AssertBool(!GodotObject.IsInstanceValid(original) || original.IsQueuedForDeletion()).IsTrue();
			AssertBool(echo.Visible).IsTrue();
			// Nothing hurts it before it stands.
			echo.HealthComponent.TakeDamage(echo.HealthComponent.MaxHealth, hero);
			AssertBool(echo.IsDead).IsFalse();
			await TestFactories.AwaitPhysicsUntil(runner, () => !echo.GetChildren().OfType<ReviveComponent>().Single().IsDowned, 2);
			await TestFactories.AwaitPhysicsUntil(runner, () => echo.GlobalPosition.DistanceTo(hero.GlobalPosition) > .6f, 2);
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
			AssertArray(losses.ToArray()).ContainsExactly($"−{DamageNumber.Points(full * .01f)}");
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
	public async Task DarknessSnuffsEveryLightAndOnlyTheBargainRaisesCriticalDamage()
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
		var world = hero.GetAncestorOrNull<ILitWorld>().Lighting;
		float fill = world.OverheadLight.LightEnergy;
		AssertBool(world.IsDark).IsFalse();
		using var random = new RandomNumberGenerator { Seed = 1 };
		float CriticalHit() => (hero.Stats.ResolveDirectAttack(null) with { MinDamage = 10, MaxDamage = 10, CritChance = 1 }).Roll(random).Amount;
		AssertBool(tool.Give(DarknessRing(SpawnCurse.Ordinary), true)).IsTrue();
		AssertFloat(CriticalHit()).IsEqual(20);
		AssertBool(world.IsDark).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => !world.OverheadLight.Visible);
		AssertBool(hero.Lighting.Highlight.Visible).OverrideFailureMessage("the hero is lost in the dark").IsTrue();
		var first = hero.Inventory.Items.Last();
		AssertBool(tool.Give(DarknessRing(SpawnCurse.Bargain), false)).IsTrue();
		var second = hero.Inventory.Items.Last();
		AssertBool(hero.Inventory.Equip(second, EquipmentSlot.RightRing).Success).IsTrue();
		AssertBool(world.IsDark).IsTrue();
		AssertFloat(CriticalHit()).IsEqualApprox(23, .001f);
		hero.Inventory.ChangeItem<EquipableItem>(second, item => item.LiftCurse());
		AssertFloat(CriticalHit()).IsEqual(20);
		AssertBool(world.IsDark).IsTrue();
		hero.Inventory.ChangeItem<EquipableItem>(first, item => item.LiftCurse());
		AssertBool(world.IsDark).IsFalse();
		await TestFactories.AwaitPhysicsUntil(runner, () => world.OverheadLight.LightEnergy == fill);

		// Lifting the curse leaves a world that is dark by itself dark.
		world.IsDark = true;
		AssertBool(tool.Give(DarknessRing(SpawnCurse.Ordinary), true)).IsTrue();
		hero.Inventory.ChangeItem<EquipableItem>(hero.Inventory.Items.Last(), item => item.LiftCurse());
		AssertBool(world.IsDark).IsTrue();
	}

	private static CurseProfile Volatile => TestFactories.Load<CurseProfile>("res://scenes/items/curse_profiles/volatility.tres");

	/// <summary>Every Volatility event of <paramref name="hero"/> from now on, as (event, field) pairs, until disposed.</summary>
	private sealed class BlastLog : System.IDisposable
	{
		private readonly Player _hero;
		public List<float> Armed { get; } = [];
		public List<(bool Caught, float Loss)> Blasts { get; } = [];

		public BlastLog(Player hero)
		{
			_hero = hero;
			CombatTrace.Recorded += Record;
		}

		private void Record(Node source, string id, IReadOnlyDictionary<string, object> fields)
		{
			if (source != _hero) return;
			if (id == "curse.armed") Armed.Add((float)fields["power"]);
			if (id == "curse.blast") Blasts.Add(((bool)fields["caught"], (float)fields["loss"]));
		}

		public void Dispose() => CombatTrace.Recorded -= Record;
	}

	[TestCase]
	public async Task TheHeroCanWalkClearOfABlastAfterAHeavySwing()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var hero = harness.Player;
		TestFactories.Equip(hero, TestFactories.Load<Item>("res://scenes/items/weapons/battleaxe_steel.tres"), EquipmentSlot.WeaponHand);
		var axe = hero.Inventory.EquippedWeapon;
		axe.Curse = Volatile;
		using var log = new BlastLog(hero);
		var target = TestFactories.ResetPracticeTarget(harness);
		harness.PracticeTarget.Position = hero.Position + Vector3.Forward * 1.5f;
		hero.MovementComponent.SetLookAtDirection(Vector3.Forward);
		await TestFactories.AwaitPhysicsFrames(runner);

		// A swing at nothing never counts, and the fifth that lands arms exactly one blast.
		axe.VolatilityHits = 3;
		harness.PracticeTarget.Position += Vector3.Forward * 20;
		harness.Attack();
		await TestFactories.AwaitPhysicsUntil(runner, () => hero.AttackController.IsAttacking, 1);
		await TestFactories.AwaitPhysicsUntil(runner, () => !hero.AttackController.IsAttacking, 4);
		AssertInt(axe.VolatilityHits).IsEqual(3);
		harness.PracticeTarget.Position = hero.Position + Vector3.Forward * 1.5f;
		axe.VolatilityHits = 4;
		await TestFactories.AwaitPhysicsFrames(runner);
		harness.Attack();
		await TestFactories.AwaitPhysicsUntil(runner, () => log.Armed.Count > 0, 4);
		AssertBool(target.CurrentHealth < target.MaxHealth).IsTrue();
		// The warning lies where the target stands, not up at its hurt box.
		var mark = runner.Scene().GetTree().Root.FindChildren("*", "", true, false).OfType<StrikeLandingMarker>().Single(m => m.IsVisibleInTree());
		AssertFloat(mark.GlobalPosition.Y).IsLess(harness.PracticeTarget.GlobalPosition.Y + .3f);
		float before = hero.HealthComponent.CurrentHealth;
		// Input held from the hit on, as a player walking away would: the recovery still has to end first.
		await TestFactories.AwaitPhysicsUntil(runner, () =>
		{
			hero.MovementComponent.SetInputDirection(Vector3.Back);
			return log.Blasts.Count > 0;
		}, 3);
		hero.MovementComponent.SetInputDirection(Vector3.Zero);
		AssertInt(log.Armed.Count).IsEqual(1);
		AssertBool(log.Blasts[0].Caught).IsFalse();
		AssertFloat(hero.HealthComponent.CurrentHealth).IsEqual(before);
	}

	[TestCase]
	public async Task ABlastStopsAtWallsAndOnlyABargainHurtsEnemies()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var hero = harness.Player;
		TestFactories.Equip(hero, TestFactories.Load<Item>("res://scenes/items/weapons/longsword.tres"), EquipmentSlot.WeaponHand);
		var sword = hero.Inventory.EquippedWeapon;
		sword.Curse = Volatile;
		using var log = new BlastLog(hero);
		var enemy = TestFactories.SpawnHarnessMonster(harness, TestFactories.WarriorScene, 1.2f);
		enemy.SetPhysicsProcess(false);
		await TestFactories.AwaitPhysicsFrames(runner);
		var center = hero.GlobalPosition + Vector3.Forward * .6f;
		async Task<float> Explode(float power)
		{
			int blasts = log.Blasts.Count;
			float before = enemy.HealthComponent.CurrentHealth;
			hero.Curses.ArmBlast(center, sword, power);
			await TestFactories.AwaitPhysicsUntil(runner, () => log.Blasts.Count > blasts, 2);
			await TestFactories.AwaitPhysicsFrames(runner);
			return before - enemy.HealthComponent.CurrentHealth;
		}

		AssertFloat(await Explode(0)).IsEqual(0);
		AssertBool(log.Blasts[^1].Caught).IsTrue();
		AssertFloat(log.Blasts[^1].Loss).IsEqualApprox(hero.Stats.MaxHealth * .1f, .01f);
		// The same pooled marker and burst serve the next one just as well.
		AssertFloat(await Explode(40)).IsGreater(0);
		AssertBool(log.Blasts[^1].Caught).IsTrue();

		// Its armor roll belongs to the run, whatever else drew random numbers in between.
		enemy.HurtBoxComponent.Armor = 30;
		hero.Curses.ConfigureRandom(5);
		float first = await Explode(40);
		GD.Randi();
		hero.Curses.ConfigureRandom(5);
		AssertFloat(await Explode(40)).IsEqualApprox(first, .001f);

		// A wall between the mark and the hero shields the hero alone.
		center = hero.GlobalPosition + Vector3.Forward * 1.2f;
		runner.Scene().AddChild(TestFactories.Box(hero.GlobalPosition + new Vector3(0, 1, -.65f), new Vector3(6, 4, .1f), WorldSight.Walls));
		await TestFactories.AwaitPhysicsFrames(runner);
		AssertFloat(await Explode(40)).IsGreater(0);
		AssertBool(log.Blasts[^1].Caught).IsFalse();
	}

	[TestCase]
	public async Task TwoVolatileHandsShareOneBlastAtTheStrongerBargain()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var hero = harness.Player;
		TestFactories.Equip(hero, TestFactories.Load<Item>("res://scenes/items/weapons/longsword.tres"), EquipmentSlot.WeaponHand);
		TestFactories.Equip(hero, TestFactories.Load<Item>("res://scenes/items/weapons/dagger.tres"), EquipmentSlot.ShieldHand);
		Weapon main = hero.Inventory.EquippedWeapon, second = hero.Inventory.EquippedOffhandWeapon;
		main.Curse = second.Curse = Volatile;
		using var log = new BlastLog(hero);
		var hit = hero.Stats.ResolveAttack(main, second);
		float offhand = (hit.OffhandMin + hit.OffhandMax) / 2;
		void Complete(bool mainBargain, bool secondBargain, int mainHits, int secondHits)
		{
			(main.IsBargain, second.IsBargain) = (mainBargain, secondBargain);
			(main.VolatilityHits, second.VolatilityHits) = (mainHits, secondHits);
			hero.Stats.WeaponStrike(main, second).Payment.RecordHit(hero, default, hero.GlobalPosition);
		}

		Complete(false, true, 4, 4);
		AssertFloat(log.Armed.Single()).IsEqualApprox(offhand, .001f);
		Complete(true, true, 4, 4);
		AssertFloat(log.Armed[^1]).IsEqualApprox(Mathf.Max(offhand, hit.Average - offhand), .001f);
		AssertInt(log.Armed.Count).IsEqual(2);
		// Each hand keeps its own count: only the one that completes it explodes.
		Complete(true, true, 1, 4);
		AssertFloat(log.Armed[^1]).IsEqualApprox(offhand, .001f);
		AssertInt(main.VolatilityHits).IsEqual(2);
		AssertInt(second.VolatilityHits).IsEqual(0);

		// Cleansing in flight neither explodes nor gives the clean weapon progress.
		main.VolatilityHits = 4;
		var late = hero.Stats.WeaponStrike(main, second).Payment;
		main.LiftCurse();
		second.LiftCurse();
		late.RecordHit(hero, default, hero.GlobalPosition);
		AssertInt(main.VolatilityHits).IsEqual(0);
		AssertInt(log.Armed.Count).IsEqual(3);
		await TestFactories.AwaitPhysicsUntil(runner, () => log.Blasts.Count == 3, 2);
		AssertBool(log.Blasts.All(blast => blast.Caught)).IsTrue();
	}

	[TestCase]
	public async Task AMissingWarningSceneIsReportedAndDisarmsTheBlast()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var hero = harness.Player;
		AssertObject(hero.Curses.MissingWiring).IsNull();
		TestFactories.Equip(hero, TestFactories.Load<Item>("res://scenes/items/weapons/longsword.tres"), EquipmentSlot.WeaponHand);
		var sword = hero.Inventory.EquippedWeapon;
		sword.Curse = Volatile;
		using var log = new BlastLog(hero);
		var warning = hero.Curses.Warning;
		hero.Curses.Warning = null;
		AssertString(hero.Curses.MissingWiring).IsEqual("Warning");
		hero.Curses.ArmBlast(hero.GlobalPosition, sword, 0);
		await TestFactories.AwaitPhysicsSeconds(runner, 1.7f);
		AssertInt(log.Armed.Count + log.Blasts.Count).IsEqual(0);
		hero.Curses.Warning = warning;
		hero.Curses.ArmBlast(hero.GlobalPosition, sword, 0);
		AssertInt(log.Armed.Count).IsEqual(1);
	}

	[TestCase]
	public async Task TheDeadStayDownWithoutCreditRoomOrFloor()
	{
		var (runner, level) = await TestFactories.LoadLevelScene();
		using var scope = runner;
		TestFactories.Regenerate(level, 23, 1);
		var originals = TestFactories.Monsters(level).Where(m => m.DeathComponent.ReturnScene != null).Take(5).ToArray();
		AssertInt(originals.Length).IsEqual(5);
		foreach (var monster in originals) monster.SetPhysicsProcess(false);
		var playerScene = TestFactories.Load<PackedScene>("res://scenes/player/player.tscn");
		var hero = playerScene.Instantiate<Player>();
		level.AddWorldNode(hero, originals[0].GlobalPosition + Vector3.Right * 4);
		hero.InputController.SetPhysicsProcess(false);
		hero.HurtBoxComponent.Invulnerable = true;
		TestFactories.Equip(hero, TestFactories.Load<Item>("res://scenes/items/weapons/longsword.tres"), EquipmentSlot.WeaponHand);
		var sword = hero.Inventory.EquippedWeapon;
		void Bind(float chance)
		{
			sword.Curse = (CurseProfile)TestFactories.Load<CurseProfile>("res://scenes/items/curse_profiles/restlessdead.tres").Duplicate();
			sword.Curse.Drawback = chance;
			sword.IsBargain = true;
			hero.Curses.Reconcile();
		}
		int Kill(EnemyBase monster, Node killer)
		{
			int before = hero.Stats.Xp;
			monster.HealthComponent.TakeDamage(monster.HealthComponent.MaxHealth, killer);
			return hero.Stats.Xp - before;
		}
		int Bonus(EnemyBase monster) => Mathf.RoundToInt(monster.DeathComponent.Xp * 1.2f);
		bool Risen() => TestFactories.Monsters(level).Any(e => e.DeathComponent.IsEcho);
		var events = new List<(string Id, bool Rises)>();
		void Capture(Node source, string id, IReadOnlyDictionary<string, object> fields)
		{
			if (id is "curse.restless" or "curse.return" or "curse.return_blocked")
				events.Add((id, fields.TryGetValue("rises", out var rises) && (bool)rises));
		}
		CombatTrace.Recorded += Capture;
		try
		{
			// A kill nobody can claim pays the plain reward and never rolls.
			Bind(1);
			AssertInt(Kill(originals[0], null)).IsEqual(originals[0].DeathComponent.Xp);
			AssertInt(events.Count).IsEqual(0);

			// The bargain's XP comes whether or not the dead rise.
			Bind(.00001f);
			AssertInt(Kill(originals[1], hero)).IsEqual(Bonus(originals[1]));
			AssertBool(events.Single() == ("curse.restless", false)).IsTrue();

			// No free ground around the corpse: the return is dropped, not retried.
			Bind(1);
			originals[2].GlobalPosition += Vector3.Right * 500;
			Kill(originals[2], hero);
			await TestFactories.AwaitPhysicsSeconds(runner, 2.4f);
			AssertBool(events[^1].Id == "curse.return_blocked").IsTrue();
			AssertBool(Risen()).IsFalse();

			// One stands, one is still on its way when the floor goes: neither follows onto the next.
			Kill(originals[3], hero);
			await TestFactories.AwaitPhysicsUntil(runner, Risen, 2.4f);
			Kill(originals[4], hero);
			TestFactories.Regenerate(level, 24, 2);
			events.Clear();
			await TestFactories.AwaitPhysicsSeconds(runner, 2.4f);
			AssertBool(Risen()).IsFalse();
			AssertInt(events.Count).IsEqual(0);
		}
		finally { CombatTrace.Recorded -= Capture; }
	}
}