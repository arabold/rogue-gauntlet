namespace RogueGauntlet.Tests;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Spell wands through the real player: the secondary action casts the wand's bound spell at its tier for mana, once per
/// press; missiles that damage refill the mana; an unaffordable cast is rejected without spending or firing missiles;
/// interrupting the wind-up keeps the mana spent; and removing the wand ends its spell. Also the spell roll, item names,
/// tooltips, saves and crystal swaps.
/// </summary>
[TestSuite, RequireGodotRuntime]
public partial class SpellWandTest
{
	private const string WandPath = "res://scenes/items/weapons/wand.tres";
	private const string FireNovaPath = "res://scenes/magic/spells/fire_nova.tres";
	private const string MeteorPath = "res://scenes/magic/spells/meteor.tres";
	private const string EmberWardPath = "res://scenes/magic/spells/ember_ward.tres";
	private const string FireballPath = "res://scenes/magic/spells/fireball.tres";
	private const string RuneStaffPath = "res://scenes/items/weapons/staff_rune.tres";
	private const string IceLanceCrystalPath = "res://scenes/items/crystals/crystal_ice_lance.tres";

	[TestCase]
	public async Task SecondaryCastsTheBoundSpellOnceForItsManaCostAndNothingWhenUnaffordable()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var (harness, wand) = await EquipWand(runner, FireNovaPath);
		var target = await SpawnTarget(runner, new Vector3(2, 0, 0));
		var mana = harness.Player.ManaComponent;
		float cost = wand.BoundSpell.ManaCost(wand.SpellLevel);
		float shortfall = 0;
		mana.ManaShortfall += refused => shortfall = refused;

		// Short of the cost: rejected without spending, and no missiles instead; the HUD's cue hears why.
		mana.CurrentMana = cost - 1;
		AssertBool(harness.Player.ActionManager.TryPerformSecondary()).IsFalse();
		AssertBool(harness.Player.AttackController.IsAttacking).IsFalse();
		AssertFloat(mana.CurrentMana).IsEqual(cost - 1);
		AssertFloat(shortfall).IsEqual(cost);

		mana.CurrentMana = 50;
		AssertBool(harness.Player.ActionManager.TryPerformSecondary()).IsTrue();
		AssertFloat(mana.CurrentMana).IsEqual(50 - cost);
		AssertBool(harness.Player.ActionManager.TryPerformSecondary()).IsFalse();
		await TestFactories.AwaitPhysicsUntil(runner, () => !harness.Player.AttackController.IsAttacking);
		await TestFactories.AwaitPhysicsUntil(runner, () => target.HealthComponent.CurrentHealth < 50);

