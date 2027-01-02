namespace RogueGauntlet.Tests;

using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Harmful potions on weapons: the pack offers it once the potion is known, each attack it takes hold on uses up one hit, the
/// monster suffers what the hero would have, and a save keeps what is left.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class WeaponCoatingTest
{
	private const string Potions = "res://scenes/items/potions/potion_";
	private const string Longsword = "res://scenes/items/weapons/longsword.tres";
	private const string Crossbow = "res://scenes/items/weapons/crossbow.tres";

	private static InventoryItemSlot Carry(Player hero, string path, int count = 1, bool known = true)
	{
		var potion = TestFactories.Load<ConsumableItem>(path);
		AssertBool(hero.Inventory.TryAdd(ItemFactory.Create(potion), count).Success).IsTrue();
		if (known) ItemIdentity.RunFor(hero.InventoryController.Level).IdentifyItemType(potion, IdentificationSource.Use);
		return hero.Inventory.Items.First(entry => entry.Item.DefinitionPath == path);
	}

	private static void Wield(Player hero, string path) => TestFactories.Equip(hero, TestFactories.Load<Item>(path), EquipmentSlot.WeaponHand);

	private static void Coat(Player hero, string potion) =>
		AssertBool(hero.InventoryController.TryCoat(Carry(hero, $"{Potions}{potion}.tres")).Success).IsTrue();

	private static async Task Strike(ISceneRunner runner, Player hero, Vector3 toward)
	{
		await TestFactories.AwaitPhysicsUntil(runner, () => !hero.AttackController.IsAttacking, 3);
		hero.MovementComponent.SnapLookAtDirection(toward);
		if (hero.Inventory.EquippedWeapon is RangedWeapon) hero.RangedAttack(); else hero.MeleeAttack();
		await TestFactories.AwaitPhysicsUntil(runner, () => hero.AttackController.IsAttacking, 2);
		await TestFactories.AwaitPhysicsUntil(runner, () => !hero.AttackController.IsAttacking, 3);
	}

	[TestCase]
	public async Task ThePackOffersOnlyAKnownPotionForAWeaponThatTakesIt()
	{
		GameSession.Instance.ClearSession();
		using var runner = TestFactories.LoadCombatHarness();
		var hero = (await TestFactories.SettleCombatHarness(runner)).Player;
		RunState run = ItemIdentity.RunFor(hero.InventoryController.Level);
		RunMenu menu = null;
		try
		{
			Wield(hero, Longsword);
			InventoryItemSlot poison = Carry(hero, $"{Potions}poison_small.tres", 2, known: false);
			AssertObject(hero.InventoryController.TryCoat(poison).Failure).IsEqual(ItemFailure.InvalidTarget);
			menu = TestFactories.AddRunMenu();
			menu.Open(hero, RunMenuPage.Inventory);
			InventoryTab tab = menu.InventoryTab;
			string[] Offers()
			{
				tab.List.Panels.First(panel => panel.Slot == poison).FocusSlot();
				return [.. tab.Card.Buttons.Select(button => button.Caption.Text)];
			}
			AssertArray(Offers()).ContainsExactly("Drink", "Quick Slot", "Drop", "Destroy");

			run.IdentifyItemType(poison.Item, IdentificationSource.Use);
			menu.Close();
			menu.Open(hero, RunMenuPage.Inventory);
			AssertArray(Offers()).ContainsExactly("Coat Weapon", "Drink", "Drop", "Destroy");
			tab.Invoke("ui_accept");
			Weapon sword = hero.Inventory.EquippedWeapon;
			AssertInt(sword.CoatingHits).IsEqual(6);
			AssertInt(poison.Quantity).IsEqual(1);
			ItemBonus bonus = ItemSummary.Of(sword, hero).Bonuses[0];
			AssertString(bonus.Value).StartsWith("+");
			AssertString(bonus.Words).IsEqual("poison damage a second (6 hits)");
			// The open menu marks the weapon at once.
			ItemSlotOverlay niche = tab.MainHandSlot.Overlay;
			AssertBool(niche.EffectIcon.Visible).IsTrue();
			AssertObject(niche.EffectIcon.Texture).IsEqual(((ConsumableItem)poison.Item).Badge);
			AssertString(niche.CornerLabel.Text).IsEqual("×6");

			// Bare magic takes no coating and costs no potion.
			Wield(hero, "res://scenes/items/weapons/wand.tres");
			AssertObject(hero.InventoryController.TryCoat(poison).Failure).IsEqual(ItemFailure.InvalidTarget);
			AssertInt(poison.Quantity).IsEqual(1);
		}
		finally
		{
			menu?.Close();
			GameSession.Instance.ClearSession();
		}
	}

	/// <summary>A swing that wounds two monsters coats both for one hit, a miss costs none, and the last hit takes the coating along.</summary>
	[TestCase]
	public async Task EachWoundingSwingCostsOneHitAndPoisonsAllItStrikes()
	{
		var (runner, harness, first) = await TestFactories.StageHarnessMonster(TestFactories.RatScene, 1.3f, ai: false);
		using var scope = runner;
		Player hero = harness.Player;
		var second = (EnemyBase)TestFactories.Tool<MonsterTool>(harness.Arena).Spawn(TestFactories.Load<PackedScene>(TestFactories.RatScene), 1.3f);
		TestFactories.PlaceAt(first, hero.GlobalPosition + new Vector3(-.6f, 0, -1.3f));
		TestFactories.PlaceAt(second, hero.GlobalPosition + new Vector3(.6f, 0, -1.3f));
		foreach (EnemyBase monster in new[] { first, second }) monster.HealthComponent.SetHealth(5000, 5000);
		Wield(hero, Longsword);
		Coat(hero, "poison_small");
		Weapon sword = hero.Inventory.EquippedWeapon;

		await Strike(runner, hero, Vector3.Back);
		AssertInt(sword.CoatingHits).IsEqual(6);
		await Strike(runner, hero, Vector3.Forward);
		AssertInt(sword.CoatingHits).IsEqual(5);
		foreach (EnemyBase monster in new[] { first, second })
		{
			// A share of the most the sword deals, whatever this hit did.
			var poison = (HealthOverTime)monster.BuffController.ActiveBuffs.Single(buff => buff.Effect is HealthOverTime).Effect;
			AssertFloat(poison.LossPerSecond()).IsEqualApprox(sword.ScaledDamageMax * .2f, .01f);
		}

		// Its ticks hurt without using it up.
		float health = first.HealthComponent.CurrentHealth;
		await TestFactories.AwaitPhysicsUntil(runner, () => first.HealthComponent.CurrentHealth < health, 3);
		AssertInt(sword.CoatingHits).IsEqual(5);

		for (int i = 0; i < 4; i++) sword.SpendCoating();
		AssertObject(sword.Coating).IsNotNull();
		await Strike(runner, hero, Vector3.Forward);
		AssertObject(sword.Coating).IsNull();
	}

	[TestCase]
	public async Task ACoatedBoltCarriesItsPotion()
	{
		var (runner, harness, target) = await TestFactories.StageHarnessMonster(TestFactories.WarriorScene, 6, ai: false);
		using var scope = runner;
		Player hero = harness.Player;
		target.HealthComponent.SetHealth(5000, 5000);
		Wield(hero, Crossbow);
		Coat(hero, "slowness_medium");
		await Strike(runner, hero, target.GlobalPosition - hero.GlobalPosition);
		await TestFactories.AwaitPhysicsUntil(runner, () => target.BuffController.HasState(ActorState.Slowed), 3);
		AssertInt(hero.Inventory.EquippedWeapon.CoatingHits).IsEqual(9);
	}

	/// <summary>A fire bolt burns by the crossbow that shot it: a graze and a heavy hit burn alike.</summary>
	[TestCase]
	public async Task AFireBoltBurnsByItsCrossbowNotByTheHit()
	{
		var (runner, harness, target) = await TestFactories.StageHarnessMonster(TestFactories.RatScene, 4, ai: false);
		using var scope = runner;
		Wield(harness.Player, Crossbow);
		Weapon crossbow = harness.Player.Inventory.EquippedWeapon;
		var burn = (HealthOverTime)TestFactories.Load<CrossbowBolt>("res://scenes/items/bolts/bolt_fire.tres").Effects
			.Single(effect => effect is HealthOverTime).ForWeapon(crossbow);
		target.HealthComponent.SetHealth(5000, 5000);
		float[] burns = [.. new[] { 5f, 500f }.Select(hit =>
		{
			target.BuffController.ClearBuffs();
			target.HurtBoxComponent.ResolveDamage(new DamageContext { Amount = hit, Element = DamageElement.Fire, Faction = DamageSourceFlags.Player,
				OwnerNode = harness.Player, DeliveryKind = DamageDeliveryKind.AreaImpact, Payload = new ContactPayload([burn]) });
			return target.BuffController.ActiveBuffs.Single().Doses.Single().Strength;
		})];
		AssertFloat(burns[0]).IsEqualApprox(crossbow.ScaledDamageMax * .3f, .01f);
		AssertFloat(burns[1]).IsEqual(burns[0]);
	}

	/// <summary>Confusion takes hold on some hits only, and only those use it up; a gatekeeper refuses it for free.</summary>
	[TestCase]
	public async Task AHitOnWhichTheCoatingFailsCostsNothing()
	{
		var (runner, harness, warden) = await TestFactories.StageHarnessMonster(TestFactories.WardenScene, 1.6f, ai: false);
		using var scope = runner;
		Player hero = harness.Player;
		warden.HealthComponent.SetHealth(50000, 50000);
		Wield(hero, Longsword);
		Coat(hero, "confusion_small");
		Weapon sword = hero.Inventory.EquippedWeapon;
		float health = warden.HealthComponent.CurrentHealth;
		for (int i = 0; i < 4; i++) await Strike(runner, hero, Vector3.Forward);
		AssertFloat(warden.HealthComponent.CurrentHealth).IsLess(health);
		AssertInt(sword.CoatingHits).IsEqual(6);

		EnemyBase minion = TestFactories.SpawnHarnessMonster(harness, TestFactories.MinionScene, 1.3f);
		minion.HealthComponent.SetHealth(50000, 50000);
		int wounds = 0, taken = 0;
		minion.HurtBoxComponent.ContactResolved += (in CombatContactFeedback hit) =>
		{
			if (hit.Outcome != DamageOutcome.Damaged) return;
			wounds++;
			if (hit.AppliedEffects != 0) taken++;
		};
		for (int i = 0; i < 30 && sword.Coating != null && (taken == 0 || taken == wounds); i++)
		{
			await Strike(runner, hero, Vector3.Forward);
			AssertInt(sword.CoatingHits).IsEqual(6 - taken);
		}
		AssertInt(taken).IsGreater(0);
		AssertInt(wounds).IsGreater(taken);
	}

	/// <summary>
	/// Amnesia sends a monster away from a hero who stands still, hits do not remind it, and it comes back once its
	/// memory clears.
	/// </summary>
	[TestCase]
	public async Task AmnesiaSendsAMonsterAwayUntilItsMemoryClears()
	{
		var (runner, harness, monster) = await TestFactories.StageHarnessMonster(TestFactories.WarriorScene, 2);
		using var scope = runner;
		Player hero = harness.Player;
		var mind = monster.EnemyBehaviorComponent;
		float Distance() => monster.GlobalPosition.DistanceTo(hero.GlobalPosition);
		await TestFactories.AwaitPhysicsUntil(runner, () => mind.Target == hero, 5);
		var amnesia = (LastingEffect)TestFactories.Load<ConsumableItem>($"{Potions}amnesia_small.tres").Coating.Effect.Duplicate();
		amnesia.Chance = 1;
		AssertBool(amnesia.TryApply(monster, default)).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => Distance() > 5, amnesia.Seconds / 2);
		mind.NoticeHostileAttack(hero);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertObject(mind.Target).IsNull();
		AssertBool(mind.IsUnaware).IsFalse();
		await TestFactories.AwaitPhysicsUntil(runner, () => !monster.IsAmnesiac, amnesia.Seconds);
		AssertFloat(Distance()).IsGreater(5);
		await TestFactories.AwaitPhysicsUntil(runner, () => mind.Target == hero, 8);

		// A gatekeeper is never taken out of its fight.
		EnemyBase warden = TestFactories.SpawnHarnessMonster(harness, TestFactories.WardenScene, 6);
		AssertBool(amnesia.TryApply(warden, default)).IsFalse();
	}

	[TestCase]
	public async Task ASaveKeepsWhatIsLeftAndRejectsWhatCannotBe()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var hero = (await TestFactories.SettleCombatHarness(runner)).Player;
		Wield(hero, Longsword);
		Coat(hero, "confusion_large");
		hero.Inventory.EquippedWeapon.SpendCoating();
		var game = new SaveGame { Player = PlayerSaveCodec.Capture(hero, false) };
		string json = JsonSerializer.Serialize(game, SaveJsonContext.Default.SaveGame);
		PlayerSaveCodec.Apply(hero, JsonSerializer.Deserialize(json, SaveJsonContext.Default.SaveGame).Player);
		Weapon sword = hero.Inventory.EquippedWeapon;
		AssertString(sword.Coating.DefinitionPath).IsEqual($"{Potions}confusion_large.tres");
		AssertInt(sword.CoatingHits).IsEqual(15);

		ItemEntrySaveData broken = ItemSaveCodec.Capture(sword, 1);
		broken.CoatingHits = 99;
		AssertThrown(() => ItemSaveCodec.Restore(broken)).IsInstanceOf<InvalidOperationException>();
	}
}
