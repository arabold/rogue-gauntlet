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
	private const string FireNovaPath = "res://scenes/magic/spells/frost_nova.tres";
	private const string TremorPath = "res://scenes/magic/spells/tremor.tres";
	private const string FireballPath = "res://scenes/magic/spells/fireball.tres";
	private const string RuneStaffPath = "res://scenes/items/weapons/staff_rune.tres";
	private const string FlashFreezeCrystalPath = "res://scenes/items/crystals/crystal_frost_nova.tres";

	/// <summary>Off-hand wands are switched off in the game; a test that turns them on leaves that behind.</summary>
	[AfterTest]
	public void SwitchOffhandWandsOff() => Inventory.AllowsOffhandWands = false;

	[TestCase]
	public async Task BacklashCommitsOnlyOnAnAcceptedPaidCast()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var (harness, wand) = await EquipWand(runner, FireNovaPath);
		var hero = harness.Player;
		var hp = hero.HealthComponent;
		var mana = hero.ManaComponent;
		var cast = new SpellCastAction(wand);
		float cost = cast.ManaCostFor(hero.Stats);
		wand.Curse = TestFactories.Load<CurseProfile>("res://scenes/items/curse_profiles/backlash.tres");
		wand.IsBargain = true;
		hp.CurrentHealth = 1;
		AssertFloat(cast.ManaCostFor(hero.Stats)).IsEqual(cost);
		hp.Heal(hp.MaxHealth);
		float full = hp.CurrentHealth;
		mana.CurrentMana = 0;
		AssertBool(hero.ActionManager.TryPerformSecondary()).IsFalse();
		AssertFloat(hp.CurrentHealth).IsEqual(full);
		harness.Attack();
		await TestFactories.AwaitPhysicsUntil(runner, () => !hero.AttackController.IsAttacking);
		AssertFloat(hp.CurrentHealth).IsEqual(full);
		mana.CurrentMana = 50;
		AssertBool(hero.ActionManager.TryPerformSecondary()).IsTrue();
		AssertFloat(mana.CurrentMana).IsEqualApprox(50 - cost * .75f, .001f);
		AssertFloat(hp.CurrentHealth).IsEqualApprox(full - hp.MaxHealth * .015f, .001f);
		AssertBool(hero.ActionManager.TryPerformSecondary()).IsFalse();
		AssertFloat(hp.CurrentHealth).IsEqualApprox(full - hp.MaxHealth * .015f, .001f);
	}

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

		// All four kept crystals drop from floor 1 and roll deterministically by seed.
		var shallow = TestFactories.Place(1);
		var dropping = definition.Crystals.Candidates(shallow).Select(candidate => ((SpellCrystal)candidate.Entry.Item).Spell).ToHashSet();
		AssertInt(dropping.Count).IsEqual(4);
		var rolledShallow = Roll(shallow);
		AssertBool(rolledShallow.IsSubsetOf(dropping) && rolledShallow.Count == dropping.Count).IsTrue();

		var fixedWand = (MagicStaff)ItemFactory.Create(definition);
		AssertString(fixedWand.BoundSpell.ResourcePath).IsEqual("res://scenes/magic/spells/fireball.tres");
		AssertString(ItemIdentity.ComposeDisplayName(fixedWand, null)).IsEqual("Wand of Fireball");
		fixedWand.Quality = ItemQuality.Magic;
		fixedWand.AttributesKnown = false;
		fixedWand.Affixes = [new RolledAffix { NameFragment = "Keen", Kind = AffixKind.Prefix }];
		AssertString(ItemIdentity.ComposeDisplayName(fixedWand, null)).IsEqual("Keen Wand of Fireball");
	}

	[TestCase]
	public void EquipmentShowsTheBoundSpellWithoutTheCastBreakdown()
	{
		// Spells show immediately on equipment even on a fresh run, alongside any crystal rarity bonus.
		GameSession.Instance.StartUnsavedRun(91);
		var staff = (MagicStaff)ItemFactory.Create(TestFactories.Load<Item>(RuneStaffPath));
		foreach (bool known in new[] { true, false })
		{
			staff.AttributesKnown = known;
			var lines = TestFactories.ItemLines(staff, null);
			AssertInt(lines.Count(line => line.Contains("Chain Lightning"))).IsEqual(1);
			AssertBool(lines.Any(line => line.Contains("per hit") || line.Contains("per cast"))).IsFalse();
			AssertBool(lines.Any(line => line.StartsWith("Damage "))).IsTrue();
		}
		staff.CrystalQuality = ItemQuality.Rare;
		AssertBool(TestFactories.ItemLines(staff, null).Any(line => line.Contains("+30% spell power"))).IsTrue();
	}

	[TestCase]
	public async Task TheHarnessSpellCommandRebindsTheEquippedStaff()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 5);
		AssertBool(harness.ExecuteCommand("equip", "res://scenes/items/weapons/staff.tres")).IsTrue();
		var flashFreeze = TestFactories.Tool<SpellCastTool>(harness.Arena).Spells.Single(spell => spell.DisplayName == "Flash Freeze");
		AssertBool(harness.ExecuteCommand("spell", flashFreeze.ResourcePath)).IsTrue();

		var equipped = (MagicStaff)harness.Player.Inventory.EquippedWeapon;
		AssertString(equipped.BoundSpell.DisplayName).IsEqual("Flash Freeze");
		AssertBool(harness.Player.SpellCaster.TryGetSpell(equipped, out var freezeSpell)).IsTrue();
		AssertString(freezeSpell.DisplayName).IsEqual("Flash Freeze");
	}

	[TestCase]
	public void SavedWandsRestoreTheirSpellAndCrystalQualityAndRejectAnInvalidOne()
	{
		var wand = Wand(TremorPath);
		wand.CrystalQuality = ItemQuality.Magic;
		var data = ItemSaveCodec.Capture(wand, 1);

		var restored = (MagicStaff)ItemSaveCodec.Restore(data);
		AssertString(restored.BoundSpell.ResourcePath).IsEqual(TremorPath);
		AssertObject(restored.CrystalQuality).IsEqual(ItemQuality.Magic);

		data.CrystalPath = "res://scenes/items/crystals/missing.tres";
		bool rejected = false;
		try { ItemSaveCodec.Restore(data); } catch (InvalidOperationException) { rejected = true; }
		AssertBool(rejected).IsTrue();
	}

	[TestCase]
	public async Task EitherHandWandCastsFromOffhandSlotWithL()
	{
		Inventory.AllowsOffhandWands = true;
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

		AssertBool(player.ActionManager.TryPerformClassAction()).IsTrue();
		AssertFloat(player.ManaComponent.CurrentMana).IsEqual(50 - cost);
		await TestFactories.AwaitPhysicsUntil(runner, () => !player.AttackController.IsAttacking);
		await TestFactories.AwaitPhysicsUntil(runner, () => target.HealthComponent.CurrentHealth < 50);

		AssertString(player.AttackController.LastResult).IsEqual("Cast");

		// With such wands switched off, one still in the off hand leaves L to the class's own move.
		Inventory.AllowsOffhandWands = false;
		player.Inventory.Unequip(EquipmentSlot.WeaponHand);
		AssertObject(player.Inventory.EquippedOffhandWeapon).IsEqual(wand);
		AssertObject(player.ActionManager.ClassActionSlot.AssignedAction).IsSame(player.ClassAction);
	}

	[TestCase]
	public async Task ReleasedCastHandsOverToTheOtherHandsWand()
	{
		Inventory.AllowsOffhandWands = true;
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
		AssertBool(actions.TryPerformClassAction()).IsTrue();
		AssertBool(actions.ClassActionSlot.IsPerformingAction).IsTrue();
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
		Item flashFreeze = TestFactories.Load<Item>(FlashFreezeCrystalPath);
		InventoryItemSlot crystalSlot = Pack(ItemFactory.Create(flashFreeze));
		int packed = inventory.Items.Count;

		// Fireball's crystal goes back where Flash Freeze's lay, and the wand casts Flash Freeze from now on.
		AssertBool(player.InventoryController.TryLoad(crystalSlot).Success).IsTrue();
		AssertString(wand.BoundSpell.DisplayName).IsEqual("Flash Freeze");
		AssertBool(player.SpellCaster.TryGetSpell(wand, out var spell)).IsTrue();
		AssertString(spell.DisplayName).IsEqual("Flash Freeze");
		AssertString(((SpellCrystal)crystalSlot.Item).Spell.DisplayName).IsEqual("Fireball");
		AssertInt(inventory.Items.Count).IsEqual(packed);

		// The crystal in the pack, not the wand, quotes the spell: at the wielded wand's level and with its hit.
		var fireballDef = TestFactories.Load<TargetedSpellDefinition>("res://scenes/magic/fire/fireball_combat.tres");
		AssertArray(TestFactories.ItemLines(crystalSlot.Item, player)).Contains("Fireball (Level 1)",
			$"{((SpellCrystal)crystalSlot.Item).Spell.ManaCost(1):0} mana per cast",
			SpellLevels.Damage(player.Stats.ResolveAttack(wand).Scaled(fireballDef.DamageScaleByLevel[0])) + " per hit");
		AssertBool(TestFactories.ItemLines(crystalSlot.Item, null).Any(line => line.EndsWith(" per hit"))).IsFalse();

		// An identical spell still exchanges crystals and binds the wand.
		var incoming = (SpellCrystal)ItemFactory.Create(flashFreeze);
		incoming.Curse = TestFactories.Load<CurseProfile>("res://scenes/items/curse_profiles/backlash.tres");
		incoming.IsBargain = true;
		incoming.CurseStatusKnown = false;
		float baseCost = incoming.Spell.ManaCost(wand.SpellLevel);
		AssertArray(TestFactories.ItemLines(incoming, player)).Contains($"{baseCost:0} mana per cast");
		incoming.RevealCurseStatus();
		AssertArray(TestFactories.ItemLines(incoming, player)).Contains($"{baseCost * .75f:0.##} mana per cast");
		incoming.CurseStatusKnown = false;
		var sameSpell = Pack(incoming);
		AssertBool(player.InventoryController.TryLoad(sameSpell).Success).IsTrue();
		AssertString(((SpellCrystal)sameSpell.Item).Spell.DisplayName).IsEqual("Flash Freeze");
		AssertBool(wand.IsBargain && wand.IsCursed && wand.CurseStatusKnown).IsTrue();
		AssertBool(((SpellCrystal)sameSpell.Item).IsCursed).IsFalse();
		AssertObject(player.InventoryController.TryLoad(crystalSlot).Failure).IsEqual(ItemFailure.Cursed);
		AssertString(wand.BoundSpell.DisplayName).IsEqual("Flash Freeze");
		AssertString(((SpellCrystal)crystalSlot.Item).Spell.DisplayName).IsEqual("Fireball");
	}

	/// <summary>Even in a full pack, and with the curse still on the crystal and as hidden as it was.</summary>
	[TestCase]
	public void BreakingAWandLeavesItsCrystalWithItsQualityAndCurse()
	{
		var inventory = new Inventory { BaseCapacity = 2 };
		var definition = TestFactories.Load<MagicStaff>(WandPath);
		var curse = TestFactories.Load<CurseProfile>("res://scenes/items/curse_profiles/backlash.tres");
		var clean = (MagicStaff)ItemFactory.Create(definition);
		clean.CrystalQuality = ItemQuality.Rare;
		var cursed = (MagicStaff)ItemFactory.Create(definition);
		cursed.Curse = curse;
		cursed.CurseStatusKnown = false;
		AssertBool(inventory.TryAdd(clean).Success && inventory.TryAdd(cursed).Success).IsTrue();
		AssertBool(inventory.IsFull).IsTrue();

		foreach (InventoryItemSlot entry in inventory.Items.ToArray()) inventory.DestroyItem(entry);

		AssertInt(inventory.Items.Count).IsEqual(2);
		var freed = (SpellCrystal)inventory.Items[0].Item;
		AssertObject(freed.Spell).IsEqual(clean.BoundSpell);
		AssertObject(freed.Quality).IsEqual(ItemQuality.Rare);
		AssertBool(freed.IsCursed).IsFalse();
		var bound = (SpellCrystal)inventory.Items[1].Item;
		AssertObject(bound.Curse).IsEqual(curse);
		AssertBool(bound.CurseStatusKnown).IsFalse();
	}

	private static void EquipBoth(Player player, Item main, Item offhand)
	{
		TestFactories.EquipItem(player, main, EquipmentSlot.WeaponHand);
		TestFactories.EquipItem(player, offhand, EquipmentSlot.ShieldHand);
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
		TestFactories.EquipItem(player, wand, EquipmentSlot.WeaponHand);
		AssertBool(player.SpellCaster.IsBoundTo(wand)).IsTrue();
		return (harness, wand);
	}

	private static async Task<EnemyBase> SpawnTarget(ISceneRunner runner, Vector3 position)
	{
		var target = TestFactories.SpawnCombatMonster(runner.Scene(), position, "Target");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		TestFactories.PrepareCombatMonster(target);
		return target;
	}
}