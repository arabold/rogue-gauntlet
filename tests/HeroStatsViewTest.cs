namespace RogueGauntlet.Tests;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The Inventory's Effects view against what the hero really has in play: every stat, status and curse shows its value,
/// its change and its sources, updates while open, and never tells two hidden rolls apart.
/// </summary>
[TestSuite, RequireGodotRuntime]
public class HeroStatsViewTest
{
	private const string Sword = "res://scenes/items/weapons/longsword.tres";
	private const string Dagger = "res://scenes/items/weapons/dagger.tres";
	private const string Shield = "res://scenes/items/armor/shield/shield_wooden.tres";
	private const string Ring = "res://scenes/items/jewelry/ring/ring_strength_1.tres";
	private const string Wand = "res://scenes/items/weapons/wand.tres";

	/// <summary>Runs <paramref name="body"/> with the hero's Inventory open on Effects over the combat harness.</summary>
	private static async Task WithEffects(Func<ISceneRunner, Player, InventoryTab, Task> body)
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var hero = harness.Player;
		foreach (var slot in hero.Inventory.EquippedItems.Values.Where(slot => slot != null).Distinct().ToArray()) hero.Inventory.Unequip(slot);
		var menu = TestFactories.AddRunMenu();
		menu.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
		menu.Size = new Vector2(1920, 1080);
		menu.Open(hero, RunMenuPage.Inventory);
		try
		{
			menu.InventoryTab.Invoke("menu_alternate");
			await body(runner, hero, menu.InventoryTab);
		}
		finally
		{
			menu.Close();
			menu.QueueFree();
		}
	}

	private static string Shown(InventoryTab tab) => tab.EffectLines.GetParsedText();

	/// <summary>The line starting with <paramref name="label"/> and the indented sources under it.</summary>
	private static (string Line, string Sources) Row(InventoryTab tab, string label)
	{
		string[] lines = [.. Shown(tab).Split('\n').Select(line => line.Trim('\t', ' '))];
		int index = Array.FindIndex(lines, line => line.StartsWith(label + "  ", StringComparison.Ordinal));
		AssertInt(index).OverrideFailureMessage($"No '{label}' row in:\n{Shown(tab)}").IsGreaterEqual(0);
		return (lines[index], index + 1 < lines.Length ? lines[index + 1] : "");
	}

	private static T Wear<T>(Player hero, string path, EquipmentSlot slot, Action<T> prepare = null) where T : EquipableItem
	{
		var item = (T)ItemFactory.Create(TestFactories.Load<Item>(path));
		prepare?.Invoke(item);
		AssertBool(hero.Inventory.TryAdd(item).Success).IsTrue();
		AssertBool(hero.Inventory.Equip(hero.Inventory.Items.First(entry => ReferenceEquals(entry.Item, item)), slot).Success).IsTrue();
		return item;
	}

	private static CurseProfile Curse(string id) => TestFactories.Load<CurseProfile>($"res://scenes/items/curse_profiles/{id}.tres");

	[TestCase]
	public async Task EveryStatShowsItsOutcomeInPlayAndWhatChangedIt() => await WithEffects((_, hero, tab) =>
	{
		Wear<Weapon>(hero, Sword, EquipmentSlot.WeaponHand, sword => sword.RequiredStrength = 0);
		Wear<Armor>(hero, Shield, EquipmentSlot.ShieldHand, shield => shield.RequiredStrength = 0);
		AttackStats Hit() => hero.Stats.ResolveDirectAttack(hero.Inventory.EquippedWeapon);
		var rows = new Dictionary<StatType, (string Label, float Points, Func<float> InPlay)>
		{
			[StatType.Strength] = ("Strength", 3, () => PlayerStats.WholeAttribute(hero.Stats.Strength)),
			[StatType.Dexterity] = ("Dexterity", 3, () => PlayerStats.WholeAttribute(hero.Stats.Dexterity)),
			[StatType.Vitality] = ("Vitality", 3, () => PlayerStats.WholeAttribute(hero.Stats.Vitality)),
			[StatType.Intelligence] = ("Intelligence", 3, () => PlayerStats.WholeAttribute(hero.Stats.Intelligence)),
			[StatType.MaxHealth] = ("Max HP", 20, () => hero.HealthComponent.MaxHealth),
			[StatType.MaxMana] = ("Max mana", 20, () => hero.ManaComponent.MaxMana),
			[StatType.Speed] = ("Speed", 1, () => hero.MovementComponent.LocomotionSpeed),
			[StatType.DodgeDistance] = ("Dodge distance", .5f, () => hero.DodgeComponent.DistanceScale * 100),
			[StatType.MinDamage] = ("Damage", 2, () => Mathf.Round(Hit().MinDamage)),
			[StatType.MaxDamage] = ("Damage", 20, () => Mathf.Round(Hit().MinDamage)),
			[StatType.CritChance] = ("Critical chance", .1f, () => Hit().CritChance * 100),
			[StatType.Armor] = ("Armor", 7, () => hero.HurtBoxComponent.Armor),
		};
		foreach (var element in ResistanceRules.Elements)
		{
			rows[ResistanceRules.Stat(element).Value] = ($"{element} Resistance", .2f, () => hero.HurtBoxComponent.Resistance(element) * 100);
			rows[ResistanceRules.DamageStat(element).Value] = ($"{element} damage", .2f, () => Hit().Bonuses.Total * 100);
		}
		string calm = Shown(tab);
		foreach (StatType stat in Enum.GetValues<StatType>())
		{
			AssertBool(rows.ContainsKey(stat)).OverrideFailureMessage($"{stat} has no row in the Effects view.").IsTrue();
			var (label, points, inPlay) = rows[stat];
			hero.BuffController.ApplyBuff(new StatChange { Name = "Tonic", Seconds = 30, Modifiers = [new StatModifier { Stat = stat, Value = points }] });
			var (line, sources) = Row(tab, label);
			AssertString(line).OverrideFailureMessage($"{line} should show {inPlay():0.##}").StartsWith($"{label}  {inPlay():0.##}");
			AssertString(line).Contains("(");
			if (label == "Damage") AssertString(line).StartsWith($"{label}  {AttackStats.FormatRange(Hit().MinDamage, Hit().MaxDamage)} ");
			AssertString(sources).Contains("Tonic ").Contains("30 s");
			hero.BuffController.ClearBuffs();
			AssertString(Shown(tab)).IsEqual(calm);
		}
		return Task.CompletedTask;
	});

	[TestCase]
	public async Task OpposingSourcesStayVisibleWhenTheyCancel() => await WithEffects((_, hero, tab) =>
	{
		string penalty = tab.GetThemeColor("font_color", "PenaltyLabel").ToHtml(false), bonus = tab.GetThemeColor("font_color", "BonusLabel").ToHtml(false);
		hero.BuffController.ApplyBuff(new StatChange { Name = "Haste", Seconds = 9, Modifiers = [new() { Stat = StatType.Speed, Op = ModifierOp.Percent, Value = .2f }] });
		hero.BuffController.ApplyBuff(new StatChange { Name = "Mire [deep]", Seconds = 9, Modifiers = [new() { Stat = StatType.Speed, Op = ModifierOp.Percent, Value = -.2f }] });
		var (line, sources) = Row(tab, "Speed");
		AssertString(line).NotContains("(");
		AssertString(sources).Contains("Haste +20%").Contains("Mire [deep] −20%");
		AssertString(tab.EffectLines.Text).Contains($"[color=#{bonus}]+20%").Contains($"[color=#{penalty}]−20%");
		return Task.CompletedTask;
	});

	[TestCase]
	public async Task PermanentGainsStayApartFromGrowthAcrossLevelsAndSaves() => await WithEffects((_, hero, tab) =>
	{
		// The harness's hero has no class; growth is told from permanent gains only by one.
		hero.Class = TestFactories.Load<CharacterClass>("res://scenes/player/classes/class_rogue.tres");
		hero.Class.ApplyToStats(hero.Stats);
		hero.Stats.RaiseAttribute(StatType.Strength, 2);
		AssertString(Row(tab, "Strength").Line).Contains("(+2)");
		string before = Row(tab, "Strength").Sources;
		AssertString(before).Contains("Permanent +2");
		for (int level = 0; level < 4; level++) hero.Stats.LevelUp();
		var grown = Row(tab, "Strength");
		AssertString(grown.Line).Contains("(+2)");
		AssertString(grown.Sources).Contains("Permanent +2").IsNotEqual(before);
		PlayerSaveCodec.Apply(hero, PlayerSaveCodec.Capture(hero, false));
		AssertString(Row(tab, "Strength").Sources).IsEqual(grown.Sources);
		return Task.CompletedTask;
	});

	[TestCase]
	public async Task StatusesShowWhatTheyDoAndHowLongTheyLast() => await WithEffects((_, hero, tab) =>
	{
		var buffs = hero.BuffController;
		StatusCondition Look(string id) => TestFactories.Load<StatusCondition>($"res://scenes/buffs/conditions/{id}.tres");
		buffs.ApplyBuff(new WardEffect { Name = "Ward", HealthShare = .1f, Seconds = 20 });
		float pool = hero.Stats.MaxHealth * .1f;
		AssertString(Shown(tab)).Contains($"Ward · Absorbs {pool:0.##} · 20 s");
		hero.ResolveDamage(new DamageContext { Amount = 10, BypassArmor = true, Faction = DamageSourceFlags.Environment });
		tab.Invoke("menu_alternate");
		tab.Invoke("menu_alternate");
		AssertString(Shown(tab)).Contains($"Ward · Absorbs {pool - 10:0.##} · 20 s");

		buffs.ApplyBuff(new HealthOverTime { Name = "Venom", Points = -3, Ticks = 1, Seconds = 8 });
		buffs.ApplyBuff(new HealthOverTime { Name = "Mending", Points = 2, Ticks = 2, Seconds = 8 });
		AssertString(Shown(tab)).Contains("Venom · HP −3/s · 8 s").Contains("Mending · HP +4/s · 8 s");

		buffs.ApplyBuff(new StateEffect { Name = "Marked", State = ActorState.Vulnerable, Seconds = 5 });
		AssertString(Row(tab, "Damage taken").Line).Contains("150% (+50%)");
		buffs.ApplyBuff(new StateEffect { Name = "Chill", State = ActorState.Slowed, Seconds = 5 });
		AssertString(Row(tab, "Speed").Line).StartsWith($"Speed  {hero.MovementComponent.LocomotionSpeed:0.##} (−");
		AssertString(Row(tab, "Speed").Sources).Contains("Slowed −");
		buffs.HoldState(ActorState.Rooted, null, this, true);
		AssertString(Row(tab, "Speed").Line).StartsWith("Speed  0 (−");
		buffs.HoldState(ActorState.Rooted, null, this, false);

		buffs.ApplyBuff(new StateEffect { Name = "Cloak", State = ActorState.Invisible, Seconds = 5 });
		buffs.ApplyBuff(new StateEffect { Name = "Haze", State = ActorState.Blinded, Seconds = 5 });
		AssertString(Shown(tab)).Contains("+ Cloak · 5 s").Contains("− Haze · 5 s");

		// A stat change that also stops dodging says so, though its numbers sit under their own stats.
		buffs.ApplyBuff(new StatChange { Look = Look("weakened"), Seconds = 6, Modifiers = [new() { Stat = StatType.Strength, Value = -1 }] });
		AssertString(Shown(tab)).Contains($"{Look("weakened").ResourceName} · − Dodge · 6 s");
		buffs.ClearBuffs();
		AssertString(Shown(tab)).NotContains(" s\n").NotContains("Dodge");
		return Task.CompletedTask;
	});

	/// <summary>
	/// While a stronger effect overlaps a longer, weaker one of the same look, each amount shows the seconds it really has:
	/// the War Cry's armor ends with the cry, however long the scroll's rage goes on, and a strong venom with its own.
	/// </summary>
	[TestCase]
	public async Task AnOverlappedAmountShowsItsOwnSecondsNotTheLongerEffects() => await WithEffects((_, hero, tab) =>
	{
		Wear<EquipableItem>(hero, Shield, EquipmentSlot.ShieldHand);
		var scroll = TestFactories.Load<ConsumableItem>("res://scenes/items/scrolls/scroll_rage.tres");
		var cry = TestFactories.Load<BurstSpellEffect>("res://scenes/player/classes/actions/war_cry/war_cry_effect.tres");
		Effect.ApplyAll(((ApplySpellEffect)scroll.Spell?.Effect)?.Effects ?? scroll.Effects, hero, new EffectContext(1, Random: new RandomNumberGenerator()));
		Effect.ApplyAll(cry.CasterEffects, hero, new EffectContext(1));
		AssertString(Row(tab, "Armor").Sources).Contains("+50% (6 s)");

		var poisoned = new StatusCondition();
		hero.BuffController.ApplyBuff(new HealthOverTime { Name = "Meal", Points = -1, Ticks = 1, Seconds = 20, Look = poisoned });
		hero.BuffController.ApplyBuff(new HealthOverTime { Name = "Venom", Points = -5, Ticks = 1, Seconds = 4, Look = poisoned });
		AssertString(Shown(tab)).Contains("HP −5/s · 4 s");
		return Task.CompletedTask;
	});

	[TestCase]
	public async Task EveryCurseShowsItsCostAndItsBargainWhileTheMenuIsOpen() => await WithEffects((_, hero, tab) =>
	{
		hero.HealthComponent.Heal(1000);
		var hands = new (string Id, string Path, EquipmentSlot Slot, string Cost, string Bargain)[]
		{
			("bloodthirst", Sword, EquipmentSlot.WeaponHand, "− 0.5% HP per damaging attack", "Bloodthirst +20%"),
			("volatility", Sword, EquipmentSlot.WeaponHand, "− Blast in 5 hits", "+ Blast hurts enemies"),
			("restlessdead", Sword, EquipmentSlot.WeaponHand, "− 15% of kills rise again", "Kill XP  120% (+20%)"),
			("backlash", Wand, EquipmentSlot.WeaponHand, "− 1.5% HP per paid cast", "Backlash −25%"),
			("brittleness", Shield, EquipmentSlot.ShieldHand, "− 20% armor per hit, up to 3 times", "Brittleness +25%"),
			("burden", Shield, EquipmentSlot.ShieldHand, "Dodge recovery  135% (+35%)", "Burden +15%"),
			("blight", Ring, EquipmentSlot.LeftRing, "Blight −20%", "+ 25% damage below half HP · Inactive"),
			("darkness", Ring, EquipmentSlot.LeftRing, "− Visibility", "Critical damage  230% (+30%)"),
		};
		AssertInt(hands.Length).IsEqual(Enum.GetValues<CurseFamily>().Length);
		foreach (var (id, path, slot, cost, bargain) in hands)
			foreach (bool dark in new[] { false, true })
			{
				string clean = Shown(tab);
				var gear = Wear<EquipableItem>(hero, path, slot, item => { item.Curse = Curse(id); item.IsBargain = dark; });
				string shown = Shown(tab);
				AssertString(shown).OverrideFailureMessage($"{id}: '{cost}' missing from\n{shown}").Contains(cost);
				AssertBool(shown.Contains(bargain)).OverrideFailureMessage($"{id}, bargain {dark}: '{bargain}' in\n{shown}").IsEqual(dark);
				var worn = hero.Inventory.EquippedItems[slot];
				hero.Inventory.ChangeItem<EquipableItem>(worn, item => item.LiftCurse());
				AssertString(Shown(tab)).NotContains(cost).NotContains(bargain);
				AssertBool(hero.Inventory.Unequip(worn).Success).IsTrue();
				AssertString(Shown(tab)).IsEqual(clean);
				hero.Inventory.RemoveItem(worn, 1);
				hero.HealthComponent.Heal(1000);
			}
		return Task.CompletedTask;
	});

	[TestCase]
	public async Task ConditionalBenefitsFollowHealthAndProgress() => await WithEffects((_, hero, tab) =>
	{
		var hp = hero.HealthComponent;
		hp.Heal(1000);
		var sword = Wear<Weapon>(hero, Sword, EquipmentSlot.WeaponHand, item => { item.Curse = Curse("bloodthirst"); item.IsBargain = true; });
		Wear<EquipableItem>(hero, Ring, EquipmentSlot.LeftRing, item => { item.Curse = Curse("blight"); item.IsBargain = true; });
		void ShowsTheRealAttack()
		{
			var hit = hero.Stats.ResolveDirectAttack(sword);
			AssertString(Row(tab, "Damage").Line).StartsWith($"Damage  {AttackStats.FormatRange(hit.MinDamage, hit.MaxDamage)} ");
			AssertString(tab.DamageLabel.Text).StartsWith(AttackStats.FormatRange(hit.MinDamage, hit.MaxDamage));
		}
		ShowsTheRealAttack();
		AssertString(Row(tab, "Damage").Sources).Contains("Bloodthirst +20%").NotContains("Blight");
		hp.CurrentHealth = hp.MaxHealth * .49f;
		ShowsTheRealAttack();
		AssertString(Row(tab, "Damage").Sources).Contains("Blight +25%");
		AssertString(Shown(tab)).NotContains("Inactive");
		hp.CurrentHealth = 1;
		ShowsTheRealAttack();
		AssertString(Row(tab, "Damage").Sources).NotContains("Bloodthirst");
		AssertString(Shown(tab)).Contains("+ 20% weapon damage · Inactive");

		var shield = Wear<Armor>(hero, Shield, EquipmentSlot.ShieldHand, item => item.Curse = Curse("brittleness"));
		hero.Curses.RestoreArmor(2, 3);
		AssertString(Row(tab, "Armor").Line).StartsWith($"Armor  {hero.HurtBoxComponent.Armor:0.##}");
		AssertString(Row(tab, "Armor").Sources).Contains("Cracked −40% (2/3, 3 s)");
		AssertBool(shield.IsCursed).IsTrue();
		return Task.CompletedTask;
	});

	[TestCase]
	public async Task PairedHandsShowTheirOwnShareAndDisabledGearWhatItNeeds() => await WithEffects((_, hero, tab) =>
	{
		var main = Wear<Weapon>(hero, Sword, EquipmentSlot.WeaponHand, item => item.RequiredStrength = 0);
		var second = Wear<Weapon>(hero, Dagger, EquipmentSlot.ShieldHand, item => item.RequiredStrength = item.RequiredDexterity = 0);
		var hit = hero.Stats.ResolveDirectAttack(main, second);
		var (line, sources) = Row(tab, "Damage");
		AssertString(line).StartsWith($"Damage  {AttackStats.FormatRange(hit.MinDamage, hit.MaxDamage)} ");
		AssertString(sources).Contains($"+{AttackStats.FormatRange(hit.OffhandMin, hit.OffhandMax)}");

		main.Curse = TestFactories.Load<CurseProfile>("res://scenes/items/curse_profiles/bloodthirst.tres");
		main.RequiredStrength = 90;
		hero.Stats.RaiseAttribute(StatType.Strength, -1);
		AssertString(Shown(tab)).Contains("No effect").Contains("90 Strength");
		return Task.CompletedTask;
	});

	[TestCase]
	public async Task DamageAndItsChangeRoundAlike() => await WithEffects((_, hero, tab) =>
	{
		hero.BuffController.ApplyBuff(new StatChange { Name = "Edge", Seconds = 9, Modifiers = [new() { Stat = StatType.MinDamage, Value = 4.5f }] });
		AssertString(tab.DamageLabel.Text).IsEqual("5–10 (+5…0)");
		return Task.CompletedTask;
	});

	[TestCase]
	public async Task TwoHiddenRollsLookAlikeEverywhereUntilTheyAreKnown() => await WithEffects((_, hero, tab) =>
	{
		string Everything() => string.Join("\n", new[] { tab.Strength, tab.Dexterity, tab.Vitality, tab.Intelligence }
			.Select(readout => readout.ValueLabel.Text + readout.BonusLabel.Text)
			.Concat(tab.Resistances.Select(readout => readout.ValueLabel.Text))
			.Append(tab.DamageLabel.Text).Append(tab.ArmorLabel.Text).Append(tab.CritLabel.Text).Append(Shown(tab)));
		RolledAffix Roll(float size) => new()
		{
			Kind = AffixKind.Suffix, NameFragment = "of Riddles",
			Modifiers = [.. new[] { StatType.Strength, StatType.Vitality, StatType.MaxHealth, StatType.Dexterity }
				.Select(stat => new StatModifier { Stat = stat, Value = size })],
		};
		string Wearing(float size, bool known)
		{
			// Both bargains hang on health thresholds that the hidden Vitality moves.
			var sword = Wear<Weapon>(hero, Sword, EquipmentSlot.WeaponHand, item =>
			{
				item.Quality = ItemQuality.Magic;
				item.AttributesKnown = known;
				item.Affixes = [new RolledAffix { Kind = AffixKind.Suffix, NameFragment = "of Riddles",
					Modifiers = [new() { Stat = StatType.MaxDamage, Value = size }, new() { Stat = StatType.FireDamage, Value = size / 100 }] }];
				item.Curse = Curse("bloodthirst");
				item.IsBargain = true;
			});
			var ring = Wear<EquipableItem>(hero, Ring, EquipmentSlot.LeftRing, item =>
			{
				item.Quality = ItemQuality.Magic;
				item.AttributesKnown = known;
				item.Affixes = [Roll(size)];
				item.Curse = Curse("blight");
				item.IsBargain = true;
			});
			hero.HealthComponent.CurrentHealth = 100;
			string text = Everything();
			foreach (var item in new EquipableItem[] { sword, ring })
			{
				var slot = hero.Inventory.Items.First(entry => ReferenceEquals(entry.Item, item));
				hero.Inventory.ChangeItem<EquipableItem>(slot, gear => gear.LiftCurse());
				AssertBool(hero.Inventory.Unequip(slot).Success).IsTrue();
				hero.Inventory.RemoveItem(slot, 1);
			}
			return text;
		}
		string small = Wearing(2, false);
		AssertString(small).Contains("(+?)");
		AssertString(Wearing(9, false)).IsEqual(small);
		AssertString(Wearing(9, true)).IsNotEqual(Wearing(2, true));
		return Task.CompletedTask;
	});

	[TestCase]
	public async Task TheLongestListScrollsAndKeepsItsPlaceWhileAnItemIsInspected() => await WithEffects(async (runner, hero, tab) =>
	{
		foreach (StatType stat in Enum.GetValues<StatType>())
			hero.BuffController.ApplyBuff(new StatChange { Name = $"Tonic of {stat}", Seconds = 60, Modifiers = [new() { Stat = stat, Value = .1f }] });
		Wear<Weapon>(hero, Sword, EquipmentSlot.WeaponHand);
		await TestFactories.AwaitPhysicsFrames(runner, 3);
		var scroll = tab.Effects;
		AssertBool(tab.Hero.CanProcess()).IsFalse();
		AssertBool(tab.EffectLines.Size.Y > scroll.Size.Y).IsTrue();
		AssertBool(tab.EffectLines.Size.X <= scroll.Size.X + 1).IsTrue();
		AssertBool(tab.GetGlobalRect().Grow(1).Encloses(scroll.GetGlobalRect())).IsTrue();
		for (int press = 0; press < 3; press++) tab._UnhandledInput(new InputEventAction { Action = "ui_down", Pressed = true });
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		int place = scroll.ScrollVertical;
		AssertInt(place).IsGreater(0);

		tab.List.Panel(0).FocusSlot();
		await TestFactories.AwaitPhysicsFrames(runner, 3);
		AssertBool(tab.Inspector.IsVisibleInTree() && !scroll.IsVisibleInTree()).IsTrue();
		// Choosing the inspected item again goes back to the hero.
		tab._Input(new InputEventMouseButton { Pressed = true, ButtonIndex = MouseButton.Left });
		tab.List.Panel(0).EmitSignal(ItemSlotPanel.SignalName.ItemSelected, tab.List.Panel(0));
		await TestFactories.AwaitPhysicsFrames(runner, 3);
		AssertBool(scroll.IsVisibleInTree()).IsTrue();
		AssertInt(scroll.ScrollVertical).IsEqual(place);
		AssertBool(tab.Hero.CanProcess()).IsFalse();
		tab.Invoke("menu_alternate");
		AssertBool(tab.Hero.CanProcess()).IsTrue();
	});
}