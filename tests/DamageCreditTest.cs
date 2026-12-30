namespace RogueGauntlet.Tests;

using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Every loss of health names who caused it and with what (<see cref="DamageCredit"/>), also once the attacker is gone,
/// the weapon is put away or the run was saved and loaded.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class DamageCreditTest
{
	private const string Snake = "res://scenes/enemies/snake/snake.tscn";
	private const string AcidBlob = "res://scenes/enemies/slime/acid_blob.tscn";
	private const string Longsword = "res://scenes/items/weapons/longsword.tres";
	private const string Bow = "res://scenes/items/weapons/crossbow.tres";
	private const string PoisonPotion = "res://scenes/items/potions/potion_poison_small.tres";
	private const string DartPlate = "res://scenes/props/traps/triggered/dart_plate.tres";
	private const string SpikePlate = "res://scenes/props/traps/pressure_plate_spikes.tscn";
	private const string Volatility = "res://scenes/items/curse_profiles/volatility.tres";

	/// <summary>Records every contact that takes health from <paramref name="target"/>.</summary>
	private static List<CombatContactFeedback> RecordLosses(HurtBoxComponent target)
	{
		var losses = new List<CombatContactFeedback>();
		target.ContactResolved += (in CombatContactFeedback contact) => { if (contact.HealthLost > 0) losses.Add(contact); };
		return losses;
	}

	private static void MakeSturdy(Player hero) => hero.HealthComponent.SetHealth(5000, 5000);

	private static bool IsTick(CombatContactFeedback loss) => loss.Context.DeliveryKind == DamageDeliveryKind.Status;

	[TestCase]
	public async Task VenomNamesItsMonsterAfterTheMonsterIsGoneAndAfterALoad()
	{
		var (runner, harness, snake) = await TestFactories.StageHarnessMonster(Snake, 1.5f);
		using var scope = runner;
		var hero = harness.Player;
		MakeSturdy(hero);
		var losses = RecordLosses(hero.HurtBoxComponent);
		await TestFactories.AwaitPhysicsUntil(runner, () => hero.BuffController.ActiveBuffs.Any(buff => buff.Effect is HealthOverTime), 30);
		var expected = new DamageCredit(DamageCause.Monster, "snake");
		AssertObject(losses.First(loss => !IsTick(loss)).Context.Credit).IsEqual(expected);

		snake.Free();
		losses.Clear();
		await TestFactories.AwaitPhysicsUntil(runner, () => losses.Count > 0, 3);
		AssertObject(losses[0].Context.Credit).IsEqual(expected);

		var game = new SaveGame { Player = PlayerSaveCodec.Capture(hero, false) };
		string json = JsonSerializer.Serialize(game, SaveJsonContext.Default.SaveGame);
		hero.BuffController.ClearBuffs();
		PlayerSaveCodec.Apply(hero, JsonSerializer.Deserialize(json, SaveJsonContext.Default.SaveGame).Player);
		losses.Clear();
		await TestFactories.AwaitPhysicsUntil(runner, () => losses.Count > 0, 3);
		AssertObject(losses[0].Context.Credit).IsEqual(expected);
	}

	[TestCase]
	public async Task APoisonPoolNamesTheBlobThatSpatItAfterTheBlobIsGone()
	{
		var (runner, harness, blob) = await TestFactories.StageHarnessMonster(AcidBlob, 7);
		using var scope = runner;
		var hero = harness.Player;
		MakeSturdy(hero);
		await TestFactories.AwaitPhysicsUntil(runner, () => hero.BuffController.ActiveBuffs.Any(buff => buff.Source is LingeringAreaField), 8);
		blob.Free();
		var losses = RecordLosses(hero.HurtBoxComponent);
		await TestFactories.AwaitPhysicsUntil(runner, () => losses.Count > 0, 3);
		AssertObject(losses[0].Context.Credit).IsEqual(new DamageCredit(DamageCause.Monster, "acid_blob"));
	}

	[TestCase]
	public async Task APotionNamesItself()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var hero = harness.Player;
		var losses = RecordLosses(hero.HurtBoxComponent);
		var potion = (ConsumableItem)ItemFactory.Create(TestFactories.Load<Item>(PoisonPotion));
		potion.PerformAction(hero);
		await TestFactories.AwaitPhysicsUntil(runner, () => losses.Count > 0, 6);
		var credit = losses[0].Context.Credit;
		AssertObject(credit.Cause).IsEqual(DamageCause.Item);
		AssertString(credit.SourceId).IsEqual(PoisonPotion);
	}

	/// <summary>Spikes hurt as a child of their plate's scene and darts as projectiles; both name the trap's scene.</summary>
	[TestCase]
	public async Task TrapsNameTheirScenes()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var hero = harness.Player;
		MakeSturdy(hero);
		var losses = RecordLosses(hero.HurtBoxComponent);
		var (plate, launcher) = TrapStaging.PlateTrap(harness, TestFactories.Load<TriggeredTrapProfile>(DartPlate));
		await runner.AwaitIdleFrame();
		TestFactories.PlaceAt(hero, plate.GlobalPosition);
		await TestFactories.AwaitPhysicsUntil(runner, () => losses.Count > 0, 2);
		AssertObject(losses[0].Context.Credit).IsEqual(new DamageCredit(DamageCause.Trap, launcher.SceneFilePath));

		losses.Clear();
		var spikes = TestFactories.Load<PackedScene>(SpikePlate).Instantiate<PressurePlate>();
		spikes.Position = new Vector3(0, 0, 8);
		harness.Arena.AddWorldNode(spikes, spikes.Position);
		TestFactories.PlaceAt(hero, spikes.GlobalPosition);
		await TestFactories.AwaitPhysicsUntil(runner, () => losses.Count > 0, 2);
		AssertObject(losses[0].Context.Credit).IsEqual(new DamageCredit(DamageCause.Trap, SpikePlate));
	}

	/// <summary>
	/// A swing names the very sword, the death it causes knows it before the contact is published, and the loss leaves the
	/// overkill out that the damage includes.
	/// </summary>
	[TestCase]
	public async Task ALethalSwingNamesTheSwordAndTakesOnlyTheHealthLeft()
	{
		var (runner, harness, rat) = await TestFactories.StageHarnessMonster(TestFactories.RatScene, 1.3f, ai: false);
		using var scope = runner;
		var hero = harness.Player;
		TestFactories.Equip(hero, TestFactories.Load<Item>(Longsword), EquipmentSlot.WeaponHand);
		var sword = hero.Inventory.EquippedWeapon;
		rat.HealthComponent.CurrentHealth = 1;
		var losses = RecordLosses(rat.HurtBoxComponent);
		DamageCredit atDeath = default;
		rat.HealthComponent.Died += () => atDeath = rat.HealthComponent.LethalHit.Credit;

		hero.MovementComponent.SnapLookAtDirection(rat.GlobalPosition - hero.GlobalPosition);
		hero.MeleeAttack();
		await TestFactories.AwaitPhysicsUntil(runner, () => losses.Count > 0, 3);
		var expected = new DamageCredit(DamageCause.Hero, DamageCredit.HeroId, Longsword, sword.InstanceId);
		AssertObject(losses[0].Context.Credit).IsEqual(expected);
		AssertObject(atDeath).IsEqual(expected);
		AssertFloat(losses[0].HealthLost).IsEqualApprox(1, .001f);
		AssertFloat(losses[0].Damage).IsGreater(1);
	}

	[TestCase]
	public async Task ABoltInFlightNamesTheCrossbowPutAwaySince()
	{
		var (runner, harness, target) = await TestFactories.StageHarnessMonster(TestFactories.WarriorScene, 9, ai: false);
		using var scope = runner;
		var hero = harness.Player;
		TestFactories.Equip(hero, TestFactories.Load<Item>(Bow), EquipmentSlot.WeaponHand);
		string instance = hero.Inventory.EquippedWeapon.InstanceId;
		var losses = RecordLosses(target.HurtBoxComponent);
		hero.MovementComponent.SnapLookAtDirection(target.GlobalPosition - hero.GlobalPosition);
		hero.RangedAttack();
		await TestFactories.AwaitPhysicsUntil(runner, () => hero.GetTree().GetNodesInGroup("projectile").OfType<Projectile>()
			.Any(shot => shot.Attacker == hero && shot.IsPhysicsProcessing()), 3);
		TestFactories.Equip(hero, TestFactories.Load<Item>(Longsword), EquipmentSlot.WeaponHand);
		await TestFactories.AwaitPhysicsUntil(runner, () => losses.Count > 0, 3);
		AssertObject(losses[0].Context.Credit).IsEqual(new DamageCredit(DamageCause.Hero, DamageCredit.HeroId, Bow, instance));
	}

	/// <summary>Whatever delivers it, area, projectiles or strikes, a spell's hits and burns name the spell.</summary>
	[TestCase]
	public async Task EverySpellOfTheHeroNamesItself()
	{
		var (runner, harness, target) = await TestFactories.StageHarnessMonster(TestFactories.WardenScene, 3, ai: false);
		using var scope = runner;
		var hero = harness.Player;
		var tool = TestFactories.Tool<SpellCastTool>(harness.Arena);
		target.HealthComponent.SetHealth(100000, 100000);
		var losses = RecordLosses(target.HurtBoxComponent);
		var spells = tool.Spells.ToDictionary(spell => spell.ResourcePath);
		var named = new HashSet<string>();
		foreach (var spell in spells.Values)
		{
			TestFactories.PlaceAt(target, hero.GlobalPosition + Vector3.Forward * 3);
			hero.MovementComponent.SnapLookAtDirection(Vector3.Forward);
			AssertBool(tool.Cast(spell, 1)).OverrideFailureMessage($"{spell.DisplayName} could not be cast").IsTrue();
			await TestFactories.AwaitPhysicsSeconds(runner, 3);
			foreach (var loss in losses)
			{
				var credit = loss.Context.Credit;
				AssertBool(credit.Cause == DamageCause.Hero && spells.ContainsKey(credit.MeansId))
					.OverrideFailureMessage($"A hit after {spell.DisplayName} is credited to {credit}").IsTrue();
				named.Add(credit.MeansId);
			}
			losses.Clear();
		}
		AssertInt(named.Count).IsEqual(spells.Count);
	}

	/// <summary>A monster's beam, drain and burst name the monster and its spell.</summary>
	[TestCase]
	public async Task MonsterSpellsNameTheMonsterAndTheSpell()
	{
		var (runner, harness, warrior) = await TestFactories.StageHarnessMonster(TestFactories.WarriorScene, 2, ai: false);
		using var scope = runner;
		var hero = harness.Player;
		MakeSturdy(hero);
		var losses = RecordLosses(hero.HurtBoxComponent);
		foreach (string path in new[] { "res://scenes/enemies/eye/vigil_eye_beam_spell.tres",
			"res://scenes/enemies/vampire_overlord/vampire_life_drain_spell.tres", "res://scenes/enemies/slime/acid_spatter_spell.tres" })
		{
			hero.BuffController.ClearBuffs();
			losses.Clear();
			var spell = TestFactories.Load<SpellDefinition>(path);
			var cast = new SpellCastContext(warrior, hero, SpellTargetIntent.Hostile, new SpellPower(1, TestFactories.SpellHit, ApplyDamageScale: false));
			AssertBool(warrior.SpellCaster.CastImmediate(spell, null, in cast)).OverrideFailureMessage($"{path} could not be cast").IsTrue();
			await TestFactories.AwaitPhysicsUntil(runner, () => losses.Count > 0, 3);
			AssertObject(losses[0].Context.Credit).IsEqual(new DamageCredit(DamageCause.Monster, warrior.Definition.Id, path));
			warrior.SpellCaster.CancelInnate();
		}
	}

	/// <summary>The blast is the curse's, on the hero and on the monsters it catches, even once the weapon is cleansed.</summary>
	[TestCase]
	public async Task AVolatilityBlastNamesTheCurseAndItsWeapon()
	{
		var (runner, harness, rat) = await TestFactories.StageHarnessMonster(TestFactories.WarriorScene, 1.2f, ai: false);
		using var scope = runner;
		var hero = harness.Player;
		TestFactories.Equip(hero, TestFactories.Load<Item>(Longsword), EquipmentSlot.WeaponHand);
		var sword = hero.Inventory.EquippedWeapon;
		sword.Curse = TestFactories.Load<CurseProfile>(Volatility);
		var onHero = RecordLosses(hero.HurtBoxComponent);
		var onMonster = RecordLosses(rat.HurtBoxComponent);
		hero.Curses.ArmBlast(hero.GlobalPosition, sword, 5);
		sword.Curse = null;
		await TestFactories.AwaitPhysicsUntil(runner, () => onHero.Count > 0 && onMonster.Count > 0, 4);
		var expected = new DamageCredit(DamageCause.Curse, "volatility", Longsword, sword.InstanceId);
		AssertObject(onHero[0].Context.Credit).IsEqual(expected);
		AssertObject(onMonster[0].Context.Credit).IsEqual(expected);
	}
}