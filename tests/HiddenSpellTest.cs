namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Crystal identity, rarity and curses: spells on crystals and wands read immediately from pickup, rolled crystals draw
/// only from {Normal, Magic, Rare} with hidden curses, socketing preserves crystal quality on eject and upgrades same-element
/// crystals, and curses transfer to the socketed weapon until Remove Curse.
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class HiddenSpellTest
{
	private const string WandPath = "res://scenes/items/weapons/wand.tres";
	private const string FireballCrystalPath = "res://scenes/items/crystals/crystal_fireball.tres";
	private const string FlashFreezeCrystalPath = "res://scenes/items/crystals/crystal_frost_nova.tres";
	private const string ChainLightningCrystalPath = "res://scenes/items/crystals/crystal_chain_lightning.tres";

	[TestCase]
	public void CrystalSpellsAndRarityNamesShowImmediatelyOnPickup()
	{
		var service = new IdentificationService();
		service.Initialize(42);
		var wand = (MagicStaff)ItemFactory.Create(TestFactories.Load<Item>(WandPath));
		var fireball = (SpellCrystal)ItemFactory.Create(TestFactories.Load<Item>(FireballCrystalPath));
		var rareFrost = (SpellCrystal)ItemFactory.Create(TestFactories.Load<Item>(FlashFreezeCrystalPath));
		rareFrost.Quality = ItemQuality.Rare;
		var cursedMagic = (SpellCrystal)ItemFactory.Create(TestFactories.Load<Item>(FireballCrystalPath));
		cursedMagic.Quality = ItemQuality.Magic;
		cursedMagic.CursePenalty = [new StatModifier { Stat = StatType.Intelligence, Value = -2 }];
		cursedMagic.RevealCurseStatus();

		AssertString(ItemIdentity.ComposeDisplayName(wand, service)).IsEqual("Wand of Fireball");
		AssertString(ItemIdentity.ComposeDisplayName(fireball, service)).IsEqual("Crystal of Fireball");
		AssertString(ItemIdentity.ComposeDisplayName(rareFrost, service)).IsEqual("Rare Crystal of Flash Freeze");
		AssertString(ItemIdentity.ComposeDisplayName(cursedMagic, service)).IsEqual("Cursed Magic Crystal of Fireball");
	}

	[TestCase]
	public void DroppedCrystalsRollAllowedQualitiesAndHiddenCursesAndRoundTripThroughSaves()
	{
		var policy = TestFactories.Load<ItemCreationPolicy>("res://scenes/items/dungeon_item_policy.tres");
		Item definition = TestFactories.Load<Item>(ChainLightningCrystalPath);
		var place = TestFactories.Place(20);
		var dropped = Enumerable.Range(1, 80)
			.Select(seed => (SpellCrystal)ItemFactory.Create(definition, policy, place, new RandomNumberGenerator { Seed = (ulong)seed }))
			.ToArray();

		AssertBool(dropped.All(c => SpellCrystal.IsAllowedQuality(c.Quality))).IsTrue();
		AssertBool(dropped.Any(c => c.Quality == ItemQuality.Normal)
			&& dropped.Any(c => c.Quality == ItemQuality.Magic)
			&& dropped.Any(c => c.Quality == ItemQuality.Rare)).IsTrue();
		AssertBool(dropped.Any(crystal => crystal.IsCursed) && dropped.Any(crystal => !crystal.IsCursed)).IsTrue();
		AssertBool(dropped.All(crystal => !crystal.CurseStatusKnown)).IsTrue();

		var fixedCrystal = (SpellCrystal)ItemFactory.Create(definition);
		AssertBool(!fixedCrystal.IsCursed && fixedCrystal.CurseStatusKnown && fixedCrystal.Quality == ItemQuality.Normal).IsTrue();

		SpellCrystal cursedRare = dropped.First(crystal => crystal.IsCursed && crystal.Quality >= ItemQuality.Magic);
		var restored = (SpellCrystal)ItemSaveCodec.Restore(ItemSaveCodec.Capture(cursedRare, 1));
		AssertBool(restored.IsCursed && !restored.CurseStatusKnown).IsTrue();
		AssertObject(restored.Quality).IsEqual(cursedRare.Quality);
		AssertArray(restored.CurseModifiers.Select(modifier => (modifier.Stat, modifier.Value)).ToArray())
			.IsEqual(cursedRare.CurseModifiers.Select(modifier => (modifier.Stat, modifier.Value)).ToArray());
	}

	[TestCase]
	public async Task SocketingPreservesCrystalQualityOnEjectAndAllowsSameElementUpgrades()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var player = (await TestFactories.SettleCombatHarness(runner)).Player;
		var wand = (MagicStaff)ItemFactory.Create(TestFactories.Load<Item>(WandPath));
		InventoryItemSlot wandSlot = Pack(player, wand);
		player.Inventory.Equip(wandSlot, EquipmentSlot.WeaponHand);

		// Upgrade Fireball Normal -> Magic -> Rare and verify previous crystal quality ejects cleanly.
		var rareFireball = (SpellCrystal)ItemFactory.Create(TestFactories.Load<Item>(FireballCrystalPath));
		rareFireball.Quality = ItemQuality.Rare;
		InventoryItemSlot rareSlot = Pack(player, rareFireball);

		AssertObject(player.InventoryController.TryLoad(rareSlot).Failure).IsEqual(ItemFailure.None);
		AssertObject(wand.CrystalQuality).IsEqual(ItemQuality.Rare);
		AssertFloat(wand.CrystalPowerScale).IsEqualApprox(1.30f, 0.001f);
		AssertObject(((SpellCrystal)rareSlot.Item).Quality).IsEqual(ItemQuality.Normal);

		var frostCrystal = (SpellCrystal)ItemFactory.Create(TestFactories.Load<Item>(FlashFreezeCrystalPath));
		InventoryItemSlot frostSlot = Pack(player, frostCrystal);
		AssertObject(player.InventoryController.TryLoad(frostSlot).Failure).IsEqual(ItemFailure.None);
		AssertString(wand.BoundSpell.DisplayName).IsEqual("Flash Freeze");
		AssertObject(wand.CrystalQuality).IsEqual(ItemQuality.Normal);
		var ejectedRare = (SpellCrystal)frostSlot.Item;
		AssertString(ejectedRare.Spell.DisplayName).IsEqual("Fireball");
		AssertObject(ejectedRare.Quality).IsEqual(ItemQuality.Rare);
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
		var cursed = (SpellCrystal)ItemFactory.Create(TestFactories.Load<Item>(FlashFreezeCrystalPath));
		LootRoller.RollCrystal(cursed, TestFactories.Place(8), new RandomNumberGenerator { Seed = 3 }, policy, ItemQuality.Normal, cursed: true);
		InventoryItemSlot cursedSlot = Pack(player, cursed);

		// Socketing it curses the wand, known at once; the crystal that comes out is clean.
		AssertBool(player.InventoryController.TryLoad(cursedSlot).Success).IsTrue();
		AssertBool(wand.IsCursed && wand.CurseStatusKnown).IsTrue();
		AssertBool(((SpellCrystal)cursedSlot.Item).IsCursed).IsFalse();
		AssertString(ItemIdentity.ResolveDisplayName(wand)).StartsWith("Cursed Wand");

		// The wand now keeps its crystal and stays in hand.
		InventoryItemSlot airSlot = Pack(player, ItemFactory.Create(TestFactories.Load<Item>(ChainLightningCrystalPath)));
		AssertObject(player.InventoryController.TryLoad(airSlot).Failure).IsEqual(ItemFailure.Cursed);
		AssertObject(player.Inventory.Unequip(wandSlot).Failure).IsEqual(ItemFailure.Cursed);

		var removeCurse = new RemoveCurseScrollEffect();
		AssertBool(removeCurse.IsValidTarget(player, wandSlot)).IsTrue();
		removeCurse.ApplyToTarget(player, wandSlot);
		AssertBool(wand.IsCursed).IsFalse();
		AssertBool(player.InventoryController.TryLoad(airSlot).Success).IsTrue();

		// A cursed crystal in the pack takes the scroll too, and so does one whose curse status is unknown.
		var another = (SpellCrystal)ItemFactory.Create(TestFactories.Load<Item>(FireballCrystalPath));
		LootRoller.RollCrystal(another, TestFactories.Place(8), new RandomNumberGenerator { Seed = 4 }, policy, ItemQuality.Normal, cursed: true);
		InventoryItemSlot anotherSlot = Pack(player, another);
		AssertBool(ItemIdentity.IsFullyIdentified(another)).IsFalse();
		AssertBool(removeCurse.IsValidTarget(player, anotherSlot)).IsTrue();
		removeCurse.ApplyToTarget(player, anotherSlot);
		AssertBool(!another.IsCursed && another.CurseStatusKnown).IsTrue();
		AssertBool(ItemIdentity.IsFullyIdentified(another)).IsTrue();
		AssertBool(removeCurse.IsValidTarget(player, anotherSlot)).IsFalse();
	}

	private static InventoryItemSlot Pack(Player player, Item item)
	{
		AssertBool(player.Inventory.TryAdd(item).Success).IsTrue();
		return player.Inventory.Items.First(entry => ReferenceEquals(entry.Item, item));
	}
}
