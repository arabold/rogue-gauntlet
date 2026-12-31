namespace RogueGauntlet.Tests;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The hero wears only what its attributes carry, counted without the item's own bonuses and without passing effects:
/// anything else cannot be put on and comes off as soon as an attribute is lost, except a cursed item, which stays and
/// stops working. Needs the Godot runtime for the item and stat Resources and the combat harness.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class EquipmentRequirementTest
{
	private const string Longsword = "res://scenes/items/weapons/longsword.tres";
	private const string TwoHanded = "res://scenes/items/weapons/arbalest.tres";
	private const string Dagger = "res://scenes/items/weapons/dagger.tres";
	private const string Helmet = "res://scenes/items/armor/helmet/ironward_cathedral_helm.tres";
	private const string Brittleness = "res://scenes/items/curse_profiles/brittleness.tres";
	private const string Bloodthirst = "res://scenes/items/curse_profiles/bloodthirst.tres";

	private static T Create<T>(string path) where T : Item => (T)ItemFactory.Create(TestFactories.Load<Item>(path));

	private static StatModifier Strength(float points) => new() { Stat = StatType.Strength, Op = ModifierOp.Flat, Value = points };

	[TestCase]
	public void OnlyTheHeroAndItsOtherGearCountTowardARequirement()
	{
		var stats = new PlayerStats { BaseStrength = 10 };
		var sword = Create<Weapon>(Longsword);
		sword.RequiredStrength = 14;
		stats.AddWeaponModifiers(sword, [.. sword.StatModifiers, Strength(5)]);

		// Its own +5 shows on the hero, yet the sword cannot carry itself.
		AssertFloat(stats.Strength).IsEqual(15);
		AssertArray(stats.Shortfalls(sword)).IsEqual(new[] { new RequirementShortfall(StatType.Strength, 14, 10) });

		// A passing effect neither carries it nor, once another item does, costs it.
		var effect = new object();
		stats.AddModifiers(effect, [Strength(20)]);
		AssertBool(stats.MeetsRequirements(sword)).IsFalse();
		stats.RemoveModifiersFrom(effect);
		var ring = new IdentifiableEquipableItem();
		stats.AddModifiers(ring, [Strength(4)]);
		AssertBool(stats.MeetsRequirements(sword)).IsTrue();
		stats.AddModifiers(effect, [Strength(-8)]);
		AssertBool(stats.MeetsRequirements(sword)).IsTrue();
		// What makes room for an item no longer carries it.
		AssertInt(stats.Shortfalls(sword, [ring]).Length).IsEqual(1);
	}

	[TestCase]
	public async Task GearBeyondTheHeroIsRefusedEvenWhenOnlyTheReplacedWeaponCarriesIt()
	{
		using var runner = TestFactories.LoadCombatHarness();
		Player player = (await TestFactories.SettleCombatHarness(runner)).Player;
		int strength = player.Stats.RequirementPoints(StatType.Strength);
		Weapon starting = player.Inventory.EquippedWeapon;
		Weapon heavy = Pack(player, Longsword, strength + 1), strong = Pack(player, Longsword, strength, Strength(5));

		AssertInt((int)Wear(player, heavy)).IsEqual((int)ItemFailure.RequirementsUnmet);
		AssertString(player.InventoryController.LastOperationMessage).Contains($"{strength + 1} Strength");
		AssertObject(player.Inventory.EquippedWeapon).IsSame(starting);

		AssertInt((int)Wear(player, strong)).IsEqual((int)ItemFailure.None);
		AssertInt((int)Wear(player, heavy)).IsEqual((int)ItemFailure.RequirementsUnmet);
		AssertObject(player.Inventory.EquippedWeapon).IsSame(strong);
	}

	[TestCase]
	public async Task LosingWhatCarriedAnItemTakesEverythingOffThatLeanedOnIt()
	{
		using var runner = TestFactories.LoadCombatHarness();
		Player player = (await TestFactories.SettleCombatHarness(runner)).Player;
		int strength = player.Stats.RequirementPoints(StatType.Strength);
		Weapon first = Pack(player, Longsword, strength, Strength(3));
		Armor second = Pack<Armor>(player, Helmet, strength + 3);
		AssertInt((int)Wear(player, first)).IsEqual((int)ItemFailure.None);
		AssertInt((int)Wear(player, second)).IsEqual((int)ItemFailure.None);

		// Weakness passes, so it takes nothing off.
		var weakness = new object();
		player.Stats.AddModifiers(weakness, [Strength(-4)]);
		AssertBool(player.Inventory.WornGear.Contains(first) && player.Inventory.WornGear.Contains(second)).IsTrue();
		player.Stats.RemoveModifiersFrom(weakness);

		var sink = new LogSink();
		GameLog.AddSink(sink);
		try { player.Stats.RaiseAttribute(StatType.Strength, -1); }
		finally { GameLog.RemoveSink(sink); }

		AssertBool(player.Inventory.WornGear.Contains(first) || player.Inventory.WornGear.Contains(second)).IsFalse();
		AssertBool(player.Inventory.Items.Any(entry => entry.Item == first) && player.Inventory.Items.Any(entry => entry.Item == second)).IsTrue();
		AssertObject(player.Inventory.EquippedWeapon).IsNull();
		AssertBool(player.ActionManager.TryPerformPrimary()).IsTrue();
		foreach (EquipableItem item in new EquipableItem[] { first, second })
			AssertBool(sink.Messages.Any(message => message.Contains(ItemIdentity.ResolveDisplayName(item)) && message.Contains("too heavy for you now"))).IsTrue();
	}

	[TestCase]
	public async Task ACursedItemStaysOnWithoutEffectUntilTheHeroRecoversOrTheCurseIsLifted()
	{
		using var runner = TestFactories.LoadCombatHarness();
		Player player = (await TestFactories.SettleCombatHarness(runner)).Player;
		int strength = player.Stats.RequirementPoints(StatType.Strength);
		Inventory inventory = player.Inventory;
		if (inventory.EquippedItems[EquipmentSlot.Head] is { } worn) inventory.Unequip(worn);
		Weapon sword = Pack(player, Longsword, strength, Strength(3));
		Armor helmet = Pack<Armor>(player, Helmet, strength);
		foreach (var (item, curse) in new (EquipableItem, string)[] { (sword, Bloodthirst), (helmet, Brittleness) })
		{
			item.Curse = TestFactories.Load<CurseProfile>(curse);
			item.IsBargain = true;
		}
		float bareArmor = player.Stats.Armor, bareStrength = player.Stats.Strength;
		AssertInt((int)Wear(player, sword)).IsEqual((int)ItemFailure.None);
		AssertInt((int)Wear(player, helmet)).IsEqual((int)ItemFailure.None);
		float wornArmor = player.Stats.Armor;
		AssertFloat(player.Stats.Curses.BrittleBonus).IsGreater(0);

		player.Stats.RaiseAttribute(StatType.Strength, -1);

		void AssertDisabled()
		{
			AssertBool(inventory.IsDisabled(sword) && inventory.IsDisabled(helmet)).IsTrue();
			AssertObject(inventory.EquippedItems[EquipmentSlot.WeaponHand].Item).IsSame(sword);
			AssertObject(inventory.EquippedWeapon).IsNull();
			AssertFloat(player.Stats.Armor).IsEqual(bareArmor);
			AssertFloat(player.Stats.Strength).IsEqual(bareStrength - 1);
			// The curse still bites; only its bargain is gone.
			AssertFloat(player.Stats.Curses.BrittleBonus).IsEqual(0);
			AssertObject(player.Curses.Brittle).IsSame(helmet);
		}
		AssertDisabled();
		AssertInt((int)player.InventoryController.TryUnequip(Entry(player, sword)).Failure).IsEqual((int)ItemFailure.Cursed);
		// A change to a disabled item, such as an enchantment, grants nothing.
		inventory.ChangeItem<EquipableItem>(Entry(player, helmet), item => item.MagnitudeScale = 2);
		AssertFloat(player.Stats.Armor).IsEqual(bareArmor);
		inventory.ChangeItem<EquipableItem>(Entry(player, helmet), item => item.MagnitudeScale = 1);

		// Saving mid-way brings the same state back.
		string swordId = sword.InstanceId, helmetId = helmet.InstanceId;
		PlayerSaveCodec.Apply(player, PlayerSaveCodec.Capture(player, false));
		sword = inventory.Items.Select(entry => entry.Item).OfType<Weapon>().Single(item => item.InstanceId == swordId);
		helmet = inventory.Items.Select(entry => entry.Item).OfType<Armor>().Single(item => item.InstanceId == helmetId);
		AssertDisabled();
		// A loaded item asks what its definition does, not what this test set.
		AskFor(sword, strength);
		AskFor(helmet, strength);

		player.Stats.RaiseAttribute(StatType.Strength, 1);
		AssertObject(inventory.EquippedWeapon).IsSame(sword);
		AssertFloat(player.Stats.Armor).IsEqual(wornArmor);
		AssertFloat(player.Stats.Curses.BrittleBonus).IsGreater(0);

		player.Stats.RaiseAttribute(StatType.Strength, -1);
		inventory.ChangeItem<EquipableItem>(Entry(player, sword), item => item.LiftCurse());
		AssertBool(inventory.WornGear.Contains(sword)).IsFalse();
		AssertBool(inventory.WornGear.Contains(helmet)).IsTrue();
	}

	[TestCase]
	public async Task GearNeverHoldsItselfUpInACircle()
	{
		using var runner = TestFactories.LoadCombatHarness();
		Player player = (await TestFactories.SettleCombatHarness(runner)).Player;
		Inventory inventory = player.Inventory;
		if (inventory.EquippedItems[EquipmentSlot.Head] is { } worn) inventory.Unequip(worn);
		int strength = player.Stats.RequirementPoints(StatType.Strength);

		// The helmet leans on the first sword, so it cannot carry the sword that replaces it.
		Weapon first = Pack(player, Longsword, strength, Strength(5)), next = Pack(player, Longsword, strength + 3);
		Armor helmet = Pack<Armor>(player, Helmet, strength + 5, Strength(3));
		AssertInt((int)Wear(player, first)).IsEqual((int)ItemFailure.None);
		AssertInt((int)Wear(player, helmet)).IsEqual((int)ItemFailure.None);
		AssertInt((int)Wear(player, next)).IsEqual((int)ItemFailure.RequirementsUnmet);
		AssertBool(inventory.WornGear.Contains(first) && inventory.WornGear.Contains(helmet)).IsTrue();

		// Cursed items one point short each lend the other enough. Loading them must not wake them up.
		inventory.Unequip(Entry(player, helmet));
		AskFor(first, strength);
		AskFor(helmet, strength);
		foreach (EquipableItem item in new EquipableItem[] { first, helmet })
			item.Curse = TestFactories.Load<CurseProfile>(Brittleness);
		AssertInt((int)Wear(player, helmet)).IsEqual((int)ItemFailure.None);
		player.Stats.RaiseAttribute(StatType.Strength, -1);
		AssertBool(inventory.IsDisabled(first) && inventory.IsDisabled(helmet)).IsTrue();

		using (inventory.DeferChanges())
		{
			inventory.ReleaseAll();
			foreach (EquipableItem item in new EquipableItem[] { first, helmet })
				inventory.Equip(Entry(player, item));
		}
		AssertBool(inventory.IsDisabled(first) && inventory.IsDisabled(helmet)).IsTrue();
	}

	[TestCase]
	public async Task SlotsMarkGearTheHeroCannotWearAndGearThatBeatsTheWornPiece()
	{
		using var runner = TestFactories.LoadCombatHarness();
		Player player = (await TestFactories.SettleCombatHarness(runner)).Player;
		int strength = player.Stats.RequirementPoints(StatType.Strength);
		var panel = TestFactories.AddToSceneTree(
			TestFactories.Load<PackedScene>("res://scenes/ui/item_slot_panel.tscn").Instantiate<ItemSlotPanel>());
		Texture2D Mark(EquipableItem item)
		{
			panel.SetItem(Entry(player, item), player.Inventory.IsEquipped(Entry(player, item)), player);
			var mark = panel.GetNode<TextureRect>("%Mark");
			return mark.Visible ? mark.Texture : null;
		}
		Armor worn = Pack<Armor>(player, Helmet, strength), better = Pack<Armor>(player, Helmet, strength), tooHeavy = Pack<Armor>(player, Helmet, strength + 1), worse = Pack<Armor>(player, Helmet, 0);
		(worn.ArmorPoints, better.ArmorPoints, tooHeavy.ArmorPoints, worse.ArmorPoints) = (10, 14, 14, 6);
		AssertInt((int)Wear(player, worn)).IsEqual((int)ItemFailure.None);

		AssertObject(Mark(worn)).IsSame(panel.EquippedMark);
		AssertObject(Mark(better)).IsSame(panel.BetterMark);
		AssertObject(Mark(tooHeavy)).IsSame(panel.UnwearableMark);
		AssertObject(Mark(worse)).IsNull();

		// A shield would cost the hero a two-handed weapon, so nothing calls it better.
		Weapon arbalest = Pack(player, TwoHanded, 0);
		var shield = Create<Armor>("res://scenes/items/armor/shield/shield_badge.tres");
		AskFor(shield, 0);
		AssertBool(player.Inventory.TryAdd(shield).Success).IsTrue();
		if (player.Inventory.EquippedItems[EquipmentSlot.ShieldHand] is { } held) player.Inventory.Unequip(held);
		AssertObject(Mark(shield)).IsSame(panel.BetterMark);
		AssertInt((int)Wear(player, arbalest)).IsEqual((int)ItemFailure.None);
		AssertObject(Mark(shield)).IsNull();

		// Cursed and too heavy, it stays on under the cross, and anything beats it.
		worn.Curse = TestFactories.Load<CurseProfile>(Brittleness);
		player.Stats.RaiseAttribute(StatType.Strength, -1);
		AssertObject(Mark(worn)).IsSame(panel.UnwearableMark);
		AssertBool(panel.IsEquipped).IsTrue();
		AssertObject(Mark(worse)).IsSame(panel.BetterMark);

		// The menus' niche shows one mark at most: cannot wear, then cursed, then unidentified, then better.
		var niche = TestFactories.AddToSceneTree(
			TestFactories.Load<PackedScene>("res://scenes/ui/gear_slot_panel.tscn").Instantiate<GearSlotPanel>());
		(bool Mark, bool Skull, bool Unknown) Marks(EquipableItem item)
		{
			niche.SetItem(Entry(player, item), false, player);
			return (niche.Mark.Visible, niche.LoreMark.Visible && niche.LoreSkull.Visible, niche.LoreMark.Visible && niche.LoreLabel.Visible);
		}
		AssertThat(Marks(worse)).IsEqual((true, false, false));
		worse.Quality = ItemQuality.Rare;
		worse.AttributesKnown = false;
		AssertThat(Marks(worse)).IsEqual((false, false, true));
		worse.Curse = worn.Curse;
		worse.CurseStatusKnown = true;
		AssertThat(Marks(worse)).IsEqual((false, true, false));
		worse.RequiredStrength = strength + 5;
		AssertThat(Marks(worse)).IsEqual((true, false, false));
		AssertObject(niche.Mark.Texture).IsSame(niche.UnwearableMark);
	}

	/// <summary>The Hero page counts an attribute's points as the requirements do, growth just shy of a whole one included.</summary>
	[TestCase]
	public async Task TheHeroPageCountsPointsAsRequirementsDo()
	{
		var player = TestFactories.AddToSceneTree(TestFactories.Load<PackedScene>("res://scenes/player/player.tscn").Instantiate<Player>());
		await player.ToSignal(player.GetTree(), SceneTree.SignalName.PhysicsFrame);
		var dagger = Create<Weapon>("res://scenes/items/weapons/dagger.tres");
		PlayerStats stats = player.Stats;
		string Shown()
		{
			using var view = new HeroStatsView(player);
			return view.Attribute(StatType.Dexterity).Value;
		}
		foreach ((float points, string shown) in new[] { (20.6f, "20"), (21f - 1e-5f, "21"), (21.6f, "21") })
		{
			stats.BaseDexterity = points;
			AssertString(Shown()).IsEqual(shown);
			AssertString($"{stats.RequirementPoints(StatType.Dexterity)}").IsEqual(shown);
			AskFor(dagger, 0);
			dagger.RequiredDexterity = 21;
			AssertBool(stats.MeetsRequirements(dagger)).IsEqual(shown == "21");
		}
	}

	private static InventoryItemSlot Entry(Player player, Item item) => player.Inventory.Items.First(entry => ReferenceEquals(entry.Item, item));

	private static Weapon Pack(Player player, string path, int strength, params StatModifier[] bonuses) => Pack<Weapon>(player, path, strength, bonuses);

	/// <summary>A copy of the item at <paramref name="path"/> in the pack that asks for <paramref name="strength"/> alone.</summary>
	private static T Pack<T>(Player player, string path, int strength, params StatModifier[] bonuses) where T : EquipableItem
	{
		var item = Create<T>(path);
		AskFor(item, strength);
		if (bonuses.Length > 0) item.Affixes = [new RolledAffix { NameFragment = "of the Ox", Kind = AffixKind.Suffix, Modifiers = [.. bonuses] }];
		AssertBool(player.Inventory.TryAdd(item).Success).IsTrue();
		return item;
	}

	private static void AskFor(EquipableItem item, int strength) =>
		(item.RequiredStrength, item.RequiredDexterity, item.RequiredIntelligence) = (strength, 0, 0);

	private static ItemFailure Wear(Player player, EquipableItem item) => player.InventoryController.TryEquip(Entry(player, item)).Failure;

	private sealed class LogSink : ILogSink
	{
		public readonly List<string> Messages = [];
		public void Log(in LogEntry entry) => Messages.Add(entry.Message);
	}
}