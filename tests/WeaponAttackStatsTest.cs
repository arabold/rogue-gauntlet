namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// A weapon's damage and crit chance count only for attacks made with it, so two worn weapons never add their damage
/// together, while character-wide modifiers (other gear, buffs, a weapon's attribute affixes) apply to every attack.
/// A weapon replaces the bare hands' base damage. The sheets carry no stat profile, so attributes scale nothing.
/// Needs the Godot runtime for the stat and item Resources.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class WeaponAttackStatsTest
{
	private const string Sword = "res://scenes/items/weapons/longsword.tres";
	private const string Dagger = "res://scenes/items/weapons/dagger.tres";

	/// <summary>A fresh weapon asking nothing, so damage resolves in full (EquipmentRequirementTest covers the penalty).</summary>
	private static Weapon Create(string path)
	{
		var weapon = (Weapon)ItemFactory.Create(TestFactories.Load<Item>(path));
		weapon.RequiredStrength = weapon.RequiredDexterity = weapon.RequiredIntelligence = 0;
		return weapon;
	}

	[TestCase]
	public void WornWeaponDamageCountsOnlyForItsOwnAttacks()
	{
		var stats = new PlayerStats();
		var sword = Create(Sword);
		AttackStats unarmed = stats.ResolveAttack(null);

		stats.AddWeaponModifiers(sword, sword.StatModifiers);

		AssertBool(stats.ResolveAttack(null) == unarmed).IsTrue();
		AssertFloat(stats.MinDamage).IsEqual(unarmed.MinDamage);
		AssertFloat(stats.MaxDamage).IsEqual(unarmed.MaxDamage);
		AttackStats attack = stats.ResolveAttack(sword);
		AssertFloat(attack.MinDamage).IsEqual(sword.ScaledDamageMin);
		AssertFloat(attack.MaxDamage).IsEqual(sword.ScaledDamageMax);
	}

	[TestCase]
	public void PairedMeleeAttacksAddScaledOffhandContribution()
	{
		var stats = new PlayerStats();
		var sword = Create(Sword);
		var dagger = Create(Dagger);

		stats.AddWeaponModifiers(sword, sword.StatModifiers);
		stats.AddWeaponModifiers(dagger, dagger.StatModifiers);

		AttackStats paired = stats.ResolveAttack(sword, dagger);
		float expectedMin = sword.ScaledDamageMin + (dagger.ScaledDamageMin * dagger.OffhandDamageScale);
		float expectedMax = sword.ScaledDamageMax + (dagger.ScaledDamageMax * dagger.OffhandDamageScale);

		AssertFloat(paired.MinDamage).IsEqual(expectedMin);
		AssertFloat(paired.MaxDamage).IsEqual(expectedMax);
		AssertFloat(paired.CritChance).IsEqual(stats.ResolveAttack(sword).CritChance);
	}

	[TestCase]
	public void PairedMeleeAttacksRequireBothWeaponsToBeMelee()
	{
		var stats = new PlayerStats();
		var dagger = Create(Dagger);
		var crossbow = (Weapon)ItemFactory.Create(TestFactories.Load<Item>("res://scenes/items/weapons/crossbow.tres"));
		stats.AddWeaponModifiers(crossbow, crossbow.StatModifiers);
		stats.AddWeaponModifiers(dagger, dagger.StatModifiers);

		// Unarmed main + dagger offhand = no paired bonus
		AssertFloat(stats.ResolveAttack(null, dagger).MaxDamage).IsEqual(stats.ResolveAttack(null).MaxDamage);
		// Crossbow main + dagger offhand = no paired bonus
		AssertFloat(stats.ResolveAttack(crossbow, dagger).MaxDamage).IsEqual(stats.ResolveAttack(crossbow).MaxDamage);
	}

	[TestCase]
	public void CharacterWideDamageModifiersApplyOnceToPairedAttacks()
	{
		var stats = new PlayerStats();
		var sword = Create(Sword);
		var dagger = Create(Dagger);

		stats.AddWeaponModifiers(sword, sword.StatModifiers);
		stats.AddWeaponModifiers(dagger, dagger.StatModifiers);
		stats.AddModifiers(new object(), [
			new StatModifier { Stat = StatType.MaxDamage, Value = 4 }
		]);

		AttackStats paired = stats.ResolveAttack(sword, dagger);
		// The +4 character-wide modifier is folded in once, not twice
		float expectedMax = 4 + sword.ScaledDamageMax + (dagger.ScaledDamageMax * dagger.OffhandDamageScale);
		AssertFloat(paired.MaxDamage).IsEqual(expectedMax);
	}

	/// <summary>Rage's 25% raises the whole paired hit, the off-hand weapon's share too.</summary>
	[TestCase]
	public void CharacterWideDamagePercentagesRaiseBothHandsOfAPairedAttack()
	{
		var stats = new PlayerStats();
		var sword = Create(Sword);
		var dagger = Create(Dagger);
		stats.AddWeaponModifiers(sword, sword.StatModifiers);
		stats.AddWeaponModifiers(dagger, dagger.StatModifiers);
		float before = stats.ResolveAttack(sword, dagger).MaxDamage;
		stats.AddModifiers(new object(), [new StatModifier { Stat = StatType.MaxDamage, Op = ModifierOp.Percent, Value = 0.25f }]);
		AssertFloat(stats.ResolveAttack(sword, dagger).MaxDamage).IsEqualApprox(before * 1.25f, 0.001f);
	}

	[TestCase]
	public void CharacterWideDamageModifiersApplyToEveryAttack()
	{
		var stats = new PlayerStats();
		var sword = Create(Sword);
		float unarmedMax = stats.MaxDamage;

		stats.AddWeaponModifiers(sword, sword.StatModifiers);
		stats.AddModifiers(new object(), [
			new StatModifier { Stat = StatType.MaxDamage, Value = 2 },
			new StatModifier { Stat = StatType.MaxDamage, Op = ModifierOp.Percent, Value = 0.5f },
		]);

		AssertFloat(stats.MaxDamage).IsEqual((unarmedMax + 2) * 1.5f);
		AssertFloat(stats.ResolveAttack(sword).MaxDamage).IsEqual((sword.ScaledDamageMax + 2) * 1.5f);
	}

	[TestCase]
	public void WeaponAttackAffixesStayLocalWhileItsAttributesApplyCharacterWide()
	{
		var stats = new PlayerStats();
		var sword = Create(Sword);
		var dagger = Create(Dagger);
		float strength = stats.Strength;

		stats.AddWeaponModifiers(dagger, dagger.StatModifiers);
		stats.AddWeaponModifiers(sword, [
			.. sword.StatModifiers,
			new StatModifier { Stat = StatType.Strength, Value = 3 },
			new StatModifier { Stat = StatType.MaxDamage, Op = ModifierOp.Percent, Value = -0.5f },
			new StatModifier { Stat = StatType.CritChance, Value = 0.1f },
		]);

		AssertFloat(stats.Strength).IsEqual(strength + 3);
		AssertFloat(stats.ResolveAttack(sword).MaxDamage).IsEqual(sword.ScaledDamageMax * 0.5f);
		AssertFloat(stats.ResolveAttack(sword).CritChance).IsEqualApprox(stats.CritChance + 0.1f, 0.0001f);
		AssertFloat(stats.ResolveAttack(dagger).MaxDamage).IsEqual(dagger.ScaledDamageMax);
		AssertFloat(stats.ResolveAttack(dagger).CritChance).IsEqual(stats.CritChance);
	}

	[TestCase]
	public void APercentDamageBonusRaisesTheWeaponsBaseOnly()
	{
		var stats = new PlayerStats();
		var sword = Create(Sword);
		sword.Affixes = [new RolledAffix { Modifiers = [new StatModifier { Stat = StatType.MaxDamage, Value = 4 }] },
			new RolledAffix { Modifiers = [new StatModifier { Stat = StatType.MaxDamage, Op = ModifierOp.Percent, Value = 0.5f }] }];

		stats.AddWeaponModifiers(sword, sword.StatModifiers);

		AssertFloat(stats.ResolveAttack(sword).MaxDamage).IsEqualApprox(sword.ScaledDamageMax * 1.5f + 4, 0.001f);
	}

	[TestCase]
	public void RemovingAWeaponRemovesItsAttackStats()
	{
		var stats = new PlayerStats();
		var sword = Create(Sword);
		stats.AddWeaponModifiers(sword, sword.StatModifiers);

		stats.RemoveModifiersFrom(sword);

		AssertFloat(stats.ResolveAttack(sword).MaxDamage).IsEqual(0f);
	}

	[TestCase]
	public async Task EquippingAWeaponKeepsItsDamageOutOfTheCharacterStats()
	{
		var player = TestFactories.AddToSceneTree(TestFactories.Load<PackedScene>("res://scenes/player/player.tscn").Instantiate<Player>());
		await player.ToSignal(player.GetTree(), SceneTree.SignalName.PhysicsFrame);
		InventoryItemSlot worn = player.Inventory.EquippedItems[EquipmentSlot.WeaponHand];
		if (worn != null)
		{
			AssertBool(player.InventoryController.TryUnequip(worn).Success).IsTrue();
		}
		AttackStats unarmed = player.Stats.ResolveAttack(null);
		var dagger = Create(Dagger);
		AssertBool(player.Inventory.TryAdd(dagger).Success).IsTrue();

		AssertBool(player.InventoryController.TryEquip(player.Inventory.Items.Last()).Success).IsTrue();

		AssertBool(player.Stats.ResolveAttack(null) == unarmed).IsTrue();
		// The dagger replaces the bare hands; the hero's Strength scales it.
		AssertFloat(player.Stats.ResolveAttack(dagger).MaxDamage).IsEqualApprox(dagger.ScaledDamageMax * player.Stats.DamageMultiplier(dagger), 0.0001f);
	}

	/// <summary>Each hand contributes its own bonus at the same point in its damage range, including on a heavy crit.</summary>
	[TestCase]
	public void PairedElementsShareTheRollAndRespectOffhandScale()
	{
		var stats = new PlayerStats();
		var sword = Create(Sword);
		var dagger = Create(Dagger);
		sword.DamageMin = 10;
		sword.DamageMax = 20;
		sword.InnateElement = DamageElement.Fire;
		sword.BaseElementalDamage = .2f;
		dagger.DamageMin = dagger.DamageMax = 8;
		dagger.OffhandDamageScale = .5f;
		dagger.Affixes = [new RolledAffix { Modifiers = [new StatModifier { Stat = StatType.WaterDamage, Value = .25f }] }];
		stats.AddWeaponModifiers(sword, sword.StatModifiers);
		stats.AddWeaponModifiers(dagger, dagger.StatModifiers);
		var paired = stats.ResolveAttack(sword, dagger).Scaled(2) with { CritChance = 1 };
		using var random = new RandomNumberGenerator { Seed = 52 };
		var (amount, critical) = paired.Roll(random, out var bonuses);
		AssertBool(critical).IsTrue();
		AssertThat(bonuses.Main.Element).IsEqual(DamageElement.Fire);
		AssertThat(bonuses.Offhand.Element).IsEqual(DamageElement.Water);
		AssertFloat(amount * bonuses.Offhand.Fraction).IsEqualApprox(4, .001);
		AssertFloat(amount * bonuses.Main.Fraction).IsEqualApprox((amount - 16) * .2f, .001);
		AssertFloat(stats.ResolveAttack(sword).Bonuses.Total).IsEqualApprox(.2f, .001);
		AssertFloat(stats.ResolveAttack(null).Bonuses.Total).IsEqual(0);
	}

}