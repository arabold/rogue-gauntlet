namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Spells as hidden types: a crystal, and a wand or staff holding one, read only the spell's element until the run learns
/// it, which wielding the weapon or socketing the crystal teaches at once. Dropped crystals may carry a hidden curse,
/// which passes into the weapon they are socketed into and holds it until Remove Curse.
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class HiddenSpellTest
{
	private const string WandPath = "res://scenes/items/weapons/wand.tres";
	private const string FireballCrystalPath = "res://scenes/items/crystals/crystal_fireball.tres";
	private const string IceLanceCrystalPath = "res://scenes/items/crystals/crystal_ice_lance.tres";
	private const string GustCrystalPath = "res://scenes/items/crystals/crystal_gust.tres";

	[TestCase]
	public void UnknownSpellsReadAsTheirElementUntilTheRunLearnsThem()
	{
		var service = new IdentificationService();
		service.Initialize(42);
		var wand = (MagicStaff)ItemFactory.Create(TestFactories.Load<Item>(WandPath));
		var fireball = (SpellCrystal)ItemFactory.Create(TestFactories.Load<Item>(FireballCrystalPath));
		var iceLance = (SpellCrystal)ItemFactory.Create(TestFactories.Load<Item>(IceLanceCrystalPath));

		AssertString(ItemIdentity.ComposeDisplayName(wand, service)).IsEqual("Wand of Unknown Fire Magic");
		AssertString(ItemIdentity.ComposeDisplayName(fireball, service)).IsEqual("Crystal of Unknown Fire Magic");
		AssertString(ItemIdentity.ComposeDisplayName(iceLance, service)).IsEqual("Crystal of Unknown Water Magic");
		AssertBool(ItemIdentity.IsSpellKnown(wand, service)).IsFalse();

		// Learning a spell names every crystal and weapon carrying it, and no other.
		service.Identify(fireball.TypeId);
		AssertString(ItemIdentity.ComposeDisplayName(wand, service)).IsEqual("Wand of Fireball");
		AssertString(ItemIdentity.ComposeDisplayName(fireball, service)).IsEqual("Crystal of Fireball");
		AssertString(ItemIdentity.ComposeDisplayName(iceLance, service)).IsEqual("Crystal of Unknown Water Magic");
	}

	[TestCase]
	public void DroppedCrystalsMayCarryAHiddenCurseThatSavesWithThem()
	{
		var policy = TestFactories.Load<ItemCreationPolicy>("res://scenes/items/dungeon_item_policy.tres");
		Item definition = TestFactories.Load<Item>(GustCrystalPath);
		var place = TestFactories.Place(6);
		var dropped = Enumerable.Range(1, 40)
			.Select(seed => (SpellCrystal)ItemFactory.Create(definition, policy, place, new RandomNumberGenerator { Seed = (ulong)seed }))
			.ToArray();

		AssertBool(dropped.Any(crystal => crystal.IsCursed) && dropped.Any(crystal => !crystal.IsCursed)).IsTrue();
		AssertBool(dropped.All(crystal => !crystal.CurseStatusKnown)).IsTrue();
		var fixedCrystal = (SpellCrystal)ItemFactory.Create(definition);
		AssertBool(!fixedCrystal.IsCursed && fixedCrystal.CurseStatusKnown).IsTrue();

		SpellCrystal cursed = dropped.First(crystal => crystal.IsCursed);
		var restored = (SpellCrystal)ItemSaveCodec.Restore(ItemSaveCodec.Capture(cursed, 1));
		AssertBool(restored.IsCursed && !restored.CurseStatusKnown).IsTrue();
		AssertArray(restored.CurseModifiers.Select(modifier => (modifier.Stat, modifier.Value)).ToArray())
			.IsEqual(cursed.CurseModifiers.Select(modifier => (modifier.Stat, modifier.Value)).ToArray());
	}

	[TestCase]
	public async Task WieldingAWandOrSocketingACrystalTeachesItsSpell()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var player = (await TestFactories.SettleCombatHarness(runner)).Player;
		GameSession.Instance.StartUnsavedRun(91);
		var knowledge = GameSession.Instance.Run.Identification;
		var wand = (MagicStaff)ItemFactory.Create(TestFactories.Load<Item>(WandPath));
		InventoryItemSlot wandSlot = Pack(player, wand);
		var iceLance = (SpellCrystal)ItemFactory.Create(TestFactories.Load<Item>(IceLanceCrystalPath));
		InventoryItemSlot crystalSlot = Pack(player, iceLance);
		AssertBool(ItemIdentity.IsSpellKnown(wand, knowledge) || ItemIdentity.IsSpellKnown(iceLance, knowledge)).IsFalse();

		player.Inventory.Equip(wandSlot, EquipmentSlot.WeaponHand);
		AssertString(ItemIdentity.ComposeDisplayName(wand, knowledge)).IsEqual("Wand of Fireball");

		AssertObject(player.InventoryController.TryLoad(crystalSlot).Failure).IsEqual(ItemFailure.None);
		AssertBool(ItemIdentity.IsSpellKnown(iceLance, knowledge)).IsTrue();
		AssertString(ItemIdentity.ComposeDisplayName(wand, knowledge)).IsEqual("Wand of Ice Lances");
		// The crystal that came out is the Fireball the run already knows.
		AssertString(ItemIdentity.ComposeDisplayName(crystalSlot.Item, knowledge)).IsEqual("Crystal of Fireball");
	}

	[TestCase]
	public async Task ACursedCrystalCursesTheWeaponItGoesIntoUntilRemoveCurse()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var player = (await TestFactories.SettleCombatHarness(runner)).Player;
		var policy = TestFactories.Load<ItemCreationPolicy>("res://scenes/items/dungeon_item_policy.tres");
		var wand = (MagicStaff)ItemFactory.Create(TestFactories.Load<Item>(WandPath));
		InventoryItemSlot wandSlot = Pack(player, wand);
		player.Inventory.Equip(wandSlot, EquipmentSlot.WeaponHand);
		var cursed = (SpellCrystal)ItemFactory.Create(TestFactories.Load<Item>(IceLanceCrystalPath));
		LootRoller.RollCurse(cursed, TestFactories.Place(8), new RandomNumberGenerator { Seed = 3 }, policy, cursed: true);
		InventoryItemSlot cursedSlot = Pack(player, cursed);

		// Socketing it curses the wand, known at once; the crystal that comes out is clean.
		AssertBool(player.InventoryController.TryLoad(cursedSlot).Success).IsTrue();
		AssertBool(wand.IsCursed && wand.CurseStatusKnown).IsTrue();
		AssertBool(((SpellCrystal)cursedSlot.Item).IsCursed).IsFalse();
		AssertString(ItemIdentity.ResolveDisplayName(wand)).StartsWith("Cursed Wand");

		// The wand now keeps its crystal and stays in hand.
		InventoryItemSlot gustSlot = Pack(player, ItemFactory.Create(TestFactories.Load<Item>(GustCrystalPath)));
		AssertObject(player.InventoryController.TryLoad(gustSlot).Failure).IsEqual(ItemFailure.Cursed);
		AssertObject(player.Inventory.Unequip(wandSlot).Failure).IsEqual(ItemFailure.Cursed);

		var removeCurse = new RemoveCurseScrollEffect();
		AssertBool(removeCurse.IsValidTarget(player, wandSlot)).IsTrue();
		removeCurse.ApplyToTarget(player, wandSlot);
		AssertBool(wand.IsCursed).IsFalse();
		AssertBool(player.InventoryController.TryLoad(gustSlot).Success).IsTrue();

		// A cursed crystal in the pack takes the scroll too, and so does one not yet known to be clean.
		var another = (SpellCrystal)ItemFactory.Create(TestFactories.Load<Item>(FireballCrystalPath));
		LootRoller.RollCurse(another, TestFactories.Place(8), new RandomNumberGenerator { Seed = 4 }, policy, cursed: true);
		InventoryItemSlot anotherSlot = Pack(player, another);
		AssertBool(removeCurse.IsValidTarget(player, anotherSlot)).IsTrue();
		removeCurse.ApplyToTarget(player, anotherSlot);
		AssertBool(!another.IsCursed && another.CurseStatusKnown).IsTrue();
		AssertBool(removeCurse.IsValidTarget(player, anotherSlot)).IsFalse();
	}

	private static InventoryItemSlot Pack(Player player, Item item)
	{
		AssertBool(player.Inventory.TryAdd(item).Success).IsTrue();
		return player.Inventory.Items.First(entry => ReferenceEquals(entry.Item, item));
	}
}