		AssertString(harness.Player.AttackController.LastResult).IsEqual("Cast");
		AssertFloat(mana.CurrentMana).IsEqual(50 - cost);
	}

	[TestCase]
	public async Task MissilesThatDamageRestoreManaAndMissesRestoreNone()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var (harness, wand) = await EquipWand(runner, FireballPath);
		TestFactories.MovePracticeTargetAway(harness);
		var player = harness.Player;
		var mana = player.ManaComponent;
		mana.CurrentMana = 0;

		// The old post-cast cooldown now lives in the animation. The next shot is ready at recovery.
		AssertBool(player.ActionManager.TryPerformPrimary()).IsTrue();
		AssertFloat((float)player.AttackController.PerformDuration).IsEqualApprox(wand.PerformDuration, 0.001f);
		await TestFactories.AwaitPhysicsUntil(runner, () => !player.ActionManager.PrimaryAttackSlot.IsPerformingAction);
		AssertBool(player.ActionManager.PrimaryAttackSlot.IsOnCooldown).IsFalse();

		// A volley at nothing flies out and restores nothing.
		AssertBool(player.ActionManager.TryPerformPrimary()).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => !player.AttackController.IsAttacking);
		await TestFactories.AwaitPhysicsSeconds(runner, 2);
		AssertFloat(mana.CurrentMana).IsEqual(0);

		// A volley that damages a monster refills the pool its spell spends.
		var target = await SpawnTarget(runner, player.MovementComponent.LookAtDirection * 3);
		AssertBool(player.ActionManager.TryPerformPrimary()).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => target.HealthComponent.CurrentHealth < 50);
		AssertFloat(mana.CurrentMana).IsGreater(0);
	}

	[TestCase]
	public async Task RemovingTheWandDuringTheWindUpCancelsTheCastAndKeepsTheManaSpent()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var (harness, wand) = await EquipWand(runner, FireNovaPath);
		var target = await SpawnTarget(runner, new Vector3(2, 0, 0));
		var mana = harness.Player.ManaComponent;
		mana.CurrentMana = 50;

		AssertBool(harness.Player.ActionManager.TryPerformSecondary()).IsTrue();
		harness.Player.Inventory.Unequip(EquipmentSlot.WeaponHand);
		await TestFactories.AwaitPhysicsSeconds(runner, 1.5f);

		AssertBool(harness.Player.SpellCaster.TryGetSpell(wand, out _)).IsFalse();
		AssertBool(harness.Player.AttackController.IsAttacking).IsFalse();
		AssertFloat(target.HealthComponent.CurrentHealth).IsEqual(50);
		AssertFloat(mana.CurrentMana).IsEqual(50 - wand.BoundSpell.ManaCost(wand.SpellLevel));
	}

	[TestCase]
	public async Task SpellContactsScaleTheCapturedHitAndRollCriticals()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var (harness, wand) = await EquipWand(runner, FireNovaPath);
		var target = await SpawnTarget(runner, new Vector3(2, 0, 0));
		AssertBool(harness.Player.SpellCaster.TryGetSpell(wand, out var combatSpell)).IsTrue();
		var spell = (AreaDamageSpell)combatSpell;
		var certainCritical = new AttackStats(8, 8, 1);

		AssertBool(spell.Cast(TestFactories.CastContext(harness.Player, new SpellPower(1, certainCritical)), new RandomNumberGenerator { Seed = 3 })).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => target.HealthComponent.CurrentHealth < 50);

		float scale = spell.Definition.DamageScaleByLevel[0];
		AssertFloat(target.HealthComponent.CurrentHealth).IsEqual(50 - 8 * scale * AttackStats.CriticalMultiplier);
	}

	[TestCase]
	public void DropsRollTheirSpellFromTheCrystalsOfTheirFloorAndShowItInTheName()
	{
		var definition = TestFactories.Load<MagicStaff>(WandPath);
		var policy = TestFactories.Load<ItemCreationPolicy>("res://scenes/items/dungeon_item_policy.tres");
		HashSet<SpellDefinition> Roll(FloorPlace place)
		{
			var rolled = new HashSet<SpellDefinition>();
			for (ulong seed = 1; seed <= 30; seed++)
			{
				var wand = (MagicStaff)ItemFactory.Create(definition, policy, place, new RandomNumberGenerator { Seed = seed });
				rolled.Add(wand.BoundSpell);
				// The same seed always rolls the same spell.
				if (seed <= 3) AssertObject(((MagicStaff)ItemFactory.Create(definition, policy, place, new RandomNumberGenerator { Seed = seed })).BoundSpell).IsSame(wand.BoundSpell);
			}
			return rolled;
		}

		// A wand holds a crystal that drops where it is found: stronger spells only deeper.
		var shallow = TestFactories.Place(2);
		var dropping = definition.Crystals.Candidates(shallow).Select(candidate => ((SpellCrystal)candidate.Entry.Item).Spell).ToHashSet();
		var rolledShallow = Roll(shallow);
		AssertBool(rolledShallow.IsSubsetOf(dropping)).IsTrue();
		AssertInt(rolledShallow.Count).IsGreater(dropping.Count / 2);
		AssertBool(Roll(TestFactories.Place(13)).Except(dropping).Any()).IsTrue();

		var fixedWand = (MagicStaff)ItemFactory.Create(definition);
		AssertString(fixedWand.BoundSpell.ResourcePath).IsEqual("res://scenes/magic/spells/fireball.tres");
		AssertString(ItemIdentity.ComposeDisplayName(fixedWand, null)).IsEqual("Wand of Fireball");
		fixedWand.Quality = ItemQuality.Magic;
		fixedWand.AttributesKnown = false;
		AssertString(ItemIdentity.ComposeDisplayName(fixedWand, null)).IsEqual("Magic Wand of Fireball");
	}

	[TestCase]
	public async Task TooltipsQuoteTheSpellDamageTheWeaponDealsOnceWielded()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var (harness, wand) = await EquipWand(runner, FireballPath);
		var player = harness.Player;
		var fireballDef = TestFactories.Load<TargetedSpellDefinition>("res://scenes/magic/fire/fireball_combat.tres");
		AssertArray(TooltipLines(wand, player))
			.Contains("Fireball (Level 1)", $"{wand.BoundSpell.ManaCost(1):0} mana per cast", SpellLevels.Damage(player.Stats.ResolveAttack(wand).Scaled(fireballDef.DamageScaleByLevel[0])) + " per hit");

		// A staff in the backpack quotes the damage it deals once it replaces the wand, its spell once known.
		var staff = (MagicStaff)ItemFactory.Create(TestFactories.Load<Item>(RuneStaffPath));
		AssertBool(player.Inventory.TryAdd(staff).Success).IsTrue();
		GameSession.Instance.Run.Identification.Identify(staff.Crystal.TypeId);
		var quoted = TooltipLines(staff, player);
		AssertArray(quoted).Contains("Chain Lightning (Level 4)", $"{staff.BoundSpell.ManaCost(4):0} mana per cast");
		player.Inventory.Equip(player.Inventory.Items.First(entry => ReferenceEquals(entry.Item, staff)), EquipmentSlot.WeaponHand);
		AssertBool(player.SpellCaster.IsBoundTo(staff)).IsTrue();
		AssertArray(TooltipLines(staff, player)).IsEqual(quoted);
		var chainDef = TestFactories.Load<TargetedSpellDefinition>("res://scenes/magic/air/chain_lightning_combat.tres");
		AssertArray(quoted).Contains(SpellLevels.Damage(player.Stats.ResolveAttack(staff).Scaled(chainDef.DamageScaleByLevel[3])) + " per hit");

		// No damage without a viewer, or for a weapon whose stats are unidentified.
		var hidden = (MagicStaff)ItemFactory.Create(TestFactories.Load<Item>(RuneStaffPath));
		hidden.AttributesKnown = false;
		AssertBool(TooltipLines(wand, null).Any(line => line.EndsWith(" per hit"))).IsFalse();
		AssertBool(TooltipLines(hidden, player).Any(line => line.EndsWith(" per hit"))).IsFalse();
	}

	[TestCase]
	public async Task AnActiveWardKeepsItsRemainingCapacityThroughASave()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var (harness, _) = await EquipWand(runner, EmberWardPath);
		var player = harness.Player;
		var attacker = await SpawnTarget(runner, new Vector3(2, 0, 0));
		var wand = (MagicStaff)player.Inventory.EquippedWeapon;
		AssertBool(player.SpellCaster.TryGetSpell(wand, out var boundSpell)).IsTrue();
		var ward = (MagicGuardSpell)boundSpell;
		AssertBool(ward.Cast(TestFactories.CastContext(player, TestFactories.SpellPower(1)), new RandomNumberGenerator { Seed = 1 })).IsTrue();
		float full = ward.RemainingCapacity;
		var contact = new DamageContext { OwnerNode = attacker, SourceNode = attacker, Faction = DamageSourceFlags.Enemy,
			Amount = 4, IncomingDirection = Vector3.Left, DeliveryKind = DamageDeliveryKind.DirectMelee };
		player.ResolveDamage(in contact);
		float remaining = ward.RemainingCapacity;
		AssertFloat(remaining).IsGreater(0).IsLess(full);

		var saved = JsonSerializer.Deserialize<PlayerSaveData>(JsonSerializer.Serialize(PlayerSaveCodec.Capture(player, false)));
		PlayerSaveCodec.Apply(player, saved);
		var restoredWand = (MagicStaff)player.Inventory.EquippedWeapon;
		AssertBool(player.SpellCaster.TryGetSpell(restoredWand, out var restoredSpell)).IsTrue();
		AssertFloat(((MagicGuardSpell)restoredSpell).RemainingCapacity).IsEqual(remaining);

		// A ward with no spell weapon to rise on is rejected before the player changes.
		saved.Inventory.EquippedItems.RemoveAll(entry => entry.Slot == nameof(EquipmentSlot.WeaponHand));
		bool rejected = false;
		try { PlayerSaveCodec.Apply(player, saved); } catch (InvalidOperationException) { rejected = true; }
		AssertBool(rejected).IsTrue();
		AssertBool(player.SpellCaster.TryGetSpell(restoredWand, out var afterFailSpell)).IsTrue();
		AssertFloat(((MagicGuardSpell)afterFailSpell).RemainingCapacity).IsEqual(remaining);
	}

	[TestCase]
	public async Task TheHarnessSpellCommandRebindsTheEquippedStaff()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		AssertBool(harness.ExecuteCommand("equip", "res://scenes/items/weapons/staff.tres")).IsTrue();
		var iceLance = TestFactories.Tool<SpellCastTool>(harness.Arena).Spells.Single(spell => spell.DisplayName == "Ice Lance");
		AssertBool(harness.ExecuteCommand("spell", iceLance.ResourcePath)).IsTrue();

		var equipped = (MagicStaff)harness.Player.Inventory.EquippedWeapon;
		AssertString(equipped.BoundSpell.DisplayName).IsEqual("Ice Lance");
		AssertBool(harness.Player.SpellCaster.TryGetSpell(equipped, out var lanceSpell)).IsTrue();
		AssertString(lanceSpell.DisplayName).IsEqual("Ice Lance");
	}

	[TestCase]
	public void SavedWandsRestoreTheirSpellAndRejectAnInvalidOne()
	{
		var wand = Wand(MeteorPath);
		var data = ItemSaveCodec.Capture(wand, 1);

		var restored = (MagicStaff)ItemSaveCodec.Restore(data);
		AssertString(restored.BoundSpell.ResourcePath).IsEqual(MeteorPath);

		data.CrystalPath = "res://scenes/items/crystals/missing.tres";
		bool rejected = false;
		try { ItemSaveCodec.Restore(data); } catch (InvalidOperationException) { rejected = true; }
		AssertBool(rejected).IsTrue();
	}

	[TestCase]
	public async Task EitherHandWandCastsFromOffhandSlotWithL()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var player = harness.Player;
		player.Stats.ManaRegenRate = 0;
		player.ManaComponent.CurrentMana = 50;

		var sword = (Weapon)ItemFactory.Create(TestFactories.Load<Item>("res://scenes/items/weapons/longsword.tres"));
		var wand = Wand(FireNovaPath);
		EquipBoth(player, sword, wand);
		AssertObject(player.Inventory.EquippedWeapon).IsEqual(sword);
		AssertObject(player.Inventory.EquippedOffhandWeapon).IsEqual(wand);

		var target = await SpawnTarget(runner, new Vector3(2, 0, 0));
		float cost = wand.BoundSpell.ManaCost(wand.SpellLevel);

		AssertBool(player.ActionManager.TryPerformOffhand()).IsTrue();
		AssertFloat(player.ManaComponent.CurrentMana).IsEqual(50 - cost);
		await TestFactories.AwaitPhysicsUntil(runner, () => !player.AttackController.IsAttacking);
		await TestFactories.AwaitPhysicsUntil(runner, () => target.HealthComponent.CurrentHealth < 50);

		AssertString(player.AttackController.LastResult).IsEqual("Cast");
	}

	[TestCase]
	public async Task ReleasedCastHandsOverToTheOtherHandsWand()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var player = harness.Player;
		var actions = player.ActionManager;
		player.Stats.ManaRegenRate = 0;
		player.Stats.BaseMaxMana = 200; // both casts, whatever they cost
		player.ManaComponent.CurrentMana = 200;
		var wands = Wands(FireballPath, FireNovaPath);
		EquipBoth(player, wands[0], wands[1]);

		// The off-hand wand (L) casts; the main-hand wand (K) cannot interrupt its wind-up.
		AssertBool(actions.TryPerformOffhand()).IsTrue();
		AssertBool(actions.OffhandActionSlot.IsPerformingAction).IsTrue();
		AssertBool(actions.TryPerformSecondary()).IsFalse();

		// Once L's spell is released, K takes over.
		await TestFactories.AwaitPhysicsUntil(runner, () => player.AttackController.Phase == ActorActionPhase.Recovery);
		AssertBool(actions.TryPerformSecondary()).IsTrue();
		AssertBool(actions.SecondaryTechniqueSlot.IsPerformingAction).IsTrue();
	}

	private static MagicStaff Wand(string spellPath) => Wands(spellPath)[0];

	/// <summary>Fresh tier-1 wands holding the crystals of <paramref name="spellPaths"/>, from one load of the wand.</summary>
	private static MagicStaff[] Wands(params string[] spellPaths)
	{
		var definition = TestFactories.Load<Item>(WandPath);
		return [.. spellPaths.Select(spellPath =>
		{
			var wand = (MagicStaff)ItemFactory.Create(definition);
			wand.Crystal = SpellCrystal.Carrying(wand.Crystals, spellPath);
			return wand;
		})];
	}

	/// <summary>Equips <paramref name="main"/> in the weapon hand and <paramref name="offhand"/> in the shield hand.</summary>
	[TestCase]
	public async Task ACrystalSwapsIntoAWieldedWandAndTheOldCrystalReturnsToThePack()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var (harness, wand) = await EquipWand(runner, FireballPath);
		var player = harness.Player;
		var inventory = player.Inventory;
		InventoryItemSlot wandSlot = inventory.Items.First(entry => ReferenceEquals(entry.Item, wand));
		InventoryItemSlot Pack(Item item)
		{
			AssertBool(inventory.TryAdd(item).Success).IsTrue();
			return inventory.Items.First(entry => ReferenceEquals(entry.Item, item));
		}
		Item iceLance = TestFactories.Load<Item>(IceLanceCrystalPath);
		InventoryItemSlot crystalSlot = Pack(ItemFactory.Create(iceLance));
		int packed = inventory.Items.Count;

		// Fireball's crystal goes back where Ice Lance's lay, and the wand casts Ice Lance from now on.
		AssertBool(player.InventoryController.TryLoad(crystalSlot).Success).IsTrue();
		AssertString(wand.BoundSpell.DisplayName).IsEqual("Ice Lance");
		AssertBool(player.SpellCaster.TryGetSpell(wand, out var spell)).IsTrue();
		AssertString(spell.DisplayName).IsEqual("Ice Lance");
		AssertString(((SpellCrystal)crystalSlot.Item).Spell.DisplayName).IsEqual("Fireball");
		AssertInt(inventory.Items.Count).IsEqual(packed);

		// The same crystal changes nothing, and a cursed wand refuses.
		var sameSpell = Pack(ItemFactory.Create(iceLance));
		AssertBool(player.InventoryController.TryLoad(sameSpell).Success).IsTrue();
		AssertString(((SpellCrystal)sameSpell.Item).Spell.DisplayName).IsEqual("Ice Lance");
		inventory.ChangeItem<EquipableItem>(wandSlot, item => item.CursePenalty = [new StatModifier { Stat = StatType.Dexterity, Value = -1 }]);
		AssertObject(player.InventoryController.TryLoad(crystalSlot).Failure).IsEqual(ItemFailure.Cursed);
		AssertString(wand.BoundSpell.DisplayName).IsEqual("Ice Lance");
		AssertString(((SpellCrystal)crystalSlot.Item).Spell.DisplayName).IsEqual("Fireball");
	}

	private static void EquipBoth(Player player, Item main, Item offhand)
	{
		player.Inventory.TryAdd(main);
		player.Inventory.TryAdd(offhand);
		player.Inventory.Equip(player.Inventory.Items.First(entry => ReferenceEquals(entry.Item, main)), EquipmentSlot.WeaponHand);
		player.Inventory.Equip(player.Inventory.Items.First(entry => ReferenceEquals(entry.Item, offhand)), EquipmentSlot.ShieldHand);
		AssertBool(player.SpellCaster.IsBoundTo(offhand as MagicStaff)).IsTrue();
	}

	/// <summary>Equips a fresh tier-1 wand bound to <paramref name="spellPath"/> on a harness hero held at the origin.</summary>
	private static async Task<(CombatHarness, MagicStaff)> EquipWand(ISceneRunner runner, string spellPath)
	{
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		var player = harness.Player;
		player.InputController.SetPhysicsProcess(false);
		player.MovementComponent.SetPhysicsProcess(false);
		player.GlobalPosition = Vector3.Zero;
		// No regeneration, so mana assertions read only what casting spent.
		player.Stats.ManaRegenRate = 0;
		var wand = Wand(spellPath);
		AssertBool(player.Inventory.TryAdd(wand).Success).IsTrue();
		player.Inventory.Equip(player.Inventory.Items.First(entry => ReferenceEquals(entry.Item, wand)), EquipmentSlot.WeaponHand);
		AssertBool(player.SpellCaster.IsBoundTo(wand)).IsTrue();
		return (harness, wand);
	}

	private static List<string> TooltipLines(Item item, Player viewer)
	{
		var view = new ItemDetailsView();
		view.SetItem(item, viewer);
		var lines = view.GetChildren().OfType<Label>().Select(label => label.Text).ToList();
		view.Free();
		return lines;
	}

	private static async Task<EnemyBase> SpawnTarget(ISceneRunner runner, Vector3 position)
	{
		var target = TestFactories.SpawnCombatMonster(runner.Scene(), position, "Target");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(target);
		return target;
	}
}