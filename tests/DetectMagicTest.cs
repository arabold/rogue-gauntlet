namespace RogueGauntlet.Tests;

using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Detect Magic through the real player: the potion shows which carried and nearby items are cursed and which are clean,
/// lights the curse aura on a cursed pickup, makes magic gear glow with the element its affixes serve, and leaves types,
/// affixes and items beyond its reach hidden.
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class DetectMagicTest
{
	private const string Sword = "res://scenes/items/weapons/sword_common.tres";
	private const string Armor = "res://scenes/items/armor/body/barbarian_harness.tres";
	private const string Ring = "res://scenes/items/jewelry/ring/ring_dexterity_1.tres";
	private const string Crystal = "res://scenes/items/crystals/crystal_gust.tres";

	[TestCase]
	public async Task ShowsCursesAndMagicOnCarriedAndNearbyItemsOnly()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		var player = harness.Player;
		var policy = TestFactories.Load<ItemCreationPolicy>("res://scenes/items/dungeon_item_policy.tres");
		var rng = new RandomNumberGenerator { Seed = 5 };
		var place = TestFactories.Place(8);
		EquipableItem Rolled(string path, ItemQuality quality, bool cursed)
		{
			var item = (EquipableItem)ItemFactory.Create(TestFactories.Load<Item>(path));
			LootRoller.ApplyRoll(item, place, rng, policy, quality, cursed);
			return item;
		}

		EquipableItem cursedSword = Rolled(Sword, ItemQuality.Normal, cursed: true);
		EquipableItem cleanArmor = Rolled(Armor, ItemQuality.Normal, cursed: false);
		EquipableItem magicSword = Rolled(Sword, ItemQuality.Magic, cursed: false);
		magicSword.Affixes = [new RolledAffix { NameFragment = "Fireproof", Modifiers = [new StatModifier { Stat = StatType.FireResistance, Value = 0.1f }] }];
		var crystal = (SpellCrystal)ItemFactory.Create(TestFactories.Load<Item>(Crystal));
		LootRoller.RollCurse(crystal, place, rng, policy, cursed: true);
		foreach (Item item in new Item[] { cursedSword, cleanArmor, magicSword, crystal }) AssertBool(player.Inventory.TryAdd(item).Success).IsTrue();

		LootableItem near = Lying(harness, Ring, player.GlobalPosition + new Vector3(3, 0, 0));
		LootRoller.ApplyRoll((EquipableItem)near.Item, place, rng, policy, ItemQuality.Normal, cursed: true);
		LootableItem far = Lying(harness, Ring, player.GlobalPosition + new Vector3(60, 0, 0));
		LootRoller.ApplyRoll((EquipableItem)far.Item, place, rng, policy, ItemQuality.Normal, cursed: true);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		ItemAuraPresenter nearAura = near.FindChildren("*", nameof(ItemAuraPresenter), true, false).OfType<ItemAuraPresenter>().Single();
		AssertObject(nearAura.ActiveEffect).IsNull();

		var potion = (ConsumableItem)ItemFactory.Create(TestFactories.Load<Item>("res://scenes/items/potions/potion_detect_magic_medium.tres"));
		AssertBool(Effect.ApplyAll(potion.Effects, player, default)).IsTrue();

		AssertString(ItemIdentity.ResolveDisplayName(cursedSword)).StartsWith("Cursed ");
		AssertBool(cleanArmor.CurseStatusKnown && !cleanArmor.IsCursed).IsTrue();
		AssertBool(crystal.CurseStatusKnown).IsTrue();
		AssertBool(((ICursable)near.Item).CurseStatusKnown).IsTrue();
		AssertObject(nearAura.ActiveEffect).IsNotNull();
		AssertBool(((ICursable)far.Item).CurseStatusKnown).IsFalse();

		// Magic shows only as the element its affixes serve; the affixes themselves stay hidden.
		AssertBool(magicSword.MagicSensed && !magicSword.AttributesKnown).IsTrue();
		AssertObject(SensedMagicAuraRule.SensedElement(magicSword)).IsEqual(DamageElement.Fire);
		AssertBool(cursedSword.MagicSensed).IsFalse();
		var restored = (EquipableItem)ItemSaveCodec.Restore(ItemSaveCodec.Capture(magicSword, 1));
		AssertBool(restored.MagicSensed).IsTrue();
		AssertString(JsonSerializer.Serialize(ItemSaveCodec.Capture(restored, 1))).IsEqual(JsonSerializer.Serialize(ItemSaveCodec.Capture(magicSword, 1)));
	}

	private static LootableItem Lying(CombatHarness harness, string path, Vector3 position)
	{
		LootableItem pickup = TestFactories.Pickup(path);
		pickup.Animate = false;
		harness.AddChild(pickup);
		pickup.GlobalPosition = position;
		return pickup;
	}
}