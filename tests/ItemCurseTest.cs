namespace RogueGauntlet.Tests;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Hidden curses: rolled at creation (always on harmful types), a hidden penalty while worn, sticky equipment that
/// cannot be removed, displaced, dropped or destroyed, revealed by Identify, lifted by Enchant and Remove Curse
/// without telling whether a curse was there, and kept across save and restore. Needs the Godot runtime for item
/// Resources and <c>RandomNumberGenerator</c>.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class ItemCurseTest
{
	private const string Ring = "res://scenes/items/jewelry/ring/ring_strength_1.tres";
	private const string OtherRing = "res://scenes/items/jewelry/ring/ring_dexterity_1.tres";
	private const string Frailty = "res://scenes/items/jewelry/ring/ring_frailty_1.tres";
	private const string Sword = "res://scenes/items/weapons/broadsword.tres";
	private const string TwoHandedAxe = "res://scenes/items/weapons/battleaxe_steel.tres";
	private const string Shield = "res://scenes/items/armor/shield/shield_wooden.tres";

	private static ItemCreationPolicy Policy => TestFactories.Load<ItemCreationPolicy>("res://scenes/items/dungeon_item_policy.tres");

	private static EquipableItem Create(string path) => (EquipableItem)ItemFactory.Create(TestFactories.Load<Item>(path));

	private static EquipableItem Cursed(string path)
	{
		EquipableItem item = Create(path);
		LootRoller.ApplyRoll(item, TestFactories.Place(12), new RandomNumberGenerator { Seed = 1 }, Policy, ItemQuality.Normal, cursed: true);
		return item;
	}

	private static InventoryItemSlot Add(Inventory inventory, Item item)
	{
		inventory.TryAdd(item);
		return inventory.Items.Last();
	}

	private static List<string> TooltipLines(Item item)
	{
		var view = new ItemDetailsView();
		view.SetItem(item);
		var lines = view.GetChildren().OfType<Label>().Select(label => label.Text).ToList();
		view.Free();
		return lines;
	}

	/// <summary>
	/// A weapon's own damage, handling and requirements are public; its named properties show with "?" for their numbers
	/// and a Rare's others as unknown properties, until wearing teaches the numbers or identify reads them.
	/// </summary>
	[TestCase]
	public void TooltipsShowNamedPropertiesWithHiddenNumbersUntilKnown()
	{
		var sword = (Weapon)Create("res://scenes/items/weapons/longsword.tres");
		sword.CurseStatusKnown = true;
		sword.RequiredDexterity = 12;
		sword.PerformDuration = 0.45f;
		static RolledAffix Affix(string name, AffixKind kind, params StatModifier[] modifiers) =>
			new() { NameFragment = name, Group = name, Kind = kind, Modifiers = modifiers };
		sword.Affixes = [
			Affix("Vicious", AffixKind.Prefix, new StatModifier { Stat = StatType.MinDamage, Value = 1 }, new StatModifier { Stat = StatType.MaxDamage, Value = 2 }),
			Affix("of the Ox", AffixKind.Suffix, new StatModifier { Stat = StatType.Strength, Value = 2 }),
			Affix("Fireproof", AffixKind.Prefix, new StatModifier { Stat = StatType.FireResistance, Value = 0.1f })];
		string damage = $"{sword.ScaledDamageMin:0}–{sword.ScaledDamageMax:0} Damage";
		string[] requirements = [$"Requires {sword.RequiredStrength} STR", "Requires 12 DEX"];

		sword.AttributesKnown = false;
		sword.Familiarity = 0.25f;
		AssertArray(TooltipLines(sword).Skip(1).ToArray()).ContainsExactly([damage, "Fast · One-handed", .. requirements,
			"+? Damage", "+? Strength", "Unknown property", "Uncursed", "Land hits with it to learn its numbers · 25%"]);
		sword.MagicSensed = true;
		AssertArray(TooltipLines(sword).Skip(5).Take(3).ToArray()).ContainsExactly("+? Damage", "+? Strength", "+?% Fire Resistance");
		sword.AttributesKnown = true;
		AssertArray(TooltipLines(sword).Skip(1).ToArray()).ContainsExactly([damage, "Fast · One-handed", .. requirements,
			"+1–2 Damage", "+2 Strength", "+10% Fire Resistance", "Uncursed"]);
	}

	/// <summary>Heavy armor names what it costs the wearer, its slower step and shorter dodge, beside its points.</summary>
	[TestCase]
	public void ArmorShowsItsSpeedAndDodgePenalties()
	{
		var plate = (Armor)Create("res://scenes/items/armor/body/captain_plate.tres");
		plate.AttributesKnown = true;
		AssertArray(TooltipLines(plate).Skip(1).Take(3).ToArray()).ContainsExactly($"{plate.ScaledArmorPoints} Armor",
			StatModifier.FormatValue(plate.SpeedModifier - 1, true) + " Speed",
			StatModifier.FormatValue(plate.DodgeDistanceModifier - 1, true) + " Dodge Distance");
	}

	[TestCase]
	public void CreationCursesByChanceAndHarmfulTypesAlways()
	{
		ItemCreationPolicy policy = Policy;
		Item ring = TestFactories.Load<Item>(Ring);
		Item frailty = TestFactories.Load<Item>(Frailty);
		using var rng = GenerationRandom.Create(42, "curse-creation");
		var atlas = TestFactories.Load<WorldAtlas>(TestFactories.AtlasPath);
		FloorPlace twelve = atlas.Place(12, 1), three = atlas.Place(3, 1);
		int cursed = 0;
		for (int i = 0; i < 400; i++)
		{
			var created = (EquipableItem)ItemFactory.Create(ring, policy, twelve, rng);
			AssertBool(created.CurseStatusKnown).IsFalse();
			if (created.IsCursed)
			{
				cursed++;
				AssertBool(created.Curse.Family is CurseFamily.Blight or CurseFamily.Darkness or CurseFamily.RestlessDead).IsTrue();
			}
		}
		AssertInt(cursed).IsBetween((int)(400 * (policy.OrdinaryCurseChance + policy.BargainChance) * 0.6f), (int)(400 * (policy.OrdinaryCurseChance + policy.BargainChance) * 1.4f));

		for (int i = 0; i < 20; i++)
		{
			var harmful = (EquipableItem)ItemFactory.Create(frailty, policy, three, rng);
			AssertBool(harmful.Curse?.Family == CurseFamily.Darkness && !harmful.IsBargain).IsTrue();
		}

		EquipableItem fixedRing = Create(Frailty);
		AssertBool(fixedRing.IsCursed || !fixedRing.CurseStatusKnown).IsFalse();
	}

	[TestCase]
	public void TheTierGateDoesNotTurnBargainsIntoOrdinaryCurses()
	{
		var policy = (ItemCreationPolicy)Policy.Duplicate();
		policy.OrdinaryCurseChance = 0;
		policy.BargainChance = 1;
		var atlas = TestFactories.Load<WorldAtlas>(TestFactories.AtlasPath);
		var sword = TestFactories.Load<Item>(Sword);
		using var rng = GenerationRandom.Create(42, "bargains");
		AssertBool(((EquipableItem)ItemFactory.Create(sword, policy, atlas.Place(1, 1), rng)).IsCursed).IsFalse();
		var drop = (EquipableItem)ItemFactory.Create(sword, policy, atlas.Place(6, 1), rng);
		AssertBool(drop.IsBargain && drop.Curse?.Accepts(drop) == true && !drop.CurseStatusKnown).IsTrue();
		var data = ItemSaveCodec.Capture(drop, 1);
		foreach (string id in new[] { null, "darkness", "unlisted" })
		{
			data.CurseId = id;
			bool rejected = false;
			try { ItemSaveCodec.Restore(data); } catch (System.InvalidOperationException) { rejected = true; }
			AssertBool(rejected).IsTrue();
		}
	}

	[TestCase]
	public async Task BurdenDelaysDodgingAndEquipRevealsTheCurse()
	{
		EquipableItem shield = Create(Shield);
		shield.Curse = TestFactories.Load<CurseProfile>("res://scenes/items/curse_profiles/burden.tres");
		shield.CurseStatusKnown = false;
		shield.Quality = ItemQuality.Magic;
		shield.Affixes = [new RolledAffix { NameFragment = "Sturdy", Kind = AffixKind.Prefix, Modifiers = [new StatModifier { Stat = StatType.Armor, Value = 2 }] }];
		shield.AttributesKnown = false;
		static bool ShowsPenalty(List<string> lines) => lines.Any(line => line.Contains("Burden"));
		AssertBool(ShowsPenalty(TooltipLines(shield))).IsFalse();

		using var runner = TestFactories.LoadCombatHarness();
		Player player = (await TestFactories.SettleCombatHarness(runner)).Player;
		float cooldown = player.DodgeComponent.CooldownScale;
		InventoryItemSlot entry = Add(player.Inventory, shield);
		var howl = TestFactories.Load<SoundCueProfile>("res://scenes/audio/sound_cue_profiles/curse.tres");
		int howls = 0;
		SignalBus.WorldSoundEmittedEventHandler listen = (cue, _, _) => howls += cue == howl ? 1 : 0;
		SignalBus.Instance.WorldSoundEmitted += listen;
		AssertBool(player.Inventory.Equip(entry, EquipmentSlot.ShieldHand).Success).IsTrue();
		SignalBus.Instance.WorldSoundEmitted -= listen;
		AssertInt(howls).IsEqual(1);
		AssertFloat(player.DodgeComponent.CooldownScale).IsEqualApprox(cooldown * 1.35f, 0.001f);
		// Equipping reveals whether the item is cursed, never its numbers: those come from use.
		AssertBool(shield.CurseStatusKnown && !shield.AttributesKnown).IsTrue();
		List<string> revealed = TooltipLines(shield);
		AssertBool(revealed.Contains("+? Armor")).IsTrue();
		AssertBool(ShowsPenalty(revealed)).IsTrue();
		float armor = player.Stats.Armor;
		player.Inventory.ChangeItem<EquipableItem>(entry, item => item.IsBargain = true);
		AssertFloat(player.HurtBoxComponent.Armor).IsEqualApprox(armor * 1.15f, .001f);
		var dodge = player.DodgeComponent;
		dodge.RestoreCharges(0, 100, 100);
		AssertFloat(dodge.IntervalRemaining).IsEqualApprox(dodge.DodgeDef.CooldownDuration * 1.35f, .001f);
		player.Inventory.ChangeItem<EquipableItem>(entry, item => item.LiftCurse());
		AssertFloat(dodge.IntervalRemaining).IsEqualApprox(dodge.DodgeDef.CooldownDuration, .001f);
		AssertFloat(player.HurtBoxComponent.Armor).IsEqualApprox(armor, .001f);
	}

	/// <summary>A curse holds a weapon in its hand: it neither changes hands nor keeps the other weapon from coming off.</summary>
	[TestCase]
	public void ACursedOffhandWeaponStaysInItsHand()
	{
		var inventory = new Inventory { BaseCapacity = 10 };
		InventoryItemSlot sword = Add(inventory, Create("res://scenes/items/weapons/longsword.tres"));
		InventoryItemSlot axe = Add(inventory, Cursed("res://scenes/items/weapons/axe.tres"));
		AssertBool(inventory.Equip(sword, EquipmentSlot.WeaponHand).Success).IsTrue();
		AssertBool(inventory.Equip(axe, EquipmentSlot.ShieldHand).Success).IsTrue();

		AssertInt((int)inventory.SwapHands().Failure).IsEqual((int)ItemFailure.Cursed);
		AssertObject(inventory.EquippedItems[EquipmentSlot.WeaponHand]).IsEqual(sword);
		AssertBool(inventory.Unequip(sword).Success).IsTrue();
		AssertObject(inventory.EquippedItems[EquipmentSlot.WeaponHand]).IsNull();
		AssertObject(inventory.EquippedItems[EquipmentSlot.ShieldHand]).IsEqual(axe);
	}

	[TestCase]
	public void AWornCursedItemCannotBeRemovedDisplacedOrDestroyed()
	{
		var inventory = new Inventory { BaseCapacity = 10 };
		EquipableItem cursed = Cursed(Ring);
		InventoryItemSlot entry = Add(inventory, cursed);
		AssertBool(inventory.Equip(entry, EquipmentSlot.LeftRing).Success).IsTrue();

		AssertInt((int)inventory.Unequip(entry).Failure).IsEqual((int)ItemFailure.Cursed);
		AssertInt((int)inventory.Unequip(EquipmentSlot.LeftRing).Failure).IsEqual((int)ItemFailure.Cursed);
		AssertInt((int)inventory.Equip(entry, EquipmentSlot.RightRing).Failure).IsEqual((int)ItemFailure.Cursed);

		InventoryItemSlot other = Add(inventory, Create(OtherRing));
		ItemOperationResult displaced = inventory.Equip(other, EquipmentSlot.LeftRing);
		AssertInt((int)displaced.Failure).IsEqual((int)ItemFailure.Cursed);
		AssertBool(displaced.Subject == cursed).IsTrue();
		AssertBool(inventory.EquippedItems[EquipmentSlot.LeftRing] == entry).IsTrue();
		AssertBool(inventory.Equip(other).Success).IsTrue();
		AssertBool(inventory.EquippedItems[EquipmentSlot.RightRing] == other).IsTrue();

		AssertInt((int)inventory.CanRemove(entry, 1).Failure).IsEqual((int)ItemFailure.Cursed);
		inventory.DestroyItem(entry);
		inventory.RemoveItem(entry, 1);
		AssertBool(inventory.Items.Contains(entry)).IsTrue();
		AssertBool(inventory.EquippedItems[EquipmentSlot.LeftRing] == entry).IsTrue();
	}

	[TestCase]
	public void ATwoHandedWeaponCannotDisplaceACursedShield()
	{
		var inventory = new Inventory { BaseCapacity = 10 };
		InventoryItemSlot shield = Add(inventory, Cursed(Shield));
		inventory.Equip(shield, EquipmentSlot.ShieldHand);
		InventoryItemSlot axe = Add(inventory, Create(TwoHandedAxe));

		AssertInt((int)inventory.Equip(axe).Failure).IsEqual((int)ItemFailure.Cursed);
		AssertBool(inventory.EquippedItems[EquipmentSlot.WeaponHand] == null).IsTrue();
		AssertBool(inventory.EquippedItems[EquipmentSlot.ShieldHand] == shield).IsTrue();
	}

	[TestCase]
	public void OnlyIdentifyRevealsTheCurseAndNamesLeadWithIt()
	{
		EquipableItem sword = Cursed(Sword);
		var slot = new InventoryItemSlot { Item = sword };
		var identify = new IdentifyScrollEffect();

		AssertString(ItemIdentity.ResolveDisplayName(sword)).IsEqual("Broadsword");
		AssertBool(identify.IsValidTarget(null, slot)).IsTrue();
		sword.RevealAttributes(); // what learning it by use does
		AssertBool(sword.CurseStatusKnown).IsFalse();

		identify.ApplyToTarget(null, slot);
		AssertBool(sword.CurseStatusKnown).IsTrue();
		AssertString(ItemIdentity.ResolveDisplayName(sword)).IsEqual("Cursed Broadsword");
		AssertBool(identify.IsValidTarget(null, slot)).IsFalse();
	}

	[TestCase]
	public void RemoveCurseTargetsAnythingNotKnownUncursedAndLeavesItKnownUncursed()
	{
		var removeCurse = new RemoveCurseScrollEffect();
		EquipableItem unknownUncursed = Create(Ring);
		unknownUncursed.CurseStatusKnown = false;
		EquipableItem knownUncursed = Create(Ring);
		EquipableItem knownCursed = Cursed(Ring);
		knownCursed.CurseStatusKnown = true;

		AssertBool(removeCurse.IsValidTarget(null, new InventoryItemSlot { Item = unknownUncursed })).IsTrue();
		AssertBool(removeCurse.IsValidTarget(null, new InventoryItemSlot { Item = knownUncursed })).IsFalse();
		AssertBool(removeCurse.IsValidTarget(null, new InventoryItemSlot { Item = knownCursed })).IsTrue();

		var inventory = new Inventory { BaseCapacity = 5 };
		InventoryItemSlot entry = Add(inventory, knownCursed);
		inventory.Equip(entry, EquipmentSlot.LeftRing);
		EquipableItem changed = null;
		inventory.EquippedItemChanged += item => changed = item;
		inventory.ChangeItem<EquipableItem>(entry, item => item.LiftCurse());

		AssertBool(changed == knownCursed).IsTrue();
		AssertBool(inventory.EquippedItems[EquipmentSlot.LeftRing] == entry).IsTrue();
		AssertBool(knownCursed.IsCursed || !knownCursed.CurseStatusKnown).IsFalse();
		AssertBool(inventory.Unequip(entry).Success).IsTrue();

		unknownUncursed.LiftCurse();
		AssertBool(unknownUncursed.CurseStatusKnown && !unknownUncursed.IsCursed).IsTrue();
	}

	[TestCase]
	public void EnchantLiftsACurse()
	{
		EquipableItem sword = Cursed(Sword);
		var ladder = TestFactories.Load<QualityLadder>("res://scenes/items/quality/quality_ladder.tres");

		AssertBool(LootRoller.Enchant(sword, TestFactories.Place(10), new RandomNumberGenerator { Seed = 2 }, ladder)).IsTrue();

		AssertBool(sword.IsCursed || !sword.CurseStatusKnown).IsFalse();
	}

	[TestCase]
	public void SaveAndRestoreKeepTheCurseAndWhatIsKnown()
	{
		EquipableItem ring = Cursed(Ring);

		var restored = (EquipableItem)ItemSaveCodec.Restore(ItemSaveCodec.Capture(ring, 1));

		AssertBool(restored.IsCursed).IsTrue();
		AssertBool(restored.CurseStatusKnown).IsFalse();
		AssertString(restored.Curse.Id).IsEqual(ring.Curse.Id);
		AssertBool(restored.IsBargain).IsEqual(ring.IsBargain);
	}

	[TestCase]
	public void CursedItemShowsCurseAuraInInventoryOnlyWhenCurseStatusIsKnown()
	{
		var panel = TestFactories.AddToSceneTree(
			TestFactories.Load<PackedScene>("res://scenes/ui/item_slot_panel.tscn").Instantiate<ItemSlotPanel>());
		Preview preview = panel.GetNode<ItemIcon>("%Icon").Preview;

		EquipableItem sword = Cursed(Sword);
		AssertBool(sword.CurseStatusKnown).IsFalse();

		// 1. Unknown curse in backpack slot: no active aura, render-once
		panel.SetItem(new InventoryItemSlot { Item = sword }, isEquipped: false);
		AssertBool(preview.AuraPresenter?.ActiveEffect != null).IsFalse();
		AssertInt((int)preview.RenderTargetUpdateMode).IsEqual((int)SubViewport.UpdateMode.Once);

		// 2. Revealed curse: shows curse aura, renders live
		sword.RevealCurseStatus();
		AssertObject(preview.AuraPresenter).IsNotNull();
		AssertBool(preview.AuraPresenter.ActiveEffect != null).IsTrue();
		AssertString(preview.AuraPresenter.ActiveEffect?.Id.ToString()).IsEqual("cursed_item");
		AssertInt((int)preview.RenderTargetUpdateMode).IsEqual((int)SubViewport.UpdateMode.Always);

		// 3. Equipped slot also shows curse aura
		panel.SetItem(new InventoryItemSlot { Item = sword }, isEquipped: true);
		AssertBool(preview.AuraPresenter.ActiveEffect != null).IsTrue();
		AssertString(preview.AuraPresenter.ActiveEffect?.Id.ToString()).IsEqual("cursed_item");
		AssertInt((int)preview.RenderTargetUpdateMode).IsEqual((int)SubViewport.UpdateMode.Always);

		// 4. Lifting the curse ends the aura and returns to render-once
		sword.LiftCurse();
		AssertBool(preview.AuraPresenter.ActiveEffect != null).IsFalse();
		AssertInt((int)preview.RenderTargetUpdateMode).IsEqual((int)SubViewport.UpdateMode.Once);

		// 5. Uncursed item has no aura
		panel.SetItem(new InventoryItemSlot { Item = Create(Sword) }, isEquipped: false);
		AssertBool(preview.AuraPresenter?.ActiveEffect != null).IsFalse();
		AssertInt((int)preview.RenderTargetUpdateMode).IsEqual((int)SubViewport.UpdateMode.Once);

		// 6. Clearing the slot removes the aura and hides the view
		panel.SetItem(null, isEquipped: false);
		AssertObject(preview.AuraPresenter).IsNull();
		AssertBool(panel.GetNode<ItemIcon>("%Icon").View.Visible).IsFalse();
		AssertInt((int)preview.RenderTargetUpdateMode).IsEqual((int)SubViewport.UpdateMode.Disabled);

		// 7. Repopulating the slot restores rendering
		panel.SetItem(new InventoryItemSlot { Item = Create(Sword) }, isEquipped: false);
		AssertBool(panel.GetNode<ItemIcon>("%Icon").View.Visible).IsTrue();
		AssertInt((int)preview.RenderTargetUpdateMode).IsEqual((int)SubViewport.UpdateMode.Once);
	}
}