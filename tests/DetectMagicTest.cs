namespace RogueGauntlet.Tests;

using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Detect Magic through the real player: the potion shows which carried and nearby items are cursed and which are clean,
/// lights the curse aura on a cursed pickup, names a Rare's unknown properties without their numbers or any glow, and
/// leaves jewelry types and items beyond its reach hidden.
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class DetectMagicTest
{
	private const string Sword = "res://scenes/items/weapons/longsword.tres";
	private const string Armor = "res://scenes/items/armor/body/barbarian_harness.tres";
	private const string Ring = "res://scenes/items/jewelry/ring/ring_dexterity_1.tres";
	private const string Crystal = "res://scenes/items/crystals/crystal_chain_lightning.tres";
	private const string OtherCrystal = "res://scenes/items/crystals/crystal_frost_nova.tres";
	private const string Wand = "res://scenes/items/weapons/wand.tres";

	[TestCase]
	public async Task ShowsCursesAndPropertiesOnCarriedAndNearbyItemsOnly()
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
		EquipableItem rareSword = Rolled(Sword, ItemQuality.Rare, cursed: false);
		RolledAffix Affix(string name, AffixKind kind, StatType stat, float value) =>
			new() { NameFragment = name, Group = name, Kind = kind, Modifiers = [new StatModifier { Stat = stat, Value = value }] };
		rareSword.Affixes = [Affix("Vicious", AffixKind.Prefix, StatType.MaxDamage, 3), Affix("of the Ox", AffixKind.Suffix, StatType.Strength, 1),
			Affix("Fireproof", AffixKind.Prefix, StatType.FireResistance, 0.1f)];
		RolledAffix unknown = rareSword.Affixes[2];
		AssertBool(rareSword.IsNamed(rareSword.Affixes[0]) && rareSword.IsNamed(rareSword.Affixes[1]) && !rareSword.IsNamed(unknown)).IsTrue();
		var crystal = (SpellCrystal)ItemFactory.Create(TestFactories.Load<Item>(Crystal));
		LootRoller.RollCrystal(crystal, place, rng, policy, ItemQuality.Magic, cursed: true);
		foreach (Item item in new Item[] { cursedSword, cleanArmor, rareSword, crystal }) AssertBool(player.Inventory.TryAdd(item).Success).IsTrue();

		LootableItem near = Lying(harness, Ring, player.GlobalPosition + new Vector3(3, 0, 0));
		LootRoller.ApplyRoll((EquipableItem)near.Item, place, rng, policy, ItemQuality.Normal, cursed: true);
		LootableItem far = Lying(harness, Ring, player.GlobalPosition + new Vector3(60, 0, 0));
		LootRoller.ApplyRoll((EquipableItem)far.Item, place, rng, policy, ItemQuality.Normal, cursed: true);
		LootableItem nearWand = Lying(harness, Wand, player.GlobalPosition + new Vector3(-3, 0, 0));
		LootableItem nearMagic = Lying(harness, Sword, player.GlobalPosition + new Vector3(0, 0, 3));
		LootRoller.ApplyRoll((EquipableItem)nearMagic.Item, place, rng, policy, ItemQuality.Magic, cursed: false);
		LootableItem farCrystal = Lying(harness, OtherCrystal, player.GlobalPosition + new Vector3(-60, 0, 0));
		LootRoller.RollCrystal((SpellCrystal)farCrystal.Item, place, rng, policy, ItemQuality.Normal, cursed: false);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		ItemAuraPresenter nearAura = near.FindChildren("*", nameof(ItemAuraPresenter), true, false).OfType<ItemAuraPresenter>().Single();
		AssertObject(nearAura.ActiveEffect).IsNull();

		var potion = (ConsumableItem)ItemFactory.Create(TestFactories.Load<Item>("res://scenes/items/potions/potion_detect_magic_medium.tres"));
		AssertBool(Effect.ApplyAll(potion.Effects, player, default)).IsTrue();

		AssertString(ItemIdentity.ResolveDisplayName(cursedSword)).StartsWith("Cursed ");
		AssertBool(cleanArmor.CurseStatusKnown && !cleanArmor.IsCursed).IsTrue();
		AssertBool(crystal.CurseStatusKnown && crystal.IsCursed).IsTrue();
		AssertString(ItemIdentity.ComposeDisplayName(crystal, knowledge)).IsEqual("Cursed Magic Crystal of Chain Lightning");
		AssertBool(((ICursable)near.Item).CurseStatusKnown).IsTrue();
		AssertObject(nearAura.ActiveEffect).IsNotNull();
		AssertBool(((ICursable)far.Item).CurseStatusKnown).IsFalse();
		AssertBool(((ICursable)farCrystal.Item).CurseStatusKnown).IsFalse();

		// Spell names are never disguised; jewelry keeps its disguise.
		AssertString(ItemIdentity.ComposeDisplayName(nearWand.Item, knowledge)).IsEqual("Wand of Fireball");
		AssertBool(ItemIdentity.IsTypeKnown(near.Item, knowledge)).IsFalse();

		// A Rare's unknown property gets its name, never its number, and clean magic gear shows no glow.
		AssertBool(rareSword.IsNamed(unknown) && !rareSword.AttributesKnown).IsTrue();
		AssertBool(((EquipableItem)nearMagic.Item).MagicSensed).IsTrue();
		ItemAuraPresenter magicAura = nearMagic.FindChildren("*", nameof(ItemAuraPresenter), true, false).OfType<ItemAuraPresenter>().Single();
		AssertObject(magicAura.ActiveEffect).IsNull();
		AssertBool(cursedSword.MagicSensed).IsFalse();
		var restored = (EquipableItem)ItemSaveCodec.Restore(ItemSaveCodec.Capture(rareSword, 1));
		AssertBool(restored.IsNamed(restored.Affixes[2])).IsTrue();
		AssertString(JsonSerializer.Serialize(ItemSaveCodec.Capture(restored, 1))).IsEqual(JsonSerializer.Serialize(ItemSaveCodec.Capture(rareSword, 1)));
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
