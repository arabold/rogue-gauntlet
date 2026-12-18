namespace RogueGauntlet.Tests;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Gear the hero cannot handle works worse instead of being locked: an unmet weapon swings 1.25 times as long and hits
/// 20% softer, an unmet wand's spells cost 20% more, and unmet armor pieces each slow the hero by 20% until gear's
/// slowdown roots it. Requirements are checked without the item's own bonuses. Needs the Godot runtime for the item and
/// stat Resources and the combat harness.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class EquipmentRequirementTest
{
	private const string Longsword = "res://scenes/items/weapons/longsword.tres";
	private const string Wand = "res://scenes/items/weapons/wand.tres";
	private const string FireNova = "res://scenes/magic/spells/fire_nova.tres";
	private const string HeavyBody = "res://scenes/items/armor/body/knight_armor.tres";
	private const string HeavyHelmet = "res://scenes/items/armor/helmet/ironward_cathedral_helm.tres";
	private const string TowerShield = "res://scenes/items/armor/shield/shield_iron_tower.tres";

	private static T Create<T>(string path) where T : Item => (T)ItemFactory.Create(TestFactories.Load<Item>(path));

	[TestCase]
	public void AnotherItemsBonusLiftsThePenaltyButTheItemsOwnDoesNot()
	{
		var stats = new PlayerStats { BaseStrength = 10 };
		var sword = Create<Weapon>(Longsword);
		sword.RequiredStrength = 14;
		var ownStrength = new StatModifier { Stat = StatType.Strength, Op = ModifierOp.Flat, Value = 5 };
		stats.AddWeaponModifiers(sword, [.. sword.StatModifiers, ownStrength]);
		float full = sword.ScaledDamageMax;

		// Its own +5 shows on the hero, yet the sword cannot carry itself.
		AssertFloat(stats.Strength).IsEqual(15);
		AssertBool(stats.MeetsRequirements(sword)).IsFalse();
		AssertFloat(stats.ResolveAttack(sword).MaxDamage).IsEqualApprox(full * 0.8f, 0.001f);
		AssertArray(stats.Shortfalls(sword)).IsEqual(new[] { new RequirementShortfall(StatType.Strength, 14, 10) });

		var ring = new object();
		stats.AddModifiers(ring, [new StatModifier { Stat = StatType.Strength, Op = ModifierOp.Flat, Value = 4 }]);
		AssertBool(stats.MeetsRequirements(sword)).IsTrue();
		AssertFloat(stats.ResolveAttack(sword).MaxDamage).IsEqualApprox(full, 0.001f);
	}

	[TestCase]
	public async Task AnUnmetWeaponSwingsSlowerAndHitsSofter()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var player = (await TestFactories.SettleCombatHarness(runner)).Player;
		var sword = Create<Weapon>(Longsword);
		Equip(player, sword, EquipmentSlot.WeaponHand);

		sword.RequiredStrength = 0;
		AssertBool(player.AttackController.TryPrepareWeaponAttack(sword, out var met)).IsTrue();
		AttackStats metHit = player.Stats.ResolveAttack(sword);
		sword.RequiredStrength = player.Stats.AttributePoints(StatType.Strength) + 1;
		AssertBool(player.AttackController.TryPrepareWeaponAttack(sword, out var unmet)).IsTrue();
		AttackStats unmetHit = player.Stats.ResolveAttack(sword);

		AssertFloat((float)(unmet.Duration / met.Duration)).IsEqualApprox(1.25f, 0.001f);
		AssertFloat(unmetHit.MinDamage / metHit.MinDamage).IsEqualApprox(0.8f, 0.001f);
		AssertFloat(unmetHit.MaxDamage / metHit.MaxDamage).IsEqualApprox(0.8f, 0.001f);
	}

	[TestCase]
	public async Task UnmetArmorPiecesAddUpUntilTheHeroCannotWalkOrDodgeButStillAttacks()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var player = (await TestFactories.SettleCombatHarness(runner)).Player;
		player.InputController.SetPhysicsProcess(false);
		var body = Create<Armor>(HeavyBody);
		var helmet = Create<Armor>(HeavyHelmet);
		var shield = Create<Armor>(TowerShield);
		// Each piece asks a little more Strength than the last, so lowering it uncovers them one by one.
		int strength = player.Stats.AttributePoints(StatType.Strength);
		foreach (var (piece, extra) in new[] { (body, 0), (helmet, 5), (shield, 10) })
		{
			piece.RequiredStrength = strength + extra;
			piece.RequiredDexterity = 0;
			piece.RequiredIntelligence = 0;
		}
		Equip(player, body, EquipmentSlot.Chest);
		Equip(player, helmet, EquipmentSlot.Head);
		Equip(player, shield, EquipmentSlot.ShieldHand);
		player.Stats.RaiseAttribute(StatType.Strength, 10);
		float weight = (1 - body.SpeedModifier) + (1 - shield.SpeedModifier);
		float baseSpeed = player.Stats.BaseSpeed;
		var speeds = new List<float> { player.MovementComponent.Speed };

		for (int unmet = 1; unmet <= 3; unmet++)
		{
			player.Stats.RaiseAttribute(StatType.Strength, -5);
			speeds.Add(player.MovementComponent.Speed);
		}

		for (int unmet = 0; unmet <= 2; unmet++)
			AssertFloat(speeds[unmet]).IsEqualApprox(baseSpeed * (1 - weight - 0.2f * unmet), 0.001f);
		AssertBool(player.MovementComponent.IsRooted).IsTrue();
		AssertInt((int)player.DodgeComponent.TryDodge(Vector3.Right)).IsEqual((int)DefenseRequestResult.Disabled);
		AssertBool(player.ActionManager.TryPerformPrimary()).IsTrue();

		player.Stats.RaiseAttribute(StatType.Strength, 15);
		AssertBool(player.MovementComponent.IsRooted).IsFalse();
	}

	[TestCase]
	public async Task AnUnmetFocusMakesItsSpellsCostMore()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var player = (await TestFactories.SettleCombatHarness(runner)).Player;
		player.InputController.SetPhysicsProcess(false);
		player.Stats.ManaRegenRate = 0;
		var wand = Create<MagicStaff>(Wand);
		wand.Crystal = SpellCrystal.Carrying(wand.Crystals, FireNova);
		wand.RequiredIntelligence = player.Stats.AttributePoints(StatType.Intelligence) + 1;
		Equip(player, wand, EquipmentSlot.WeaponHand);
		float cost = wand.BoundSpell.ManaCost(wand.SpellLevel);
		float full = player.ManaComponent.MaxMana;
		player.ManaComponent.CurrentMana = full;

		AssertBool(player.ActionManager.TryPerformSecondary()).IsTrue();

		AssertFloat(player.ManaComponent.CurrentMana).IsEqualApprox(full - cost * 1.2f, 0.001f);
	}

	[TestCase]
	public async Task TheLogWarnsOfGearTooHeavyAfterItsEquipLineAndWhenTheHeroGrowsIntoIt()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var player = (await TestFactories.SettleCombatHarness(runner)).Player;
		var sink = new LogSink();
		GameLog.AddSink(sink);
		try
		{
			var sword = Create<Weapon>(Longsword);
			int strength = player.Stats.AttributePoints(StatType.Strength);
			sword.RequiredStrength = strength + 2;
			Equip(player, sword, EquipmentSlot.WeaponHand);
			await TestFactories.AwaitPhysicsFrames(runner, 2);
			player.Stats.RaiseAttribute(StatType.Strength, 2);
			await TestFactories.AwaitPhysicsFrames(runner, 2);

			string name = ItemIdentity.ResolveDisplayName(sword);
			// From the sword's equip line on, as equipping it first unequips the hero's starting weapon.
			var lines = sink.Messages.Where(message => message.Contains(name)).SkipWhile(message => !message.StartsWith("Wielded")).ToList();
			AssertArray(lines).IsEqual(new[]
			{
				$"Wielded [b]{name}[/b]",
				$"[b]{name}[/b] is too heavy for you: it needs {strength + 2} Strength",
				$"You can handle [b]{name}[/b] now",
			});
		}
		finally
		{
			GameLog.RemoveSink(sink);
		}
	}

	[TestCase]
	public void AttributeReadoutMatchesEquipmentRequirementRounding()
	{
		var readout = TestFactories.AddToSceneTree(
			TestFactories.Load<PackedScene>("res://scenes/ui/menu/attribute_readout.tscn").Instantiate<AttributeReadout>());
		var stats = new PlayerStats { BaseDexterity = 20.6f };
		var dagger = Create<Weapon>("res://scenes/items/weapons/dagger.tres");

		readout.Display(stats.BaseDexterity, stats.Dexterity);
		AssertString(readout.ValueLabel.Text).IsEqual("20");
		AssertInt(stats.AttributePoints(StatType.Dexterity)).IsEqual(20);
		dagger.RequiredDexterity = 20;
		AssertBool(stats.MeetsRequirements(dagger)).IsTrue();
		dagger.RequiredDexterity = 21;
		AssertBool(stats.MeetsRequirements(dagger)).IsFalse();

		// Accumulated fractional growth just shy of 21 counts and displays as 21.
		stats.BaseDexterity = 21f - 1e-5f;
		readout.Display(stats.BaseDexterity, stats.Dexterity);
		AssertString(readout.ValueLabel.Text).IsEqual("21");
		AssertInt(stats.AttributePoints(StatType.Dexterity)).IsEqual(21);
		AssertBool(stats.MeetsRequirements(dagger)).IsTrue();

		// A +1 ring lifts 20.6 to 21.6: UI shows 21 (+1) and the 21 DEX requirement is met.
		stats.BaseDexterity = 20.6f;
		stats.AddModifiers(new object(), [new StatModifier { Stat = StatType.Dexterity, Op = ModifierOp.Flat, Value = 1 }]);
		readout.Display(stats.BaseDexterity, stats.Dexterity);
		AssertString(readout.ValueLabel.Text).IsEqual("21");
		AssertString(readout.BonusLabel.Text).IsEqual("(+1)");
		AssertBool(stats.MeetsRequirements(dagger)).IsTrue();
	}

	private static void Equip(Player player, EquipableItem item, EquipmentSlot slot)
	{
		AssertBool(player.Inventory.TryAdd(item).Success).IsTrue();
		AssertBool(player.Inventory.Equip(player.Inventory.Items.First(entry => ReferenceEquals(entry.Item, item)), slot).Success).IsTrue();
	}

	private sealed class LogSink : ILogSink
	{
		public readonly List<string> Messages = [];
		public void Log(in LogEntry entry) => Messages.Add(entry.Message);
	}
}