namespace RogueGauntlet.Tests;

using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The run menu's Hero page against what the hero really has in play: its numbers, effects and curses follow while it is
/// open, and it never tells two hidden rolls apart.
/// </summary>
[TestSuite, RequireGodotRuntime]
public class HeroTabTest
{
	private const string Sword = "res://scenes/items/weapons/longsword.tres";
	private const string Shield = "res://scenes/items/armor/shield/shield_wooden.tres";
	private const string Ring = "res://scenes/items/jewelry/ring/ring_strength_1.tres";
	private const string Wand = "res://scenes/items/weapons/wand.tres";

	/// <summary>Runs <paramref name="body"/> with the Hero page open over the combat harness, the hero wearing nothing.</summary>
	private static async Task WithHero(Func<ISceneRunner, Player, HeroTab, Task> body)
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var hero = harness.Player;
		foreach (var slot in hero.Inventory.EquippedItems.Values.Where(slot => slot != null).Distinct().ToArray()) hero.Inventory.Unequip(slot);
		var menu = TestFactories.AddRunMenu();
		menu.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
		menu.Size = new Vector2(1920, 1080);
		menu.Open(hero, RunMenuPage.Hero);
		try
		{
			await body(runner, hero, (HeroTab)menu.HeroTab);
		}
		finally
		{
			menu.Close();
			menu.QueueFree();
		}
	}

	/// <summary>Everything the page says, a line per number and effect, but for health and mana: the HUD shows those as they are.</summary>
	private static string Shown(HeroTab tab) => string.Join("\n",
		new[] { tab.Strength, tab.Dexterity, tab.Vitality, tab.Intelligence, tab.Damage, tab.Crit, tab.Armor, tab.Movement }
			.Select(row => $"{row.Title} {row.Value.Text} {row.Bonus.Text}")
			.Concat(tab.Resistances.Select(readout => $"{readout.Element} {readout.ValueLabel.Text}"))
			.Append(Effects(tab)));

	private static string Effects(HeroTab tab) => string.Join("\n", tab.Effects.GetChildren().OfType<EffectReadout>()
		.Select(effect => $"{effect.NameLabel.Text}: {effect.Lines.Text} | {effect.Harm.Text}"));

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
	public async Task EveryNumberIsTheOneInPlay() => await WithHero((_, hero, tab) =>
	{
		Wear<Weapon>(hero, Sword, EquipmentSlot.WeaponHand, sword => sword.RequiredStrength = 0);
		Wear<Armor>(hero, Shield, EquipmentSlot.ShieldHand, shield => shield.RequiredStrength = 0);
		string calm = Shown(tab);
		foreach (StatType stat in Enum.GetValues<StatType>())
		{
			float points = stat is StatType.MinDamage or StatType.MaxDamage or StatType.Armor or StatType.MaxHealth or StatType.MaxMana ? 20
				: stat is StatType.Strength or StatType.Dexterity or StatType.Vitality or StatType.Intelligence ? 3 : .2f;
			hero.BuffController.ApplyBuff(new StatChange { Name = "Tonic", Seconds = 30, Modifiers = [new StatModifier { Stat = stat, Value = points }] });
			AttackStats hit = hero.Stats.ResolveDirectAttack(hero.Inventory.EquippedWeapon);
			AssertString(tab.Strength.Value.Text).IsEqual($"{PlayerStats.WholeAttribute(hero.Stats.Strength)}");
			AssertString(tab.Dexterity.Value.Text).IsEqual($"{PlayerStats.WholeAttribute(hero.Stats.Dexterity)}");
			AssertString(tab.Vitality.Value.Text).IsEqual($"{PlayerStats.WholeAttribute(hero.Stats.Vitality)}");
			AssertString(tab.Intelligence.Value.Text).IsEqual($"{PlayerStats.WholeAttribute(hero.Stats.Intelligence)}");
			AssertString(tab.Damage.Value.Text).IsEqual(AttackStats.FormatRange(hit.MinDamage, hit.MaxDamage));
			AssertString(tab.Crit.Value.Text).IsEqual($"{hit.CritChance * 100:0.#}%");
			AssertString(tab.Armor.Value.Text).IsEqual($"{hero.HurtBoxComponent.Armor:0}");
			foreach (ResistanceReadout readout in tab.Resistances)
				AssertString(readout.ValueLabel.Text).IsEqual($"{hero.HurtBoxComponent.Resistance(readout.Element) * 100:0.#}%");
			AssertString(tab.Health.ValueLabel.Text).EndsWith($"{hero.HealthComponent.MaxHealth:0}");
			AssertString(tab.Mana.ValueLabel.Text).EndsWith($"{hero.ManaComponent.MaxMana:0}");
			AssertString(Effects(tab)).Contains("Tonic").Contains("30 s left");
			hero.BuffController.ClearBuffs();
			AssertString(Shown(tab)).IsEqual(calm);
		}
		return Task.CompletedTask;
	});

	/// <summary>The gold number beside an attribute is what gear and passing effects add; levels and permanent gains raise the number itself.</summary>
	[TestCase]
	public async Task TheBonusLeavesPermanentGainsOut() => await WithHero((_, hero, tab) =>
	{
		int before = int.Parse(tab.Strength.Value.Text);
		hero.Stats.RaiseAttribute(StatType.Strength, 2);
		AssertString(tab.Strength.Value.Text).IsEqual($"{before + 2}");
		string young = tab.Strength.Value.Text;
		for (int level = 0; level < 12; level++) hero.Stats.LevelUp();
		AssertString(tab.Strength.Bonus.Text).IsEmpty();
		AssertString(tab.Strength.Value.Text).IsNotEqual(young);
		hero.BuffController.ApplyBuff(new StatChange { Name = "Weak", Seconds = 9, Modifiers = [new() { Stat = StatType.Strength, Value = -5 }] });
		AssertString(tab.Strength.Bonus.Text).IsEqual("−5");
		return Task.CompletedTask;
	});

	/// <summary>Every class's Skill page lists all stages of its move, and lights the ones the hero's level has reached.</summary>
	[TestCase]
	public async Task TheSkillPathLightsWhatTheLevelHasReached() => await WithHero((_, hero, tab) =>
	{
		foreach (string name in new[] { "barbarian", "knight", "mage", "rogue" })
		{
			var move = TestFactories.Load<CharacterClass>($"res://scenes/player/classes/class_{name}.tres").Action;
			hero.ClassAction.Action = move;
			foreach ((int level, int lit) in new[] { (7, 1), (8, 2), (16, 3) })
			{
				hero.Stats.SetLevel(level);
				SheetRow[] stages = [.. tab.SkillStages.GetChildren().OfType<SheetRow>()];
				AssertString(tab.SkillName.Text).IsEqual(move.DisplayName);
				AssertArray(stages.Select(row => row.Value.Text).ToArray()).ContainsExactly("Level 1", "Level 8", "Level 16");
				AssertInt(stages.Count(row => row.Caption.ThemeTypeVariation == "PageStateValueLabel")).IsEqual(lit);
				AssertBool(stages.Any(row => row.Caption.Text.Length == 0)).IsFalse();
			}
		}
		return Task.CompletedTask;
	});

	[TestCase]
	public async Task EffectsSayWhatTheyDo() => await WithHero((_, hero, tab) =>
	{
		var buffs = hero.BuffController;
		buffs.ApplyBuff(new WardEffect { Name = "Ward", HealthShare = .1f, Seconds = 20 });
		AssertString(Effects(tab)).IsEqual($"Ward: Absorbs {hero.Stats.MaxHealth * .1f:0} damage\n20 s left | ");
		buffs.ClearBuffs();
		buffs.ApplyBuff(new HealthOverTime { Name = "Venom", Points = -3, Ticks = 1, Seconds = 8 });
		buffs.ApplyBuff(new HealthOverTime { Name = "Mending", Points = 2, Ticks = 2, Seconds = 8 });
		AssertString(Effects(tab)).Contains("Venom: 8 s left | −3 health a second").Contains("Mending: +4 health a second\n8 s left | ");
		buffs.ApplyBuff(new StateEffect { Name = "Marked", State = ActorState.Vulnerable, Seconds = 5 });
		AssertString(Effects(tab)).Contains("| +50% damage taken");
		AssertString(tab.Movement.Value.Text).IsEqual("100%");
		buffs.ApplyBuff(new StateEffect { Name = "Chill", State = ActorState.Slowed, Seconds = 5 });
		AssertString(tab.Movement.Value.Text).IsEqual("50%");
		var look = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/weakened.tres");
		buffs.ApplyBuff(new StatChange { Look = look, Seconds = 6, Modifiers = [new() { Stat = StatType.Strength, Value = -1 }] });
		AssertString(Effects(tab)).Contains("−1 Strength").Contains("No dodging");
		buffs.ClearBuffs();
		AssertString(Effects(tab)).IsEmpty();
		AssertBool(tab.EffectsDivider.Visible).IsFalse();
		return Task.CompletedTask;
	});

	/// <summary>
	/// While a stronger effect overlaps a longer, weaker one of the same look, each amount shows the seconds it really has:
	/// the War Cry's armor ends with the cry, however long the scroll's rage goes on, and a strong venom with its own.
	/// </summary>
	[TestCase]
	public async Task AnOverlappedAmountShowsItsOwnSeconds() => await WithHero((_, hero, tab) =>
	{
		var scroll = TestFactories.Load<ConsumableItem>("res://scenes/items/scrolls/scroll_rage.tres");
		var cry = TestFactories.Load<BurstSpellEffect>("res://scenes/player/classes/actions/war_cry/war_cry_effect.tres");
		Effect.ApplyAll(((ApplySpellEffect)scroll.Spell?.Effect)?.Effects ?? scroll.Effects, hero, new EffectContext(1, Random: new RandomNumberGenerator()));
		Effect.ApplyAll(cry.CasterEffects, hero, new EffectContext(1));
		AssertString(Effects(tab)).Contains("+50% armor").Contains("6 s left");

		hero.BuffController.ClearBuffs();
		var poisoned = new StatusCondition();
		hero.BuffController.ApplyBuff(new HealthOverTime { Name = "Meal", Points = -1, Ticks = 1, Seconds = 20, Look = poisoned });
		hero.BuffController.ApplyBuff(new HealthOverTime { Name = "Venom", Points = -5, Ticks = 1, Seconds = 4, Look = poisoned });
		AssertString(Effects(tab)).Contains("4 s left | −5 health a second");
		return Task.CompletedTask;
	});

	/// <summary>Every worn curse is listed with its cost, with its gain only where the item carries the bargain, and cursed gear the hero can no longer handle says what it lacks.</summary>
	[TestCase]
	public async Task CursesAndUselessGearAreListedWhileWorn() => await WithHero((_, hero, tab) =>
	{
		foreach (CurseFamily family in Enum.GetValues<CurseFamily>())
			foreach (bool bargain in new[] { false, true })
			{
				CurseProfile curse = Curse(family.ToString().ToLowerInvariant());
				(string path, EquipmentSlot slot) = family switch
				{
					CurseFamily.Backlash => (Wand, EquipmentSlot.WeaponHand),
					CurseFamily.Brittleness or CurseFamily.Burden => (Shield, EquipmentSlot.ShieldHand),
					CurseFamily.Blight or CurseFamily.Darkness => (Ring, EquipmentSlot.LeftRing),
					_ => (Sword, EquipmentSlot.WeaponHand),
				};
				Wear<EquipableItem>(hero, path, slot, item => { item.Curse = curse; item.IsBargain = bargain; });
				AssertString(Effects(tab)).StartsWith(curse.DisplayName).EndsWith($"| {curse.DrawbackText}");
				AssertBool(Effects(tab).Contains(curse.BenefitText)).IsEqual(bargain);
				InventoryItemSlot worn = hero.Inventory.EquippedItems[slot];
				hero.Inventory.ChangeItem<EquipableItem>(worn, item => item.LiftCurse());
				AssertString(Effects(tab)).IsEmpty();
				AssertBool(hero.Inventory.Unequip(worn).Success).IsTrue();
				hero.Inventory.RemoveItem(worn, 1);
			}

		Wear<Weapon>(hero, Sword, EquipmentSlot.WeaponHand, item => { item.RequiredStrength = 0; item.Curse = Curse("bloodthirst"); }).RequiredStrength = 90;
		hero.Stats.RaiseAttribute(StatType.Strength, -1);
		AssertString(Effects(tab)).Contains("No effect, needs 90 Strength");
		return Task.CompletedTask;
	});

	[TestCase]
	public async Task TwoHiddenRollsLookAlikeUntilTheyAreKnown() => await WithHero((_, hero, tab) =>
	{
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
			string text = Shown(tab);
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
		AssertString(small).Contains("(+?)").Contains("+?");
		AssertString(Wearing(9, false)).IsEqual(small);
		AssertString(Wearing(9, true)).IsNotEqual(Wearing(2, true));
		return Task.CompletedTask;
	});

	[TestCase]
	public async Task PagesTurnAndALongOneScrolls() => await WithHero(async (runner, hero, tab) =>
	{
		foreach (StatType stat in Enum.GetValues<StatType>())
			hero.BuffController.ApplyBuff(new StatChange { Name = $"Tonic of {stat}", Seconds = 60, Modifiers = [new() { Stat = stat, Value = .1f }] });
		await TestFactories.AwaitPhysicsFrames(runner, 3);
		void Press(string action) => tab._UnhandledInput(new InputEventAction { Action = action, Pressed = true });
		int[] Open() => [.. Enumerable.Range(0, tab.Pages.Length).Where(i => tab.Pages[i].IsVisibleInTree())];
		AssertArray(Open()).ContainsExactly(0);
		for (int press = 0; press < 3; press++) Press("ui_down");
		AssertInt(tab.Pages[0].ScrollVertical).IsGreater(0);

		Press("ui_right");
		AssertArray(Open()).ContainsExactly(1);
		// A trigger reports every step of its pull, and one pull turns one page.
		foreach (float pull in new[] { .6f, .8f, 1f, .1f }) tab._UnhandledInput(new InputEventJoypadMotion { Axis = JoyAxis.TriggerRight, AxisValue = pull });
		AssertArray(Open()).ContainsExactly(2);
		Press("menu_next_page");
		AssertArray(Open()).ContainsExactly(3);
		AssertInt(tab.JourneyRows.GetChildCount()).IsGreater(0);
		Press("ui_right");
		AssertArray(Open()).ContainsExactly(3);
		Press("menu_previous_page");
		AssertArray(Open()).ContainsExactly(2);
		tab.PageButtons.GetChild<Button>(1).EmitSignal(BaseButton.SignalName.Pressed);
		AssertArray(Open()).ContainsExactly(1);
	});
}