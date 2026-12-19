namespace RogueGauntlet.Tests;

using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Detect Magic through the real player: the potion shows which carried and nearby items are cursed and which are clean,
/// lights the curse aura on a cursed pickup, teaches the spells of crystals and wands it reaches, makes magic gear glow
/// with the element its affixes serve, and leaves jewelry types, affixes and items beyond its reach hidden.
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class DetectMagicTest
{
	private const string Sword = "res://scenes/items/weapons/longsword.tres";
	private const string Armor = "res://scenes/items/armor/body/barbarian_harness.tres";
	private const string Ring = "res://scenes/items/jewelry/ring/ring_dexterity_1.tres";
	private const string Crystal = "res://scenes/items/crystals/crystal_gust.tres";
	private const string OtherCrystal = "res://scenes/items/crystals/crystal_ice_lance.tres";
	private const string Wand = "res://scenes/items/weapons/wand.tres";

	[TestCase]
	public async Task ShowsCursesSpellsAndMagicOnCarriedAndNearbyItemsOnly()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		var player = harness.Player;
		GameSession.Instance.StartUnsavedRun(57);
		var knowledge = GameSession.Instance.Run.Identification;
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
		LootableItem nearWand = Lying(harness, Wand, player.GlobalPosition + new Vector3(-3, 0, 0));
		LootableItem farCrystal = Lying(harness, OtherCrystal, player.GlobalPosition + new Vector3(-60, 0, 0));
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		ItemAuraPresenter nearAura = near.FindChildren("*", nameof(ItemAuraPresenter), true, false).OfType<ItemAuraPresenter>().Single();
		AssertObject(nearAura.ActiveEffect).IsNull();
		AssertBool(ItemIdentity.IsSpellKnown(crystal, knowledge) || ItemIdentity.IsSpellKnown(nearWand.Item, knowledge)).IsFalse();

		var potion = (ConsumableItem)ItemFactory.Create(TestFactories.Load<Item>("res://scenes/items/potions/potion_detect_magic_medium.tres"));
		AssertBool(Effect.ApplyAll(potion.Effects, player, default)).IsTrue();

		AssertString(ItemIdentity.ResolveDisplayName(cursedSword)).StartsWith("Cursed ");
		AssertBool(cleanArmor.CurseStatusKnown && !cleanArmor.IsCursed).IsTrue();
		AssertBool(crystal.CurseStatusKnown).IsTrue();
		AssertBool(((ICursable)near.Item).CurseStatusKnown).IsTrue();
		AssertObject(nearAura.ActiveEffect).IsNotNull();
		AssertBool(((ICursable)far.Item).CurseStatusKnown).IsFalse();

		// Spells it reaches are learned for the run; jewelry keeps its disguise.
		AssertBool(ItemIdentity.IsSpellKnown(crystal, knowledge)).IsTrue();
		AssertString(ItemIdentity.ComposeDisplayName(nearWand.Item, knowledge)).IsEqual("Wand of Fireball");
		AssertBool(ItemIdentity.IsSpellKnown(farCrystal.Item, knowledge)).IsFalse();
		AssertBool(ItemIdentity.IsTypeKnown(near.Item, knowledge)).IsFalse();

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