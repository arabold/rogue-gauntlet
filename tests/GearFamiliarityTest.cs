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
		EquipableItem Wear(string path, params RolledAffix[] more)
		{
			var item = (EquipableItem)ItemFactory.Create(TestFactories.Load<Item>(path));
			item.Quality = ItemQuality.Magic;
			item.Affixes = [new RolledAffix { NameFragment = "of the Ox", Kind = AffixKind.Suffix, Modifiers = [new StatModifier { Stat = StatType.Strength, Value = 2 }] }, .. more];
			item.AttributesKnown = false;
			AssertBool(player.Inventory.TryAdd(item).Success).IsTrue();
			AssertBool(player.Inventory.Equip(player.Inventory.Items.Single(entry => entry.Item == item)).Success).IsTrue();
			return item;
		}
		var keen = new RolledAffix { NameFragment = "Keen", Kind = AffixKind.Prefix, Modifiers = [new StatModifier { Stat = StatType.CritChance, Value = 0.05f }] };
		var sturdy = new RolledAffix { NameFragment = "Sturdy", Kind = AffixKind.Prefix, Modifiers = [new StatModifier { Stat = StatType.MaxHealth, Value = 50 }] };
		EquipableItem sword = Wear(Sword, keen), armor = Wear(Armor), ring = Wear(Ring, sturdy);
		var announced = new System.Collections.Generic.List<EquipableItem>();
		player.Inventory.EquippedItemChanged += announced.Add;
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		// A lasting effect's ticks are neither hits nor blows: one the hero lit on a monster, one burning the hero.
		DamageContext Tick(Node owner, DamageSourceFlags faction) => new()
		{
			Amount = 3, OwnerNode = owner, SourceNode = owner, Faction = faction, DeliveryKind = DamageDeliveryKind.Status,
			BypassArmor = true, SuppressHitReaction = true, Random = new RandomNumberGenerator(),
		};
		((ICombatDamageable)harness.PracticeTarget).ResolveDamage(Tick(player, DamageSourceFlags.Player));
		player.HurtBoxComponent.ResolveDamage(Tick(harness.PracticeTarget, DamageSourceFlags.Enemy));
		AssertFloat(sword.Familiarity + armor.Familiarity).IsEqual(0);
		// A quick lesson, so a few contacts and seconds teach what a floor of fighting would.
		player.FindChildren("*", nameof(GearFamiliarityComponent), true, false).OfType<GearFamiliarityComponent>().Single()
			.Profile = new FamiliarityProfile { HitsToLearn = 2, BlowsToLearn = 2, SecondsToLearn = 4 };

		// The sheet still counts the hidden strength, but shows only what is known and marks strength as hidden; the
		// sword's crit stays in its own hand, so it marks no hero-wide stat.
		PlayerStats known = player.Stats.KnownView(player.Inventory.WornGear, out var hidden);
		AssertFloat(player.Stats.Strength - known.Strength).IsEqualApprox(6, 0.001f);
		AssertBool(hidden.SetEquals([StatType.Strength, StatType.MaxHealth])).IsTrue();

		await TestFactories.AwaitPhysicsUntil(runner, () => { harness.ExecuteCommand("attack"); return sword.AttributesKnown; });
		AssertFloat(armor.Familiarity).IsEqual(0);
		// Learning is a change to a worn item, which the hand panels redraw from.
		AssertBool(announced.Contains(sword)).IsTrue();

		for (int blow = 0; blow < 2; blow++)
			player.HurtBoxComponent.ResolveDamage(20, Vector3.Forward, harness.PracticeTarget, DamageSourceFlags.Enemy);
		AssertBool(armor.AttributesKnown).IsTrue();

		AssertBool(ring.AttributesKnown).IsFalse();
		// Learning the ring's health bonus at full health keeps the hero at full health.
		player.HealthComponent.SetHealth(player.Stats.MaxHealth, player.Stats.MaxHealth);
		await TestFactories.AwaitPhysicsUntil(runner, () => ring.AttributesKnown);
		AssertFloat(player.HealthComponent.CurrentHealth).IsEqual(player.Stats.MaxHealth);
		player.Stats.KnownView(player.Inventory.WornGear, out hidden);
		AssertInt(hidden.Count).IsEqual(0);
		player.Inventory.EquippedItemChanged -= announced.Add;
	}

	[TestCase]
	public void TheShippedLessonsLearnOnTheirLastStep()
	{
		var profile = TestFactories.Load<FamiliarityProfile>("res://scenes/player/familiarity_profile.tres");
		foreach (int steps in new[] { profile.HitsToLearn, profile.BlowsToLearn })
		{
			var item = new EquipableItem { Quality = ItemQuality.Magic, AttributesKnown = false };
			for (int step = 1; step < steps; step++) AssertBool(item.Learn(1f / steps)).IsFalse();
			AssertBool(item.Learn(1f / steps)).IsTrue();
			AssertFloat(item.Familiarity).IsEqual(1);
		}
	}
}