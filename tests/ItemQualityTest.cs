namespace RogueGauntlet.Tests;

using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Item qualities: introduction depths and odds of the authored <see cref="QualityLadder"/>, base-stat bands, rounding
/// of scaled values, what creation rolls, the naming grammar, and the base-tier depth bands every loot table drops in.
/// Needs the Godot runtime for Resources and <c>RandomNumberGenerator</c>.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class ItemQualityTest
{
	private const string LadderPath = "res://scenes/items/quality/quality_ladder.tres";

	private static QualityLadder Ladder => TestFactories.Load<QualityLadder>(LadderPath);
	private static ItemCreationPolicy Policy => TestFactories.Load<ItemCreationPolicy>("res://scenes/items/dungeon_item_policy.tres");

	private static T Copy<T>(string path) where T : Item => (T)ItemFactory.CopyDefinition(TestFactories.Load<Item>(path));

	[TestCase]
	public void AuthoredLadderDefinesEveryQualityOnce()
	{
		AssertArray(Ladder.Validate()).IsEmpty();
	}

	[TestCase]
	public void WeightStartsAtTheIntroductionDepthAndGrowsFromThere()
	{
		var level = new QualityLevel { Placement = TestFactories.DeepBand(5), StartWeight = 1.5f, WeightPerDepth = 0.4f };

		AssertFloat(level.WeightAt(TestFactories.DeepPlace(4))).IsEqual(0f);
		AssertFloat(level.WeightAt(TestFactories.DeepPlace(5))).IsEqualApprox(1.5f, 0.001f);
		AssertFloat(level.WeightAt(TestFactories.DeepPlace(15))).IsEqualApprox(5.5f, 0.001f);
		AssertFloat(new QualityLevel { StartWeight = 15f, WeightPerDepth = -2f }.WeightAt(TestFactories.DeepPlace(20))).IsEqual(0f);
	}

	[TestCase]
	public void MagicAndRareArriveAtTheirIntroductionDepthsAndLowerQualitiesNeverVanish()
	{
		QualityLadder ladder = Ladder;
		var rng = new RandomNumberGenerator { Seed = 11 };
		var seen = new HashSet<(uint Depth, ItemQuality Quality)>();
		var atlas = TestFactories.Load<WorldAtlas>(TestFactories.AtlasPath);
		for (uint depth = 1; depth <= 24; depth++)
		{
			var place = atlas.Place(depth, 1);
			for (int i = 0; i < 200; i++) { seen.Add((depth, ladder.Roll(place, rng))); }
		}

		AssertBool(seen.Contains((1, ItemQuality.Magic))).IsTrue();
		AssertBool(seen.Any(s => s.Quality == ItemQuality.Rare && s.Depth < 3)).IsFalse();
		AssertBool(seen.Contains((3, ItemQuality.Rare)) || seen.Contains((4, ItemQuality.Rare))).IsTrue();
		AssertBool(seen.Contains((12, ItemQuality.Magic)) && seen.Contains((12, ItemQuality.Rare))).IsTrue();
		AssertBool(seen.Contains((24, ItemQuality.Normal)) && seen.Contains((24, ItemQuality.Poor))).IsTrue();
	}

	[TestCase]
	public void CreationRollsAdjectivesScalesAndAffixesThatMatchTheQuality()
	{
		ItemCreationPolicy policy = Policy;
		QualityLadder ladder = policy.QualityLadder;
		string[] paths = ["res://scenes/items/weapons/broadsword.tres", "res://scenes/items/armor/shield/shield_wooden.tres",
			"res://scenes/items/jewelry/ring/ring_strength_1.tres"];
		Item[] definitions = paths.Select(path => TestFactories.Load<Item>(path)).ToArray();
		var qualities = new HashSet<ItemQuality>();
		using var rng = GenerationRandom.Create(42, "quality-creation");
		var place = TestFactories.Place(16);
		for (int i = 0; i < 150; i++)
		{
			var item = (EquipableItem)ItemFactory.Create(definitions[i % definitions.Length], policy, place, rng);
			qualities.Add(item.Quality);
			EquipmentRollTable table = item.RollTable;
			string[] words = item.Quality switch
			{
				ItemQuality.Poor => table.PoorAdjectives,
				ItemQuality.Superior => table.SuperiorAdjectives,
				_ => [""],
			};
			AssertBool(words.Contains(item.QualityAdjective)).IsTrue();
			AssertBool(item.AttributesKnown).IsEqual(item.Quality < ItemQuality.Magic);
			QualityLevel level = ladder.Level(item.Quality);
			AssertFloat(item.MagnitudeScale).IsBetween(level.MinScale, level.MaxScale);
			AssertInt(item.Affixes.Count).IsBetween(level.MinAffixes, level.MaxAffixes);
			AssertInt(item.Affixes.Select(affix => affix.Group).Distinct().Count()).IsEqual(item.Affixes.Count);
			AssertBool(item.Affixes.All(affix => table.Prefixes.Concat(table.Suffixes).Any(entry => entry.NameFragment == affix.NameFragment))).IsTrue();
		}
		// Every rolled quality's band was exercised, not just the common ones; Unique is authored, never rolled.
		AssertBool(qualities.SetEquals(System.Enum.GetValues<ItemQuality>().Where(quality => quality != ItemQuality.Unique))).IsTrue();
	}

	/// <summary>
	/// Where a roll lands in its quality's ranges leans with depth: a Superior sword rolls the bottom half of its band
	/// where its tier first drops and the top half where its tier stops, the last tier keeps growing past its band deep
	/// down, and a Rare carries its fewest affixes where Rares appear and its most at the end of the run.
	/// </summary>
	[TestCase]
	public void ScalesAndAffixCountsLeanWithDepth()
	{
		ItemCreationPolicy policy = Policy;
		QualityLevel superior = policy.QualityLadder.Level(ItemQuality.Superior), rare = policy.QualityLadder.Level(ItemQuality.Rare);
		float middle = (superior.MinScale + superior.MaxScale) / 2;
		var common = TestFactories.Load<Item>("res://scenes/items/weapons/broadsword.tres");
		var deepest = TestFactories.Load<Item>("res://scenes/items/weapons/sword/sword_sunblade.tres");
		var atlas = TestFactories.Load<WorldAtlas>(TestFactories.AtlasPath);
		using var rng = GenerationRandom.Create(42, "quality-lean");
		EquipableItem Roll(Item definition, FloorPlace place, ItemQuality quality)
		{
			var item = (EquipableItem)ItemFactory.CopyDefinition(definition);
			LootRoller.ApplyRoll(item, place, rng, policy, quality, cursed: false);
			return item;
		}
		Vector2I band = atlas.GearBand(((EquipableItem)common).Tier);
		FloorPlace bandStart = atlas.Place((uint)band.X, 1), bandEnd = atlas.Place((uint)band.Y, 1), belowTheRun = atlas.Place(40, 1),
			rareStart = atlas.Place(rare.Placement.FirstDepthIn(atlas), 1), runEnd = atlas.Place(atlas.LastDepth, 1);
		var early = new HashSet<int>();
		var late = new HashSet<int>();
		for (int i = 0; i < 40; i++)
		{
			AssertFloat(Roll(common, bandStart, ItemQuality.Superior).MagnitudeScale).IsLessEqual(middle);
			AssertFloat(Roll(common, bandEnd, ItemQuality.Superior).MagnitudeScale).IsGreaterEqual(middle);
			AssertFloat(Roll(deepest, belowTheRun, ItemQuality.Superior).MagnitudeScale).IsGreater(superior.MaxScale);
			early.Add(Roll(common, rareStart, ItemQuality.Rare).Affixes.Count);
			late.Add(Roll(deepest, runEnd, ItemQuality.Rare).Affixes.Count);
		}
		// Where Rares first drop they carry the fewest affixes or one more; at the run's end the most or one fewer.
		AssertBool(early.Contains(rare.MinAffixes) && early.Max() < rare.MaxAffixes).IsTrue();
		AssertBool(late.Contains(rare.MaxAffixes) && late.Min() > rare.MinAffixes).IsTrue();
	}

	[TestCase]
	public void ScaledValuesRoundToWholeUnitsAndKeepAtLeastOne()
	{
		var weapon = new Weapon { DamageMin = 3, DamageMax = 5, MagnitudeScale = 1.5f };
		AssertFloat(weapon.ScaledDamageMin).IsEqual(5f);
		AssertFloat(weapon.ScaledDamageMax).IsEqual(8f);
		weapon = new Weapon { DamageMin = 1, DamageMax = 1, MagnitudeScale = 0.3f };
		AssertFloat(weapon.ScaledDamageMin).IsEqual(1f);
		AssertFloat(weapon.ScaledDamageMax).IsEqual(1f);
		AssertInt(new Armor { ArmorPoints = 3, MagnitudeScale = 1.6f }.ScaledArmorPoints).IsEqual(5);
		// Players read whole points and whole percents, never fractions.
		AssertString(StatModifier.FormatValue(11.5f, false)).IsEqual("+12");
		AssertString(StatModifier.FormatValue(-2.5f, false)).IsEqual("-3");
		AssertString(StatModifier.FormatValue(0.125f, true)).IsEqual("+13%");

		// A superior Ring of Frailty is the worst one, still in whole points.
		var frailty = Copy<IdentifiableEquipableItem>("res://scenes/items/jewelry/ring/ring_frailty_1.tres");
		float penalty = frailty.IntrinsicModifiers[0].Value;
		frailty.MagnitudeScale = 1.6f;
		float scaled = frailty.StatModifiers.First().Value;
		AssertFloat(scaled).IsLess(penalty * 1.5f);
		AssertFloat(scaled).IsEqual(Mathf.Round(scaled));

		var lethargy = Copy<IdentifiableEquipableItem>("res://scenes/items/jewelry/ring/ring_lethargy.tres");
		AssertFloat(lethargy.StatModifiers.First().Value).IsEqual(lethargy.IntrinsicModifiers[0].Value);
		lethargy.MagnitudeScale = 1.3f;
		AssertFloat(lethargy.StatModifiers.First().Value).IsEqualApprox(-0.2f, 0.0001f);
	}

	[TestCase]
	public void NamesFollowTheQualityAndJewelryShowsItsValue()
	{
		var sword = Copy<Weapon>("res://scenes/items/weapons/broadsword.tres");
		sword.Quality = ItemQuality.Poor;
		sword.QualityAdjective = "cracked";
		AssertString(sword.ComposeName(sword.Name)).IsEqual("Cracked Broadsword");
		sword.Quality = ItemQuality.Magic;
		sword.Affixes.Add(new RolledAffix { NameFragment = "of the Ox", Kind = AffixKind.Suffix });
		sword.Affixes.Add(new RolledAffix { NameFragment = "Vicious", Kind = AffixKind.Prefix });
		AssertString(sword.ComposeName(sword.Name)).IsEqual("Vicious Broadsword of the Ox");

		var ring = Copy<IdentifiableEquipableItem>("res://scenes/items/jewelry/ring/ring_strength_1.tres");
		AssertString(ring.ComposeName(ring.TrueName)).IsEqual("Ring of Strength +2");
		ring.Quality = ItemQuality.Superior;
		ring.QualityAdjective = "shiny";
		ring.MagnitudeScale = 1.5f;
		AssertString(ring.ComposeName(ring.TrueName)).IsEqual("Shiny Ring of Strength +3");
		var lethargy = Copy<IdentifiableEquipableItem>("res://scenes/items/jewelry/ring/ring_lethargy.tres");
		AssertString(lethargy.ComposeName(lethargy.TrueName)).IsEqual("Ring of Lethargy -15%");

		var service = new IdentificationService();
		service.Initialize(42);
		string descriptor = service.GetAppearance(ring).Descriptor;
		AssertString(ItemIdentity.ComposeDisplayName(ring, service)).IsEqual($"Shiny {descriptor} ring");
		ring.Quality = ItemQuality.Magic;
		ring.QualityAdjective = "";
		ring.MagnitudeScale = 1f;
		ring.Affixes.Add(new RolledAffix { NameFragment = "of the Owl", Kind = AffixKind.Suffix });
		ring.Affixes.Add(new RolledAffix { NameFragment = "Keen", Kind = AffixKind.Prefix });
		AssertString(ItemIdentity.ComposeDisplayName(ring, service)).IsEqual($"Magic {descriptor} ring");
		service.Identify(ring.TypeId);
		AssertString(ItemIdentity.ComposeDisplayName(ring, service)).IsEqual("Keen Ring of Strength +2");
	}

	/// <summary>A Magic item names its properties from the start; use or identify teaches its numbers.</summary>
	[TestCase]
	public void MagicItemsNameTheirPropertiesAndLearnTheirNumbers()
	{
		var sword = Copy<Weapon>("res://scenes/items/weapons/broadsword.tres");
		var rng = new RandomNumberGenerator { Seed = 4 };
		LootRoller.ApplyRoll(sword, TestFactories.Place(12), rng, Policy, ItemQuality.Magic, cursed: false);
		var slot = new InventoryItemSlot { Item = sword };
		var identify = new IdentifyScrollEffect();

		AssertBool(sword.AttributesKnown).IsFalse();
		AssertString(ItemIdentity.ResolveDisplayName(sword)).IsEqual(sword.ComposeName(sword.Name));
		AssertBool(sword.Affixes.All(sword.IsNamed)).IsTrue();
		AssertBool(ItemIdentity.AreStatsKnown(sword)).IsFalse();
		AssertBool(identify.IsValidTarget(null, slot)).IsTrue();

		AssertBool(sword.Learn(0.6f)).IsFalse();
		AssertBool(sword.AttributesKnown).IsFalse();
		AssertBool(sword.Learn(0.6f)).IsTrue();
		AssertBool(sword.AttributesKnown && ItemIdentity.AreStatsKnown(sword)).IsTrue();
		AssertBool(sword.Learn(1)).IsFalse();
		AssertBool(identify.IsValidTarget(null, slot)).IsTrue(); // its curse status is still unknown
		identify.ApplyToTarget(null, slot);
		AssertBool(sword.CurseStatusKnown).IsTrue();
		AssertBool(identify.IsValidTarget(null, slot)).IsFalse();
	}

	[TestCase]
	public void RaresGoByTheirOwnNameAndTheTooltipNamesTheBase()
	{
		var sword = Copy<Weapon>("res://scenes/items/weapons/broadsword.tres");
		LootRoller.ApplyRoll(sword, TestFactories.Place(12), new RandomNumberGenerator { Seed = 4 }, Policy, ItemQuality.Rare, cursed: false);
		RareNameProfile names = Ladder.RareNames;
		string[] words = ItemIdentity.ResolveDisplayName(sword).Split(' ');

		AssertInt(words.Length).IsEqual(2);
		AssertBool(names.FirstWords.Contains(words[0]) && names.Nouns["sword"].Contains(words[1])).IsTrue();
		var view = new ItemDetailsView();
		view.SetItem(sword);
		List<string> lines = [.. view.GetChildren().OfType<Label>().Select(label => label.Text)];
		view.Free();
		AssertString(lines[1]).IsEqual(sword.Name);
		AssertBool(lines.Any(line => line.Contains("Unknown property"))).IsTrue();

		// A Rare ring keeps its own name while its type is hidden; the line below shows the disguise until identified.
		var ring = Copy<IdentifiableEquipableItem>("res://scenes/items/jewelry/ring/ring_strength_1.tres");
		LootRoller.ApplyRoll(ring, TestFactories.Place(12), new RandomNumberGenerator { Seed = 8 }, Policy, ItemQuality.Rare, cursed: false);
		var service = new IdentificationService();
		service.Initialize(42);
		AssertBool(names.Nouns["ring"].Contains(ItemIdentity.ComposeDisplayName(ring, service).Split(' ')[1])).IsTrue();
		AssertString(ItemIdentity.ComposeBaseLine(ring, service)).IsEqual(service.GetDisplayName(ring).UpperFirst());
		service.Identify(ring.TypeId);
		AssertBool(ItemIdentity.ComposeBaseLine(ring, service).StartsWith("Ring of Strength +")).IsTrue();

		// Magic items keep their affix name and no second line.
		var magic = Copy<Weapon>("res://scenes/items/weapons/broadsword.tres");
		LootRoller.ApplyRoll(magic, TestFactories.Place(12), new RandomNumberGenerator { Seed = 4 }, Policy, ItemQuality.Magic, cursed: false);
		AssertString(ItemIdentity.ResolveDisplayName(magic)).Contains(magic.Name);
		AssertObject(ItemIdentity.ResolveBaseLine(magic)).IsNull();
	}

	[TestCase]
	public void EveryKindOfLootGearHasRareNames()
	{
		string[] kinds = [.. Directory.EnumerateFiles(ProjectSettings.GlobalizePath("res://scenes/items"), "*.tres", SearchOption.AllDirectories)
			.Select(path => TestFactories.Load<Resource>(ProjectSettings.LocalizePath(path)))
			.OfType<EquipableItem>().Where(item => item.RollTable != null).Select(item => item.NameKind).Distinct()];

		AssertArray(kinds).Contains("sword", "wand", "staff", "helmet", "body", "shield", "ring", "amulet");
		AssertArray(Ladder.RareNames.Validate(kinds)).IsEmpty();
		AssertObject(TestFactories.Load<QualityLadder>("res://scenes/items/quality/quality_ladder_gatekeeper.tres").RareNames).IsSame(Ladder.RareNames);
	}

	[TestCase]
	public void JewelryCombinesTypeAndItemKnowledge()
	{
		var ring = Copy<IdentifiableEquipableItem>("res://scenes/items/jewelry/ring/ring_strength_1.tres");
		var rng = new RandomNumberGenerator { Seed = 8 };
		LootRoller.ApplyRoll(ring, TestFactories.Place(12), rng, Policy, ItemQuality.Magic, cursed: false);
		var service = new IdentificationService();
		service.Initialize(42);
		string descriptor = service.GetAppearance(ring).Descriptor;

		AssertString(ItemIdentity.ComposeDisplayName(ring, service)).IsEqual($"Magic {descriptor} ring");
		service.Identify(ring.TypeId);
		AssertBool(ItemIdentity.ComposeDisplayName(ring, service).EndsWith("Ring of Strength +2")).IsTrue();
		AssertBool(ring.AttributesKnown).IsFalse();
	}

	[TestCase]
	public void LootTablesFenceBaseTiersByDepth()
	{
		// Jewelry too: tiered pieces drop in their band, tier-0 pieces at every depth.
		var atlas = TestFactories.Load<WorldAtlas>(TestFactories.AtlasPath);
		FloorPlace[] places = [.. Enumerable.Range(1, 26).Select(depth => atlas.Place((uint)depth, 1))];
		var dropped = new HashSet<int>();
		var stocked = new HashSet<int>();
		foreach (string path in Directory.EnumerateFiles(ProjectSettings.GlobalizePath("res://scenes/items/loot"), "*.tres", SearchOption.AllDirectories))
		{
			if (TestFactories.Load<Resource>(ProjectSettings.LocalizePath(path)) is not LootTable table) { continue; }
			stocked.UnionWith(table.Entries.Select(entry => entry?.Item).OfType<EquipableItem>().Select(item => item.Tier).Where(tier => tier > 0));
			using var rng = GenerationRandom.Create(42, "tier-fence");
			foreach (FloorPlace place in places)
			{
				for (int i = 0; i < 100; i++)
				{
					if (table.PickEntry(place, rng)?.Item is not EquipableItem { Tier: > 0 } equipment) { continue; }
					Vector2I band = atlas.GearBand(equipment.Tier);
					AssertBool(LootTableItem.IsWithin(place.Depth, (uint)band.X, (uint)band.Y))
						.OverrideFailureMessage($"{equipment.ResourcePath}: T{equipment.Tier} dropped at depth {place.Depth}").IsTrue();
					dropped.Add(equipment.Tier);
				}
			}
		}
		// Every tier the tables stock drops somewhere; a realm past the last tier (the Sanctum) has none of its own.
		AssertArray(dropped.Order().ToArray()).IsEqual(stocked.Order().ToArray());
	}

	/// <summary>Both kinds of martial weapon can find the four elements, but never two on one roll or enchantment.</summary>
	[TestCase]
	public void DamageAffixesRespectTheWeaponAndSurviveIdentificationAndSave()
	{
		var policy = Policy;
		var early = TestFactories.Place(5);
		var late = TestFactories.Place(23);
		using var rng = GenerationRandom.Create(743, "weapon-elements");
		var sword = Copy<Weapon>("res://scenes/items/weapons/broadsword.tres");
		var bow = Copy<Weapon>("res://scenes/items/weapons/crossbow.tres");
		var staff = Copy<MagicStaff>("res://scenes/items/weapons/staff.tres");
		var frost = Copy<Weapon>("res://scenes/items/weapons/sword/sword_frost.tres");
		var badge = AutoFree(new TextureRect());
		var found = new HashSet<DamageElement>();
		foreach (var weapon in new Weapon[] { sword, bow, staff, frost })
		{
			found.Clear();
			for (int i = 0; i < 80; i++)
			{
				LootRoller.ApplyRoll(weapon, late, rng, policy, ItemQuality.Magic, false);
				AssertBool(LootRoller.Enchant(weapon, late, rng, policy.QualityLadder)).IsTrue();
				var elements = weapon.AffixModifiers.Select(m => ResistanceRules.DamageElementOf(m.Stat))
					.OfType<DamageElement>().ToArray();
				AssertBool(elements.Length <= 1).IsTrue();
				found.UnionWith(elements);
			}
			if (weapon == staff) AssertInt(found.Count).IsEqual(0);
			else if (weapon == frost) AssertBool(found.SetEquals([DamageElement.Water])).IsTrue();
			else AssertBool(found.SetEquals(ResistanceRules.Elements)).IsTrue();
		}
		for (int i = 0; i < 24; i++)
		{
			LootRoller.ApplyRoll(sword, early, rng, policy, ItemQuality.Rare, false);
			AssertFloat(sword.ElementalDamage.Fraction).IsEqual(0);
		}

		// Choose a rolled bonus on a plain base, so the save must recover the roll from its modifiers.
		for (int i = 0; i < 40 && sword.ElementalDamage.Fraction == 0; i++)
			LootRoller.ApplyRoll(sword, late, rng, policy, ItemQuality.Rare, false);
		AssertBool(sword.ElementalDamage.Fraction > 0).IsTrue();
		var restored = (Weapon)ItemSaveCodec.Restore(ItemSaveCodec.Capture(sword, 1));
		AssertThat(restored.ElementalDamage).IsEqual(sword.ElementalDamage);
		restored.RevealAttributes();
		badge.ShowEffectIcon(restored);
		AssertBool(badge.Visible).IsTrue();
		AssertThat(badge.SelfModulate).IsEqual(GamePalette.Element(restored.ElementalDamage.Element));

		// An element among a Rare's unknown properties shows no badge until Detect Magic names it.
		var rare = Copy<Weapon>("res://scenes/items/weapons/broadsword.tres");
		rare.Quality = ItemQuality.Rare;
		rare.AttributesKnown = false;
		rare.Affixes = [
			new RolledAffix { NameFragment = "Sharp", Kind = AffixKind.Prefix, Modifiers = [new StatModifier { Stat = StatType.MaxDamage, Value = 1 }] },
			new RolledAffix { NameFragment = "of the Ox", Kind = AffixKind.Suffix, Modifiers = [new StatModifier { Stat = StatType.Strength, Value = 1 }] },
			new RolledAffix { NameFragment = "Flaming", Kind = AffixKind.Prefix, Modifiers = [new StatModifier { Stat = StatType.FireDamage, Value = 0.1f }] }];
		badge.ShowEffectIcon(rare);
		AssertBool(badge.Visible).IsFalse();
		rare.MagicSensed = true;
		badge.ShowEffectIcon(rare);
		AssertBool(badge.Visible).IsTrue();
	}

	/// <summary>
	/// A gear slot shows how far the item's average hit or armor stands from its plain base's, as roguelikes show
	/// upgrades: quality's scale, damage or armor affixes once identified, and a curse once revealed.
	/// </summary>
	[TestCase]
	public void GearSlotsShowTheirBonusOverThePlainBase()
	{
		var overlay = TestFactories.AddToSceneTree(
			TestFactories.Load<PackedScene>("res://scenes/ui/item_slot_overlay.tscn").Instantiate<ItemSlotOverlay>());
		string Shown(Item item)
		{
			overlay.ShowItem(item, 1);
			return overlay.CornerLabel.Visible ? overlay.CornerLabel.Text : "";
		}
		static StatModifier Flat(StatType stat, float value) => new() { Stat = stat, Value = value };

		// A 3-12 base hits 7.5 on average; a superior one scaled to 4-14 hits 9.
		var sword = new Weapon { DamageMin = 3, DamageMax = 12 };
		AssertString(Shown(sword)).IsEmpty();
		sword.MagnitudeScale = 1.2f;
		AssertString(Shown(sword)).IsEqual("+2");
		AssertString(overlay.CornerLabel.ThemeTypeVariation).IsEqual("CountBonusLabel");

		// A hidden affix stays hidden; identified, +2-3 damage lifts the base to 10 on average.
		sword.MagnitudeScale = 1;
		sword.Affixes = [new RolledAffix { NameFragment = "Vicious", Modifiers = [Flat(StatType.MinDamage, 2), Flat(StatType.MaxDamage, 3)] }];
		sword.AttributesKnown = false;
		AssertString(Shown(sword)).IsEmpty();
		sword.AttributesKnown = true;
		AssertString(Shown(sword)).IsEqual("+3");

		// A curse counts only once revealed, here dropping the hit to 5, below the base's.
		sword.CursePenalty = [Flat(StatType.MinDamage, -4), Flat(StatType.MaxDamage, -6)];
		sword.CurseStatusKnown = false;
		AssertString(Shown(sword)).IsEqual("+3");
		sword.CurseStatusKnown = true;
		AssertString(Shown(sword)).IsEqual("-3");
		AssertString(overlay.CornerLabel.ThemeTypeVariation).IsEqual("CountPenaltyLabel");

		// Armor counts its points: +3 armor on a 2-point vest.
		var vest = new Armor { ArmorPoints = 2, Affixes = [new RolledAffix { Modifiers = [Flat(StatType.Armor, 3)] }] };
		AssertString(Shown(vest)).IsEqual("+3");
	}

}