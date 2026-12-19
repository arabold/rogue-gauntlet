namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Worn gear learns its hidden numbers by use through the real hero: a weapon from the hits it lands, armor from the
/// blows its wearer takes, jewelry from time worn. Until then the stat sheet keeps their share out of the numbers it
/// shows and marks what they touch.
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class GearFamiliarityTest
{
	private const string Sword = "res://scenes/items/weapons/longsword.tres";
	private const string Armor = "res://scenes/items/armor/body/barbarian_harness.tres";
	private const string Ring = "res://scenes/items/jewelry/ring/ring_dexterity_1.tres";

	[TestCase]
	public async Task WeaponsLearnByHitsArmorByBlowsAndJewelryByWear()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		var player = harness.Player;
		EquipableItem Wear(string path)
		{
			var item = (EquipableItem)ItemFactory.Create(TestFactories.Load<Item>(path));
			item.Quality = ItemQuality.Magic;
			item.Affixes = [new RolledAffix { NameFragment = "of the Ox", Kind = AffixKind.Suffix, Modifiers = [new StatModifier { Stat = StatType.Strength, Value = 2 }] }];
			item.AttributesKnown = false;
			AssertBool(player.Inventory.TryAdd(item).Success).IsTrue();
			AssertBool(player.Inventory.Equip(player.Inventory.Items.Single(entry => entry.Item == item)).Success).IsTrue();
			return item;
		}
		EquipableItem sword = Wear(Sword), armor = Wear(Armor), ring = Wear(Ring);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		// A quick lesson, so a few contacts and seconds teach what a floor of fighting would.
		player.FindChildren("*", nameof(GearFamiliarityComponent), true, false).OfType<GearFamiliarityComponent>().Single()
			.Profile = new FamiliarityProfile { HitsToLearn = 2, BlowsToLearn = 2, SecondsToLearn = 4 };

		// The sheet still counts the hidden strength, but shows only what is known and marks strength as hidden.
		PlayerStats known = player.Stats.KnownView(player.Inventory.WornGear, out var hidden);
		AssertFloat(player.Stats.Strength - known.Strength).IsEqualApprox(6, 0.001f);
		AssertBool(hidden.SetEquals([StatType.Strength])).IsTrue();

		await TestFactories.AwaitPhysicsUntil(runner, () => { harness.ExecuteCommand("attack"); return sword.AttributesKnown; });
		AssertFloat(armor.Familiarity).IsEqual(0);

		for (int blow = 0; blow < 2; blow++)
			player.HurtBoxComponent.ResolveDamage(20, Vector3.Forward, harness.PracticeTarget, DamageSourceFlags.Enemy);
		AssertBool(armor.AttributesKnown).IsTrue();

		AssertBool(ring.AttributesKnown).IsFalse();
		await TestFactories.AwaitPhysicsUntil(runner, () => ring.AttributesKnown);
		player.Stats.KnownView(player.Inventory.WornGear, out hidden);
		AssertInt(hidden.Count).IsEqual(0);
	}
}