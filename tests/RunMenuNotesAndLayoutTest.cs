namespace RogueGauntlet.Tests;

using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Verifies the RunMenu tab order (<c>Hero</c>, <c>Inventory</c>, <c>Notes</c>, <c>Bestiary</c>, <c>System</c>), live and
/// historical log playback in <see cref="NotesTab"/>, and fixed-size scrolling layout for long item
/// titles and multi-line item details in <see cref="InventoryTab"/>.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class RunMenuNotesAndLayoutTest
{
	/// <summary>Worn gear and a two-handed weapon's second hand leave no gap in the pack: it shows what is carried and what still fits.</summary>
	[TestCase]
	public async Task ThePackShowsWhatIsCarriedAndTheRoomLeft()
	{
		using ISceneRunner runner = TestFactories.LoadCombatHarness();
		var hero = (await TestFactories.SettleCombatHarness(runner)).Player;
		var menu = TestFactories.AddRunMenu();
		menu.Open(hero, RunMenuPage.Inventory);
		try
		{
			foreach (string style in new[] { "adventurer", "reinforced", "expedition" })
			{
				var pack = TestFactories.Load<Backpack>($"res://scenes/items/backpacks/backpack_{style}.tres");
				if (pack.Capacity > hero.Inventory.Capacity) AssertBool(hero.InventoryController.PickupItem(ItemFactory.Create(pack))).IsTrue();
				await TestFactories.AwaitPhysicsFrames(runner, 3);
				ItemListView list = menu.InventoryTab.List;
				int free = pack.Capacity - hero.Inventory.Items.Count;
				AssertString(list.CountLabel.Text).IsEqual($"{free} free");
				AssertInt(list.Panels.Count(panel => panel.Slot == null)).IsEqual(free);
				AssertBool(list.Panels.Any(panel => panel.Slot != null && hero.Inventory.IsEquipped(panel.Slot))).IsFalse();
			}
		}
		finally
		{
			menu.Close();
			menu.QueueFree();
		}
	}

	[TestCase]
	public async Task OpenInventorySwitchesShortcutHintsWithInputDevice()
	{
		using ISceneRunner runner = TestFactories.LoadCombatHarness();
		CombatHarness harness = await TestFactories.SettleCombatHarness(runner, 3);
		var menu = TestFactories.AddRunMenu();
		menu.Open(harness.Player, RunMenuPage.Inventory);
		try
		{
			menu._Input(new InputEventJoypadButton { ButtonIndex = JoyButton.A, Pressed = true });
			AssertString(menu.NextKey.Texture.ResourcePath).EndsWith("xbox_rb.svg");
			AssertString(menu.CloseButton.Hint.ActionBinding).IsEqual("ui_cancel");
			AssertBool(menu.CloseButton.Hint.UseGamepad).IsTrue();
			ItemCard card = menu.InventoryTab.Card;
			menu.InventoryTab.MainHandSlot.FocusSlot();
			AssertBool(card.FirstButton.Hint.UseGamepad && card.Eye.Hint.UseGamepad).IsTrue();
			AssertString(card.FirstButton.Hint.ActionBinding).IsEqual("ui_accept");

			menu._Input(new InputEventKey { PhysicalKeycode = Key.Q, Pressed = true });
			AssertString(menu.NextKey.Texture.ResourcePath).EndsWith("keyboard_e.svg");
			AssertBool(card.FirstButton.Hint.UseGamepad || card.Eye.Hint.UseGamepad).IsFalse();
			AssertString(card.FirstButton.Hint.Texture.ResourcePath).EndsWith("keyboard_space.svg");
			AssertString(menu.CloseButton.Hint.ActionBinding).IsEqual("pause");
		}
		finally
		{
			menu.Close();
			menu.QueueFree();
		}
	}

	[TestCase]
	public async Task TheInventoryScrollsToTheLastItemWithoutMovingAnythingElse()
	{
		using ISceneRunner runner = TestFactories.LoadCombatHarness();
		CombatHarness harness = await TestFactories.SettleCombatHarness(runner, 3);
		var menu = TestFactories.AddRunMenu();
		try
		{
			var inventory = harness.Player.Inventory;
			// The headless runner can be tall enough to show the entire extended pack.
			menu.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
			menu.Size = new Vector2(1920, 1080);
			inventory.Pack = new Backpack { Capacity = 33 };
			TestFactories.Tool<ItemSpawnTool>(runner.Scene()).FillBackpack(TestFactories.Load<Item>("res://scenes/items/weapons/longsword.tres"));
			menu.Open(harness.Player, RunMenuPage.Inventory);
			InventoryTab tab = menu.InventoryTab;
			await TestFactories.AwaitPhysicsFrames(runner, 3);
			ItemListView list = tab.List;
			AssertString(list.CountLabel.Text).IsEqual("Full");
			Vector2 button = tab.Card.Actions.GlobalPosition;
			Vector2 start = list.Panel(9).GetGlobalRect().GetCenter();
			list._Input(new InputEventScreenTouch { Index = 0, Position = start, Pressed = true });
			Vector2 end = start - new Vector2(0, 120);
			list._Input(new InputEventScreenDrag { Index = 0, Position = end });
			list._Input(new InputEventScreenTouch { Index = 0, Position = end, Pressed = false });
			AssertInt(list.Scroll.ScrollVertical).OverrideFailureMessage(
				$"Swipe from {start} did not move {list.Grid.GetGlobalRect()} in {list.Scroll.GetGlobalRect()}").IsGreater(0);

			ItemSlotPanel last = list.Panels.Last(panel => panel.Slot != null);
			Item sword = last.Slot.Item;
			last.FocusSlot();
			await TestFactories.AwaitPhysicsFrames(runner, 3);
			AssertBool(list.Scroll.GetGlobalRect().Encloses(last.GetGlobalRect())).IsTrue();
			AssertBool(tab.Card.Actions.GlobalPosition.IsEqualApprox(button)).IsTrue();

			// A click on a niche only selects; the button equips.
			last.EmitSignal(ItemSlotPanel.SignalName.ItemSelected, last);
			AssertObject(inventory.EquippedWeapon).IsNotSame(sword);
			tab.Card.FirstButton.EmitSignal(BaseButton.SignalName.Pressed);
			AssertObject(inventory.EquippedWeapon).IsSame(sword);
			AssertObject(tab.SelectedEntry.Item).IsSame(sword);
		}
		finally
		{
			menu.Close();
			menu.QueueFree();
		}
	}

	/// <summary>
	/// Destroying asks first: backing out or moving to another item keeps the item, and only a second press destroys it,
	/// leaving nothing on the floor and paying nothing. Worn gear offers no such button.
	/// </summary>
	[TestCase]
	public async Task DestroyingAnItemTakesASecondPress()
	{
		using ISceneRunner runner = TestFactories.LoadCombatHarness();
		CombatHarness harness = await TestFactories.SettleCombatHarness(runner, 3);
		RunMenu menu = TestFactories.AddRunMenu();
		Player player = harness.Player;
		try
		{
			var definition = TestFactories.Load<Item>("res://scenes/items/weapons/longsword.tres");
			Item[] swords = [ItemFactory.Create(definition), ItemFactory.Create(definition)];
			foreach (Item sword in swords) AssertBool(player.InventoryController.PickupItem(sword)).IsTrue();
			menu.Open(player, RunMenuPage.Inventory);
			InventoryTab tab = menu.InventoryTab;
			ItemSlotPanel PanelOf(Item item) => tab.List.Panels.Append(tab.MainHandSlot).Single(panel => panel.Slot?.Item == item);
			bool Carried(Item item) => player.Inventory.Items.Any(entry => entry.Item == item);
			string[] Labels() => [.. tab.Prompts.Select(prompt => prompt.Label)];
			int gold = player.Stats.Gold;
			int lying = runner.Scene().GetTree().GetNodesInGroup(LootableItem.Group).Count;

			PanelOf(swords[0]).FocusSlot();
			string[] offered = Labels();
			AssertArray(offered).Contains("Drop", "Destroy");
			tab.Invoke("menu_destroy");
			AssertArray(Labels()).Contains("Destroy It?").NotContains("Destroy");
			AssertBool(tab.Cancel()).IsTrue();
			AssertArray(Labels()).ContainsExactly(offered);

			tab.Invoke("menu_destroy");
			PanelOf(swords[1]).FocusSlot();
			tab.Invoke("menu_destroy");
			AssertBool(Carried(swords[0]) && Carried(swords[1])).IsTrue();
			var delete = new InputEventKey { PhysicalKeycode = Key.Backspace, Pressed = true };
			menu._UnhandledInput(delete);
			AssertBool(Carried(swords[1])).IsFalse();
			AssertBool(Carried(swords[0])).IsTrue();
			AssertInt(player.Stats.Gold).IsEqual(gold);
			AssertInt(runner.Scene().GetTree().GetNodesInGroup(LootableItem.Group).Count).IsEqual(lying);

			InventoryItemSlot worn = player.Inventory.Items.Single(entry => entry.Item == swords[0]);
			AssertBool(player.InventoryController.TryEquip(worn).Success).IsTrue();
			PanelOf(swords[0]).FocusSlot();
			AssertArray(Labels()).NotContains("Destroy");
		}
		finally
		{
			menu.Close();
			menu.QueueFree();
		}
	}

	/// <summary>
	/// The accept press after breaking a wand only looks at the crystal it left; the next one sockets it. The worn wand's
	/// crystal shows the wand's curse, and no longer once it is lifted.
	/// </summary>
	[TestCase]
	public async Task ABrokenWandsCrystalIsLookedAtBeforeItIsSocketed()
	{
		using ISceneRunner runner = TestFactories.LoadCombatHarness();
		CombatHarness harness = await TestFactories.SettleCombatHarness(runner, 3);
		RunMenu menu = TestFactories.AddRunMenu();
		Player player = harness.Player;
		try
		{
			var definition = TestFactories.Load<MagicStaff>("res://scenes/items/weapons/wand.tres");
			var worn = (MagicStaff)ItemFactory.Create(definition);
			var spare = (MagicStaff)ItemFactory.Create(definition);
			spare.Crystal = TestFactories.Load<SpellCrystal>("res://scenes/items/crystals/crystal_tremor.tres");
			SpellCrystal before = worn.Crystal;
			TestFactories.EquipItem(player, worn, EquipmentSlot.WeaponHand);
			AssertBool(player.InventoryController.PickupItem(spare)).IsTrue();
			menu.Open(player, RunMenuPage.Inventory);
			InventoryTab tab = menu.InventoryTab;

			tab.List.Panels.Single(panel => panel.Slot?.Item == spare).FocusSlot();
			tab.Invoke("menu_destroy");
			tab.Invoke("menu_destroy");
			AssertObject(tab.SelectedEntry.Item).IsInstanceOf<SpellCrystal>();
			tab.Invoke("ui_accept");
			AssertObject(worn.Crystal).IsEqual(before);
			tab.Invoke("ui_accept");
			AssertObject(worn.Crystal).IsEqual(spare.Crystal);

			InventoryItemSlot wand = player.Inventory.Items.Single(entry => entry.Item == worn);
			bool ShowsCurse() => ((SpellCrystal)tab.LoadSlot.Slot.Item).IsCursed;
			var curse = TestFactories.Load<CurseProfile>("res://scenes/items/curse_profiles/backlash.tres");
			player.Inventory.ChangeItem<MagicStaff>(wand, staff => staff.Curse = curse);
			AssertBool(ShowsCurse()).IsTrue();
			player.Inventory.ChangeItem<MagicStaff>(wand, staff => staff.LiftCurse());
			AssertBool(ShowsCurse()).IsFalse();
		}
		finally
		{
			menu.Close();
			menu.QueueFree();
		}
	}

	[TestCase]
	public async Task NotesTabSitsBetweenInventoryAndSystemAndDisplaysRunLogs()
	{
		GameLog.ResetToDefaults();
		GameLog.IsConsoleSinkEnabled = false;
		GameLog.Player("You reached [b]floor level 2[/b]", LogSeverity.Info);

		using ISceneRunner runner = TestFactories.LoadCombatHarness();
		CombatHarness harness = await TestFactories.SettleCombatHarness(runner, 3);
		RunMenu menu = TestFactories.AddRunMenu();
		try
		{
			// The run's own tabs; a keeper's Buy and Sell tabs show only while trading.
			var strip = menu.TabStrip;
			var shown = Enumerable.Range(0, strip.TabCount).Where(i => !strip.IsTabHidden(i)).Select(strip.GetTabTitle).ToArray();
			AssertArray(shown).ContainsExactly("Hero", "Inventory", "Notes", "Bestiary", "System");

			menu.Open(harness.Player, RunMenuPage.Notes);
			var notes = (NotesTab)menu.NotesTab;
			await TestFactories.AwaitPhysicsFrames(runner, 2);

			AssertInt((int)menu.Page.Value).IsEqual((int)RunMenuPage.Notes);
			AssertBool(notes.Entries.GetChildren().OfType<RichTextLabel>().Any(r => r.GetParsedText().Contains("floor level 2"))).IsTrue();

			GameLog.Player("Ugh — that [b]Crisp Red Apple[/b] was tainted!", LogSeverity.Warning);
			await TestFactories.AwaitPhysicsFrames(runner, 1);
			AssertBool(notes.Entries.GetChildren().OfType<RichTextLabel>().Any(r => r.GetParsedText().Contains("tainted"))).IsTrue();
		}
		finally
		{
			menu.Close();
			GameLog.ResetToDefaults();
		}
	}

	[TestCase]
	public async Task ALongNameAndManyBonusesStayInsideTheItemBox()
	{
		using ISceneRunner runner = TestFactories.LoadCombatHarness();
		CombatHarness harness = await TestFactories.SettleCombatHarness(runner, 3);
		RunMenu menu = TestFactories.AddRunMenu();
		try
		{
			var shortSword = (Weapon)ItemFactory.Create(TestFactories.Load<Item>("res://scenes/items/weapons/longsword.tres"));

			var longStaff = (Weapon)ItemFactory.Create(TestFactories.Load<Item>("res://scenes/items/weapons/longsword.tres"));
			longStaff.Quality = ItemQuality.Rare;
			(longStaff.RequiredStrength, longStaff.RequiredDexterity) = (90, 90);
			longStaff.Affixes =
			[
				new RolledAffix { Kind = AffixKind.Prefix, NameFragment = "Sharp Archmage Astral" },
				new RolledAffix { Kind = AffixKind.Suffix, NameFragment = "of Brimstone and Eternal Destruction",
					Modifiers = [.. Enum.GetValues<StatType>().Select(stat => new StatModifier { Stat = stat, Value = 1 })] },
			];
			longStaff.AttributesKnown = true;
			longStaff.CurseStatusKnown = true;
			longStaff.IsBargain = true;
			longStaff.Curse = TestFactories.Load<CurseProfile>("res://scenes/items/curse_profiles/backlash.tres");

			AssertBool(harness.Player.Inventory.TryAdd(shortSword).Success).IsTrue();
			AssertBool(harness.Player.Inventory.TryAdd(longStaff).Success).IsTrue();
			// Told as a comparison with what the hero holds, one as wide as "Very slow → Very fast".
			var crossbow = (Weapon)ItemFactory.Create(TestFactories.Load<Item>("res://scenes/items/weapons/crossbow_spiked.tres"));
			crossbow.Affixes = longStaff.Affixes;
			crossbow.AttributesKnown = true;
			(crossbow.DamageMin, crossbow.DamageMax) = (10000, 20000);
			AssertBool(harness.Player.Inventory.TryAdd(crossbow).Success).IsTrue();

			menu.Open(harness.Player, RunMenuPage.Inventory);
			var pack = menu.InventoryTab;
			ItemCard card = pack.Card;

			ItemSlotPanel SlotFor(Item item) => pack.List.Panels.First(p => p.Slot?.Item == item);

			SlotFor(shortSword).FocusSlot();
			await TestFactories.AwaitPhysicsFrames(runner, 2);
			Rect2 frame = card.Frame.GetGlobalRect(), actions = card.Actions.GetGlobalRect(), list = pack.List.GetGlobalRect();

			SlotFor(longStaff).FocusSlot();
			await TestFactories.AwaitPhysicsFrames(runner, 2);
			AssertObject(card.Frame.GetGlobalRect()).IsEqual(frame);
			AssertObject(card.Actions.GetGlobalRect()).IsEqual(actions);
			AssertObject(pack.List.GetGlobalRect()).IsEqual(list);
			AssertBool(frame.Encloses(card.NameLabel.GetGlobalRect())).IsTrue();
			AssertBool(card.CurseRibbon.IsVisibleInTree() && card.CurseBar.IsVisibleInTree()).IsTrue();

			// What is missing stands below the type, inside the frame and clear of the details.
			Rect2 need = card.NeedLabel.GetGlobalRect();
			AssertBool(frame.Encloses(need) && !need.Intersects(card.KindLabel.GetGlobalRect()) && !need.Intersects(card.Details.GetGlobalRect()))
				.OverrideFailureMessage($"Need {need}, type {card.KindLabel.GetGlobalRect()}, details {card.Details.GetGlobalRect()}, frame {frame}").IsTrue();

			// What the box says is taller than the box, so it scrolls by itself after a pause.
			AutoScrollViewport details = card.Details;
			AssertInt(details.ScrollVertical).IsEqual(0);
			details._Process(2.0);
			details._Process(1.0);
			int moved = details.ScrollVertical;
			AssertInt(moved).IsGreater(0);

			// The wheel takes over, and the text stays where the player left it until the next item.
			// The harness's own panel covers the box and would take the wheel.
			harness.Visible = false;
			foreach (bool pressed in new[] { true, false })
				details.GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.WheelUp, Pressed = pressed, Factor = 1, Position = details.GetGlobalRect().GetCenter() }, true);
			int left = details.ScrollVertical;
			AssertInt(left).IsLess(moved);
			details._Process(2.0);
			details._Process(1.0);
			AssertInt(details.ScrollVertical).IsEqual(left);
			SlotFor(shortSword).FocusSlot();
			SlotFor(longStaff).FocusSlot();
			AssertInt(details.ScrollVertical).IsEqual(0);

			// On a touchscreen the text waits for the swipe, unless the player walks the niches with keys.
			Input.EmulateTouchFromMouse = true;
			await TestFactories.AwaitPhysicsFrames(runner, 2);
			KeyBinding.TrackInput(new InputEventScreenTouch { Pressed = true });
			details.ResetScroll();
			details._Process(2.0);
			AssertInt(details.ScrollVertical).IsEqual(0);
			KeyBinding.TrackInput(new InputEventKey { Pressed = true });
			details._Process(2.0);
			AssertInt(details.ScrollVertical).IsGreater(0);

			// The narrowest box a screen leaves still holds a comparison and the scroll bar.
			SlotFor(crossbow).FocusSlot();
			card.Size = new Vector2(428, card.Size.Y);
			card.Arrange(0);
			card.ShowItem(crossbow, harness.Player);
			await TestFactories.AwaitPhysicsFrames(runner, 2);
			AssertBool(details.GetVScrollBar().IsVisibleInTree()).IsTrue();
			AssertBool(card.Info.GetGlobalRect().Encloses(details.GetGlobalRect())).OverrideFailureMessage(
				$"Details {details.GetGlobalRect()} leave their room {card.Info.GetGlobalRect()}").IsTrue();
		}
		finally
		{
			Input.EmulateTouchFromMouse = false;
			menu.Close();
		}
	}

	[TestCase]
	public async Task RunNotesPersistAcrossSaveAndReload()
	{
		using var saves = new ScratchSaves();
		GameSession.Instance.BeginRun(1, "barbarian", 4242);

		using ISceneRunner runner = TestFactories.LoadScene("res://scenes/main/main.tscn");
		await TestFactories.AwaitPhysicsFrames(runner, 4);

		var player = runner.Scene().GetTree().GetNodesInGroup("player").OfType<Player>().First();
		var ring = (EquipableItem)ItemFactory.Create(TestFactories.Load<Item>("res://scenes/items/jewelry/ring/ring_strength_1.tres"));
		ring.Curse = TestFactories.Load<CurseProfile>("res://scenes/items/curse_profiles/blight.tres");
		ring.CurseStatusKnown = false;
		string disguise = ItemIdentity.ResolveDisplayName(ring);
		AssertBool(player.InventoryController.PickupItem(ring)).IsTrue();
		var slot = player.Inventory.Items.Single(entry => entry.Item == ring);
		AssertBool(player.InventoryController.TryEquip(slot, EquipmentSlot.LeftRing).Success).IsTrue();
		string learned = ItemIdentity.ResolveDisplayName(ring);
		AssertBool(disguise.Contains("Strength") || disguise.Contains("Cursed")).IsFalse();
		AssertString(learned).Contains("Cursed Ring of Strength");
		await TestFactories.AwaitPhysicsFrames(runner, 2);

		GameLog.Player("Ugh — that [b]Crisp Red Apple[/b] was tainted!", LogSeverity.Warning);
		GameLog.Player("You feel very sick and nauseous.", LogSeverity.Warning);
		GameSession.Instance.Notification((int)Node.NotificationWMCloseRequest);

		SaveGame saved = SaveService.Load(1);
		AssertObject(saved).IsNotNull();
		var messages = saved.Notes.Select(note => note.Message).ToList();
		int worn = messages.IndexOf($"Put on [b]{disguise}[/b]");
		AssertBool(worn >= 0).IsTrue();
		AssertString(messages[worn + 1]).IsEqual($"[b]{disguise}[/b] is [b]{learned}[/b]");
		AssertString(messages[worn + 2]).Contains("Blight");
		AssertInt(messages.Count(message => message.Contains($"is [b]{learned}[/b]"))).IsEqual(1);
		AssertBool(saved.Notes.Any(n => n.Message == "You reached [b]floor level 1[/b]")).IsTrue();
		AssertBool(saved.Notes.Any(n => n.Message == "Ugh — that [b]Crisp Red Apple[/b] was tainted!"
			&& n.Severity == (int)LogSeverity.Warning)).IsTrue();
		AssertBool(saved.Notes.Any(n => n.Message == "You feel very sick and nauseous.")).IsTrue();

		SaveGame roundTripped = SaveService.DeserializeCurrentVersion(JsonSerializer.Serialize(saved));
		GameLog.ClearPlayerHistory();
		GameLog.RestorePlayerHistory(roundTripped.Notes.Select(n =>
			new LogEntry(LogChannel.Player, n.Message, (LogSeverity)n.Severity, LogCategory.General)));

		RunMenu menu = TestFactories.AddRunMenu();
		try
		{
			menu.Open(player, RunMenuPage.Notes);
			var notes = (NotesTab)menu.NotesTab;
			await TestFactories.AwaitPhysicsFrames(runner, 2);
			string[] shown = notes.Entries.GetChildren().OfType<RichTextLabel>().Select(r => r.GetParsedText()).ToArray();
			AssertBool(shown.Any(t => t.Contains("floor level 1"))).IsTrue();
			AssertBool(shown.Any(t => t.Contains("tainted"))).IsTrue();
			AssertBool(shown.Any(t => t.Contains("very sick and nauseous"))).IsTrue();
		}
		finally
		{
			menu.Close();
		}
	}

	[TestCase]
	public async Task NotesTabOverflowAutomaticallyShowsNewestAndAllowsScrolling()
	{
		GameLog.ResetToDefaults();
		GameLog.IsConsoleSinkEnabled = false;
		for (int i = 1; i <= 60; i++)
		{
			GameLog.Player($"Log entry #{i}: explored a long winding stone passage.", LogSeverity.Info);
		}

		using ISceneRunner runner = TestFactories.LoadCombatHarness();
		CombatHarness harness = await TestFactories.SettleCombatHarness(runner, 3);
		RunMenu menu = TestFactories.AddRunMenu();
		try
		{
			menu.Open(harness.Player, RunMenuPage.Notes);
			var notes = (NotesTab)menu.NotesTab;
			await TestFactories.AwaitPhysicsFrames(runner, 3);

			VScrollBar bar = notes.Scroll.GetVScrollBar();
			int expectedMax = Mathf.Max(0, Mathf.CeilToInt(bar.MaxValue - bar.Page));
			AssertInt(expectedMax).IsGreater(0);
			AssertInt(notes.Scroll.ScrollVertical).IsBetween(expectedMax - 4, expectedMax);

			// Simulate pressing Page Up to scroll up and confirm position moves cleanly away from bottom.
			notes._UnhandledInput(new InputEventAction { Action = "ui_page_up", Pressed = true });
			await TestFactories.AwaitPhysicsFrames(runner, 1);
			int scrolledUp = notes.Scroll.ScrollVertical;
			AssertInt(scrolledUp).IsLess(expectedMax);

			// Emitting a new message brings the newest entry back into view at the bottom.
			GameLog.Player("You spotted a secret doorway!", LogSeverity.Discovery);
			await TestFactories.AwaitPhysicsFrames(runner, 3);
			int updatedMax = Mathf.Max(0, Mathf.CeilToInt(bar.MaxValue - bar.Page));
			AssertInt(notes.Scroll.ScrollVertical).IsBetween(updatedMax - 4, updatedMax);
		}
		finally
		{
			menu.Close();
			GameLog.ResetToDefaults();
		}
	}
}