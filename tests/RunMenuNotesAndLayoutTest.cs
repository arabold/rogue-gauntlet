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
/// Verifies the RunMenu tab order (<c>Inventory</c>, <c>Notes</c>, <c>Bestiary</c>, <c>System</c>), live and
/// historical log playback in <see cref="NotesTab"/>, and fixed-size auto-scrolling layout for long item
/// titles and multi-line item details in <see cref="InventoryTab"/>.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class RunMenuNotesAndLayoutTest
{
	[TestCase]
	public async Task LargerBackpacksGrowTheListAndShowTheWornPack()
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
				AssertInt(menu.InventoryTab.List.Grid.GetChildCount()).IsEqual(pack.Capacity);
				AssertObject(menu.InventoryTab.PackIcon.Preview.Scene).IsEqual(pack.Scene);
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
		var quick = menu.InventoryTab.QuickRow.GetChildren().OfType<ActionContainer>().First().Shortcut;
		try
		{
			menu._Input(new InputEventJoypadButton { ButtonIndex = JoyButton.A, Pressed = true });
			AssertString(menu.NextKey.Texture.ResourcePath).EndsWith("xbox_rb.svg");
			AssertBool(quick.Visible).IsFalse();
			AssertString(menu.CloseButton.Hint.ActionBinding).IsEqual("ui_cancel");
			AssertBool(menu.CloseButton.Hint.UseGamepad).IsTrue();
			menu.InventoryTab.List.Panel(0).FocusSlot();
			var primary = menu.InventoryTab.Inspector.Actions.GetChild<ShortcutButton>(0);
			AssertBool(primary.Hint.UseGamepad).IsTrue();
			AssertString(primary.Hint.ActionBinding).IsEqual("ui_accept");

			menu._Input(new InputEventKey { PhysicalKeycode = Key.Q, Pressed = true });
			AssertString(menu.NextKey.Texture.ResourcePath).EndsWith("keyboard_e.svg");
			AssertBool(quick.UseGamepad).IsFalse();
			AssertBool(primary.Hint.UseGamepad).IsFalse();
			AssertString(primary.Hint.Texture.ResourcePath).EndsWith("keyboard_space.svg");
			AssertString(menu.CloseButton.Hint.ActionBinding).IsEqual("pause");
		}
		finally
		{
			menu.Close();
			menu.QueueFree();
		}
	}

	[TestCase]
	public async Task InventoryOpensOnHeroAndScrollsToTheLastItemWithoutMovingQuickSlots()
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
			inventory.Pack = new Backpack { Capacity = 34 }; // Leave a spare slot beside the final item.
			menu.Open(harness.Player, RunMenuPage.Inventory);
			InventoryTab tab = menu.InventoryTab;
			await TestFactories.AwaitPhysicsFrames(runner, 3);
			AssertBool(tab.HeroView.IsVisibleInTree()).IsTrue();
			object source = new();
			harness.Player.Stats.AddModifiers(source, [
				new StatModifier { Stat = StatType.FireResistance, Value = .15f },
				new StatModifier { Stat = StatType.AirResistance, Value = -.1f }
			]);
			string Resistance(DamageElement element) => tab.Resistances.Single(readout => readout.Element == element).ValueLabel.Text;
			AssertString(Resistance(DamageElement.Fire)).IsEqual("+15%");
			tab.Invoke("menu_alternate");
			AssertBool(tab.Effects.IsVisibleInTree()).IsTrue();
			AssertString(tab.EffectLines.GetParsedText()).Contains("Fire Resistance");
			AssertBool(tab.Cancel()).IsTrue();
			AssertString(Resistance(DamageElement.Water)).IsEqual("0%");
			AssertString(Resistance(DamageElement.Earth)).IsEqual("0%");
			AssertString(Resistance(DamageElement.Air)).IsEqual("-10%");
			harness.Player.Stats.RemoveModifiersFrom(source);
			AssertString(Resistance(DamageElement.Fire)).IsEqual("0%");
			Vector2 quick = tab.QuickRow.GlobalPosition;
			ItemListView list = tab.List;
			Vector2 start = list.Panel(11).GetGlobalRect().GetCenter();
			list._Input(new InputEventScreenTouch { Index = 0, Position = start, Pressed = true });
			Vector2 end = start - new Vector2(0, 120);
			list._Input(new InputEventScreenDrag { Index = 0, Position = end });
			list._Input(new InputEventScreenTouch { Index = 0, Position = end, Pressed = false });
			AssertInt(list.Scroll.ScrollVertical).OverrideFailureMessage(
				$"Swipe from {start} did not move {list.Grid.GetGlobalRect()} in {list.Scroll.GetGlobalRect()}").IsGreater(0);
			AssertBool(tab.HeroView.IsVisibleInTree()).IsTrue();

			var last = list.Panel(32);
			last.FocusSlot();
			await TestFactories.AwaitPhysicsFrames(runner, 3);
			AssertBool(tab.Inspector.IsVisibleInTree()).IsTrue();
			AssertBool(list.Scroll.GetGlobalRect().Encloses(last.GetGlobalRect())).IsTrue();
			AssertBool(tab.QuickRow.GlobalPosition.IsEqualApprox(quick)).IsTrue();
			AssertBool(menu.ActionMenu.Visible).IsFalse();

			Button ButtonFor(string text) => tab.Inspector.Actions.GetChildren().OfType<Button>().First(b => b.Visible && b.Text == text);
			ButtonFor("Equip").EmitSignal(Button.SignalName.Pressed);
			AssertObject(inventory.EquippedWeapon).IsSame(last.Slot.Item);
			Click(last);
			AssertBool(tab.HeroView.IsVisibleInTree()).IsTrue();
			Click(last);
			AssertBool(tab.Inspector.IsVisibleInTree()).IsTrue();
			Click(list.Panel(33));

			// A press reaches the list and the tab, children before parents, before the niche reports the click.
			void Click(ItemSlotPanel panel)
			{
				var press = new InputEventMouseButton { Pressed = true, ButtonIndex = MouseButton.Left };
				list._Input(press);
				tab._Input(press);
				panel.FocusSlot();
				panel.EmitSignal(ItemSlotPanel.SignalName.ItemSelected, panel);
			}
			AssertBool(tab.HeroView.IsVisibleInTree()).IsTrue();
			AssertBool(tab.Inspector.IsVisibleInTree()).IsFalse();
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
			ItemSlotPanel PanelOf(Item item) => tab.List.Panels.Single(panel => panel.Slot?.Item == item);
			bool Carried(Item item) => player.Inventory.Items.Any(entry => entry.Item == item);
			string[] Labels() => [.. tab.Prompts.Select(prompt => prompt.Label)];
			int gold = player.Stats.Gold;
			int lying = runner.Scene().GetTree().GetNodesInGroup(LootableItem.Group).Count;

			PanelOf(swords[0]).FocusSlot();
			string[] offered = Labels();
			AssertArray(offered).Contains("Drop", "Destroy");
			tab.Invoke("menu_destroy");
			AssertArray(Labels()).ContainsExactly("Confirm?");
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
			AssertArray(shown).ContainsExactly("Inventory", "Notes", "Bestiary", "System");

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
	public async Task LongItemTitleAndDetailsDoNotResizeColumnsOrPushPreviewAndScrollOverTime()
	{
		using ISceneRunner runner = TestFactories.LoadCombatHarness();
		CombatHarness harness = await TestFactories.SettleCombatHarness(runner, 3);
		RunMenu menu = TestFactories.AddRunMenu();
		try
		{
			var shortSword = (Weapon)ItemFactory.Create(TestFactories.Load<Item>("res://scenes/items/weapons/longsword.tres"));

			var longStaff = (Weapon)ItemFactory.Create(TestFactories.Load<Item>("res://scenes/items/weapons/longsword.tres"));
			longStaff.Quality = ItemQuality.Rare;
			longStaff.Affixes =
			[
				new RolledAffix { Kind = AffixKind.Prefix, NameFragment = "Sharp Archmage Astral" },
				new RolledAffix { Kind = AffixKind.Suffix, NameFragment = "of Brimstone and Eternal Destruction" },
			];
			longStaff.AttributesKnown = true;
			longStaff.CurseStatusKnown = true;
			longStaff.IsBargain = true;
			longStaff.Curse = TestFactories.Load<CurseProfile>("res://scenes/items/curse_profiles/backlash.tres");

			AssertBool(harness.Player.Inventory.TryAdd(shortSword).Success).IsTrue();
			AssertBool(harness.Player.Inventory.TryAdd(longStaff).Success).IsTrue();

			menu.Open(harness.Player, RunMenuPage.Inventory);
			var pack = menu.InventoryTab;
			var itemsColumn = pack.GetNode<Control>("Columns/Items");
			var infoBox = pack.GetNode<Control>("Columns/Selected/Info");
			var nameRow = pack.GetNode<Control>("Columns/Selected/Info/NameClip/Name");
			var nameClip = pack.GetNode<AutoScrollViewport>("Columns/Selected/Info/NameClip");
			var detailsClip = pack.GetNode<AutoScrollViewport>("Columns/Selected/Info/DetailsClip");

			ItemSlotPanel SlotFor(Item item) => pack.List.Panels.First(p => p.Slot?.Item == item);

			SlotFor(shortSword).FocusSlot();
			await TestFactories.AwaitPhysicsFrames(runner, 2);
			float baselineItemsWidth = itemsColumn.Size.X;
			float baselineItemsPosX = itemsColumn.Position.X;
			float baselineInfoHeight = infoBox.Size.Y;

			SlotFor(longStaff).FocusSlot();
			await TestFactories.AwaitPhysicsFrames(runner, 2);
			AssertFloat(itemsColumn.Size.X).IsEqualApprox(baselineItemsWidth, 1f);
			AssertFloat(itemsColumn.Position.X).IsEqualApprox(baselineItemsPosX, 1f);
			AssertFloat(infoBox.Size.Y).IsEqualApprox(baselineInfoHeight, 1f);
			AssertBool(nameClip.ClipContents).IsTrue();
			AssertBool(detailsClip.ClipContents).IsTrue();

			// Advance past the edge pause so horizontal title scroll and vertical details scroll both move cleanly.
			nameClip._Process(2.0);
			detailsClip._Process(2.0);
			AssertFloat(nameRow.Position.X).IsLess(0f);
			AssertFloat(pack.Inspector.Details.Position.Y).IsLess(0f);
		}
		finally
		{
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

	private sealed class ScratchSaves : IDisposable
	{
		private readonly string _previous = SaveService.SaveDirectory;
		private readonly string _directory = $"user://test-notes-saves-{Guid.NewGuid():N}";

		public ScratchSaves() => SaveService.SaveDirectory = _directory;

		public void Dispose()
		{
			GameSession.Instance?.ClearSession();
			GameLog.ResetToDefaults();
			((SceneTree)Engine.GetMainLoop()).Paused = false;
			SaveService.SaveDirectory = _previous;
			string path = ProjectSettings.GlobalizePath(_directory);
			if (Directory.Exists(path)) Directory.Delete(path, true);
		}
	}
}