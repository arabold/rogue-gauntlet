namespace RogueGauntlet.Tests;

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// A run saves when its hero arrives on a floor and when the player leaves the game. The hero's death replaces the save
/// with a record of the fallen run: the game shows it on the death screen, and the menu shows it again instead of
/// continuing the run. Saves go to a scratch folder, never the real slots.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class RunLifecycleTest
{
	private const string MainScene = "res://scenes/main/main.tscn";
	private const int Slot = 1;
	private const ulong Seed = 4242;

	/// <summary>
	/// The first floor saves on arrival, and closing the window saves the run as it stands, even mid-action. Death then
	/// overwrites the save with the fallen run's record, which closing the window no longer replaces, and the game
	/// pauses under the death screen reporting it.
	/// </summary>
	[TestCase]
	public async Task RunSavesUntilDeathRecordsItAndShowsTheDeathScreen()
	{
		using var saves = new ScratchSaves();
		GameSession.Instance.BeginRun(Slot, "barbarian", Seed);
		using ISceneRunner runner = TestFactories.LoadScene(MainScene);
		await TestFactories.AwaitPhysicsFrames(runner, 5);
		var main = (Main)runner.Scene();

		SaveGame arrival = SaveService.Load(Slot);
		AssertObject(arrival).OverrideFailureMessage("The first floor wrote no save").IsNotNull();
		AssertObject(arrival.Outcome).IsEqual(RunOutcome.InProgress);
		AssertInt((int)arrival.DungeonDepth).IsEqual(1);

		Player player = main.GetTree().GetNodesInGroup("player").OfType<Player>().Single();
		RunMenu menu = main.GetNode<RunMenu>("RunMenu");
		menu.Notification((int)Node.NotificationWMGoBackRequest);
		AssertBool(menu.Page == RunMenuPage.System && main.GetTree().Paused).IsTrue();
		menu.CloseButton.EmitSignal(BaseButton.SignalName.Pressed);
		AssertBool(menu.IsOpen || main.GetTree().Paused).IsFalse();

		player.Stats.Gold = 77;
		player.ActionGate.TryAcquire(ActorActionKind.PrimaryAttack, ActorActionPhase.WindUp, _ => { }, out _);
		AssertBool(player.ActionGate.IsBusy).IsTrue();
		GameSession.Instance.Notification((int)Node.NotificationWMCloseRequest);
		SaveGame closed = SaveService.Load(Slot);
		AssertObject(closed.Outcome).IsEqual(RunOutcome.InProgress);
		AssertInt(closed.Player.Stats.Gold).IsEqual(77);

		// Short waits; the delay still outlasts the near-death red's fade-in, as the authored one does.
		ScreenEffect nearDeath = main.ScreenEffects.HealthDrivers[0].Effect;
		main.ScreenEffects.HealthDrivers[0].ResponseTime = 0.05f;
		main.DeathScreen.FadeInSeconds = 0.1f;
		main.DeathScreenDelay = 0.2f;
		TestFactories.Tool<HeroTool>(main).Kill();

		SaveGame record = SaveService.Load(Slot);
		AssertObject(record.Outcome).IsEqual(RunOutcome.Died);
		AssertBool(record.Seed == Seed).IsTrue();
		AssertString(record.CharacterClassId).IsEqual("barbarian");
		AssertInt(record.Player.Stats.Gold).IsEqual(77);

		// Leaving the game after death cannot restore a playable save.
		GameSession.Instance.Notification((int)Node.NotificationWMCloseRequest);
		AssertObject(SaveService.Load(Slot).Outcome).IsEqual(RunOutcome.Died);

		DeathScreen screen = main.DeathScreen;
		await TestFactories.AwaitPhysicsUntil(runner, () => screen.Visible, 3);
		AssertBool(main.GetTree().Paused).IsTrue();
		AssertString(screen.EpitaphLabel.Text).IsEqual("Barbarian · Depth 1");
		AssertString(screen.GoldLabel.Text).IsEqual("77");
		AssertStatisticsShown(screen);

		// Under the screen the heartbeat stops while the near-death red holds.
		await TestFactories.AwaitPhysicsUntil(runner, () => nearDeath.Motion == 0, 3);
		AssertFloat(nearDeath.Intensity).IsEqual(1f);
	}

	/// <summary>The record opens on its summary, and its toggle button turns to the statistics and back.</summary>
	private static void AssertStatisticsShown(DeathScreen screen)
	{
		AssertBool(screen.Summary.Visible && screen.StatisticsButton.Visible && !screen.Statistics.Visible).IsTrue();
		screen.StatisticsButton.ButtonPressed = true;
		AssertBool(screen.Statistics.Visible && !screen.Summary.Visible).IsTrue();
		AssertBool(screen.GetRect().Encloses(screen.Frame.GetRect())).IsTrue();
		AssertInt(screen.CombatRows.GetChildCount()).IsGreater(0);
		AssertInt(screen.JourneyRows.GetChildCount()).IsGreater(0);
		screen.StatisticsButton.ButtonPressed = false;
		AssertBool(screen.Summary.Visible && !screen.Statistics.Visible).IsTrue();
	}

	/// <summary>
	/// On Depth 25 the Anchor Chamber replaces downward stairs behind the Horned Demon. The World-Anchor stays
	/// sealed until the Demon dies, then shattering it writes a non-resumable <see cref="RunOutcome.Won"/> record
	/// and opens the victory screen.
	/// </summary>
	[TestCase]
	public async Task ShatteringTheWorldAnchorRecordsVictoryAndShowsTheVictoryScreen()
	{
		using var saves = new ScratchSaves();
		GameSession.Instance.BeginRun(Slot, "knight", Seed, depth: 25);
		using ISceneRunner runner = TestFactories.LoadScene(MainScene);
		await TestFactories.AwaitPhysicsFrames(runner, 5);
		var main = (Main)runner.Scene();
		var level = main.GetNode<Level>("Level");
		var player = main.GetTree().GetNodesInGroup("player").OfType<Player>().Single();
		player.HurtBoxComponent.Invulnerable = true;

		AssertObject(level.Floor.Descent).IsNull();
		WorldAnchor anchor = level.Floor.WorldAnchor;
		AssertObject(anchor).IsNotNull();
		AssertObject(anchor.ClimaxVfx).IsNotNull();
		string gatekeeperId = level.Encounters?.GatekeeperId;
		AssertString(gatekeeperId).IsNotEmpty();
		AssertBool(level.Run.IsCleared(gatekeeperId)).IsFalse();

		var context = new ActorInteractionContext(player, Inventory: player.Inventory);
		InteractionOffer sealedOffer = anchor.Interactive.GetOffer(in context);
		AssertBool(sealedOffer.IsValid && sealedOffer.IsBlocked).IsTrue();
		AssertBool(anchor.Interactive.TryReserve(in sealedOffer, player, out InteractionReservation sealedReservation)).IsTrue();
		AssertObject(anchor.Interactive.TryCommit(in sealedReservation, in context)).IsEqual(InteractionCommitResult.TargetInvalidated);

		TestFactories.Tool<MonsterTool>(main).KillAll();
		await TestFactories.AwaitPhysicsUntil(runner, () => level.Run.IsCleared(gatekeeperId), 3);

		var plate = TestFactories.Load<Item>("res://scenes/items/armor/body/gilded_full_plate.tres");
		var helm = TestFactories.Load<Item>("res://scenes/items/armor/helmet/blacksteel_cathedral_helm.tres");
		player.Inventory.AddItem(plate);
		player.Inventory.AddItem(helm);
		player.Inventory.EquipAll();
		string wornChestName = player.Inventory.EquippedItems[EquipmentSlot.Chest]?.Item?.Name;
		string wornHeadName = player.Inventory.EquippedItems[EquipmentSlot.Head]?.Item?.Name;

		player.Stats.Gold = 123;
		main.PlayClosingCutsceneOnVictory = false;
		main.DeathScreen.FadeInSeconds = 0.1f;
		main.VictoryScreenDelay = 0.6f;

		InteractionOffer readyOffer = anchor.Interactive.GetOffer(in context);
		AssertBool(readyOffer.IsActionable).IsTrue();
		AssertBool(anchor.Interactive.TryReserve(in readyOffer, player, out InteractionReservation reservation)).IsTrue();
		AssertObject(anchor.Interactive.TryCommit(in reservation, in context)).IsEqual(InteractionCommitResult.Success);
		AssertBool(anchor.IsShattered).IsTrue();

		await TestFactories.AwaitPhysicsUntil(runner, () => anchor.ClimaxVfx.IsPlaying, 2);
		AssertBool(player.ActionGate.Disabled).IsTrue();
		AssertBool(player.InputComponent.DeviceEnabled).IsFalse();
		AssertBool(player.MovementComponent.IsPhysicsProcessing()).IsFalse();
		AssertBool(player.InputController.TryUseQuickSlot(0)).IsFalse();
		float stagedY = player.GlobalPosition.Y;
		await TestFactories.AwaitPhysicsFrames(runner, 10);
		AssertFloat(Mathf.Abs(player.GlobalPosition.Y - stagedY)).IsLess(0.01f);

		SaveGame record = SaveService.Load(Slot);
		AssertObject(record).IsNotNull();
		AssertObject(record.Outcome).IsEqual(RunOutcome.Won);
		AssertObject(GameSession.Instance.VictoryInventory).IsNotNull();
		AssertString(GameSession.Instance.VictoryInventory.EquippedItems[EquipmentSlot.Chest]?.Item?.Name).IsEqual(wornChestName);
		AssertString(GameSession.Instance.VictoryInventory.EquippedItems[EquipmentSlot.Head]?.Item?.Name).IsEqual(wornHeadName);
		AssertInt((int)record.DungeonDepth).IsEqual(25);
		AssertBool(record.Seed == Seed).IsTrue();
		AssertString(record.CharacterClassId).IsEqual("knight");
		AssertInt(record.Player.Stats.Gold).IsEqual(123);

		// Leaving or attempting to load a won run cannot overwrite or resume it.
		GameSession.Instance.Notification((int)Node.NotificationWMCloseRequest);
		AssertObject(SaveService.Load(Slot).Outcome).IsEqual(RunOutcome.Won);
		AssertBool(GameSession.Instance.IsRunOver).IsTrue();

		DeathScreen screen = main.DeathScreen;
		await TestFactories.AwaitPhysicsUntil(runner, () => screen.Visible, 3);
		AssertBool(main.GetTree().Paused).IsTrue();
		AssertString(screen.TitleLabel.Text).IsEqual("Victory");
		AssertString(screen.EpitaphLabel.Text).IsEqual("Knight · Depth 25");
		AssertString(screen.GoldLabel.Text).IsEqual("123");
		AssertStatisticsShown(screen);
		AssertString(screen.CauseLabel.Text).IsEqual("World-Anchor Shattered");

		GameSession.Instance.LoadGame(Slot);
		AssertBool(GameSession.Instance.IsRunOver).IsTrue();
	}

	/// <summary>
	/// Shattering the Depth 25 World-Anchor during a run hands off via <see cref="GameSession"/> into the Closing
	/// Dawn cutscene, opens the Victory Record when finished or skipped, and returns cleanly to the main menu.
	/// </summary>
	[TestCase]
	public async Task VictoryHandoffPlaysClosingDawnOpensVictoryRecordAndReturnsToMenu()
	{
		using var saves = new ScratchSaves();
		var sceneChanges = new System.Collections.Generic.List<string>();
		GameSession.Instance.SceneChangeOverride = path => sceneChanges.Add(path);

		GameSession.Instance.BeginRun(Slot, "rogue", Seed, depth: 25);
		using (ISceneRunner mainRunner = TestFactories.LoadScene(MainScene))
		{
			await TestFactories.AwaitPhysicsFrames(mainRunner, 5);
			var main = (Main)mainRunner.Scene();
			var level = main.GetNode<Level>("Level");
			var player = main.GetTree().GetNodesInGroup("player").OfType<Player>().Single();
			player.HurtBoxComponent.Invulnerable = true;

			string gatekeeperId = level.Encounters?.GatekeeperId;
			TestFactories.Tool<MonsterTool>(main).KillAll();
			await TestFactories.AwaitPhysicsUntil(mainRunner, () => level.Run.IsCleared(gatekeeperId), 3);

			var music = GameSession.Instance.GetNode<MusicController>("AudioController/MusicController");
			AssertString(music.CurrentContext).IsEqual("Exploration");
			main.VictoryScreenDelay = 0.05f;
			SoundCueProfile shatter = null;
			SignalBus.StorySoundEmittedEventHandler hear = (cue, _, _) => shatter = cue;
			SignalBus.Instance.StorySoundEmitted += hear;
			WorldAnchor anchor = level.Floor.WorldAnchor;
			var context = new ActorInteractionContext(player, Inventory: player.Inventory);
			InteractionOffer readyOffer = anchor.Interactive.GetOffer(in context);
			AssertBool(anchor.Interactive.TryReserve(in readyOffer, player, out InteractionReservation reservation)).IsTrue();
			AssertObject(anchor.Interactive.TryCommit(in reservation, in context)).IsEqual(InteractionCommitResult.Success);
			AssertBool(main.Hud.Visible).IsFalse();

			AssertString(music.CurrentContext).IsEqual("Silent");
			await TestFactories.AwaitPhysicsUntil(mainRunner, () => sceneChanges.Contains(GameSession.CutsceneScenePath), 3);
			// The blow is heard in the game and rings on into the ending.
			await TestFactories.AwaitPhysicsUntil(mainRunner, () => shatter != null, 2);
			SignalBus.Instance.StorySoundEmitted -= hear;
			AssertBool(shatter?.Validate(out _) == true).IsTrue();
			AssertObject(GameSession.Instance.PendingCutscene).IsEqual(GameSession.PendingCutsceneKind.ClosingDawn);
			AssertObject(GameSession.Instance.EndedRun.Outcome).IsEqual(RunOutcome.Won);
		}

		using (ISceneRunner cutsceneRunner = TestFactories.LoadScene(GameSession.CutsceneScenePath))
		{
			var cutscene = (CutscenePlayer)cutsceneRunner.Scene();
			await TestFactories.AwaitPhysicsFrames(cutsceneRunner, 2);

			AssertBool(cutscene.IsPlaying).IsTrue();
			AssertObject(cutscene.ActiveSequence).IsEqual(cutscene.ClosingDawnSequence);
			AssertBool(cutscene.EndScreen.Visible).IsFalse();

			cutscene.Skip();
			await TestFactories.AwaitPhysicsFrames(cutsceneRunner, 1);

			AssertBool(cutscene.IsPlaying).IsFalse();
			AssertBool(cutscene.EndScreen.Visible).IsTrue();
			AssertString(cutscene.EndScreen.TitleLabel.Text).IsEqual("Victory");
			AssertObject(GameSession.Instance.GetNode<MusicController>("AudioController/MusicController").CurrentMusic)
				.IsEqual(cutscene.ClosingDawnSequence.Music);
			AssertString(cutscene.EndScreen.EpitaphLabel.Text).IsEqual("Rogue · Depth 25");
			AssertStatisticsShown(cutscene.EndScreen);

			cutscene.EndScreen.DismissButton.EmitSignal(BaseButton.SignalName.Pressed);
			await TestFactories.AwaitPhysicsFrames(cutsceneRunner, 1);

			AssertString(sceneChanges.LastOrDefault() ?? "").IsEqual(GameSession.MenuScenePath);
			AssertBool(GameSession.Instance.IsGameActive).IsFalse();
		}
	}

	/// <summary>The menu's card marks a won run brightly and, pressed, opens its victory record instead of loading it.</summary>
	[TestCase]
	public async Task LoadingAWonRunShowsItsVictoryScreen()
	{
		using var saves = new ScratchSaves();
		var won = new SaveGame { SlotId = 3, Outcome = RunOutcome.Won, CharacterClassId = "knight", Seed = Seed, DungeonDepth = 25 };
		won.Player.Stats.XpLevel = 14;
		won.Player.Stats.Gold = 450;
		AssertBool(SaveService.Save(won)).IsTrue();

		using ISceneRunner runner = TestFactories.LoadScene("res://scenes/menu/main_menu.tscn");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		var menu = (MainMenu)runner.Scene();
		menu.RunsButton.EmitSignal(BaseButton.SignalName.Pressed);
		var card = menu.CardRow.GetChild<RunCard>(2);
		AssertString(card.NameLabel.Text).IsEqual("Knight");
		AssertString(card.LineLabel.Text).IsEqual("Conquered Depth 25");
		AssertBool(card.PortraitView.Modulate == Colors.White).IsTrue();

		card.EmitSignal(BaseButton.SignalName.Pressed);
		AssertBool(menu.DeathScreen.Visible).IsTrue();
		AssertString(menu.DeathScreen.TitleLabel.Text).IsEqual("Victory");
		AssertString(menu.DeathScreen.EpitaphLabel.Text).IsEqual("Knight · Depth 25");
		AssertString(menu.DeathScreen.LevelLabel.Text).IsEqual("14");
		AssertString(menu.DeathScreen.GoldLabel.Text).IsEqual("450");
		// Without statistics the record is a summary alone.
		AssertBool(menu.DeathScreen.StatisticsButton.Visible || menu.DeathScreen.Statistics.Visible).IsFalse();
		AssertBool(GameSession.Instance.IsGameActive).IsFalse();

		menu.DeathScreen.DismissButton.EmitSignal(BaseButton.SignalName.Pressed);
		AssertBool(menu.DeathScreen.Visible).IsFalse();
		AssertBool(card.IsVisibleInTree()).IsTrue();
	}

	/// <summary>The menu's card marks a fallen run and, pressed, shows its record instead of continuing the run.</summary>
	[TestCase]
	public async Task LoadingAFallenRunShowsItsDeathScreen()
	{
		using var saves = new ScratchSaves();
		var fallen = new SaveGame { SlotId = 2, Outcome = RunOutcome.Died, CharacterClassId = "barbarian", Seed = Seed, DungeonDepth = 4 };
		fallen.Player.Stats.XpLevel = 3;
		fallen.Statistics.Floor(4).MonsterDealt["rat"] = new() { Kills = 12 };
		fallen.Statistics.Death = new() { Cause = DamageCause.Monster, SourceId = "rat" };
		AssertBool(SaveService.Save(fallen)).IsTrue();

		using ISceneRunner runner = TestFactories.LoadScene("res://scenes/menu/main_menu.tscn");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		var menu = (MainMenu)runner.Scene();
		menu.RunsButton.EmitSignal(BaseButton.SignalName.Pressed);
		var card = menu.CardRow.GetChild<RunCard>(1);
		AssertString(card.NameLabel.Text).IsEqual("Barbarian");
		AssertString(card.LineLabel.Text).IsEqual("Fell on Depth 4");

		card.EmitSignal(BaseButton.SignalName.Pressed);
		AssertBool(menu.DeathScreen.Visible).IsTrue();
		AssertString(menu.DeathScreen.EpitaphLabel.Text).IsEqual("Barbarian · Depth 4");
		AssertString(menu.DeathScreen.LevelLabel.Text).IsEqual("3");
		AssertString(menu.DeathScreen.CauseLabel.Text).IsEqual("Slain by a Plague Rat");
		AssertStatisticsShown(menu.DeathScreen);
		AssertString(menu.DeathScreen.CombatRows.GetChildren().OfType<StatisticRow>().First().Value.Text).IsEqual("12");
		AssertBool(GameSession.Instance.IsGameActive).IsFalse();

		menu.DeathScreen.DismissButton.EmitSignal(BaseButton.SignalName.Pressed);
		AssertBool(menu.DeathScreen.Visible).IsFalse();
		AssertBool(card.IsVisibleInTree()).IsTrue();
	}

	/// <summary>The controller can go from a fresh title through the mixer and hero choice to the opening.</summary>
	[TestCase]
	public async Task ChoosingAHeroOnTheControllerWalksToTheGateBeforeStarting()
	{
		using var saves = new ScratchSaves();
		var changes = new System.Collections.Generic.List<string>();
		GameSession.Instance.SceneChangeOverride = changes.Add;
		using ISceneRunner runner = TestFactories.LoadScene(GameSession.MenuScenePath);
		var menu = (MainMenu)runner.Scene();
		await TestFactories.AwaitPhysicsFrames(runner, 3);
		AssertBool(menu.StartButton.HasFocus()).IsTrue();
		AssertBool(menu.ContinueButton.IsVisibleInTree() || menu.RunsButton.Visible).IsFalse();

		Press(JoyButton.DpadUp);
		AssertBool(menu.BestiaryButton.HasFocus()).IsTrue();
		Press(JoyButton.DpadRight);
		Press(JoyButton.A);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertBool(menu.AudioSettings.MasterSlider.HasFocus()).IsTrue();
		Press(JoyButton.DpadDown);
		AssertBool(menu.AudioSettings.MusicSlider.HasFocus()).IsTrue();
		for (int i = 0; i < 4; i++) Press(JoyButton.DpadDown);
		AssertBool(menu.AudioSettings.StereoButton.HasFocus()).IsTrue();
		Press(JoyButton.DpadRight);
		AssertBool(menu.AudioSettings.MonoButton.HasFocus()).IsTrue();
		Press(JoyButton.B);
		AssertBool(menu.AudioSettingsButton.HasFocus()).IsTrue();
		Press(JoyButton.DpadLeft);
		Press(JoyButton.DpadDown);
		Press(JoyButton.A);
		await TestFactories.AwaitPhysicsFrames(runner, 3);
		AssertBool(menu.HeroScreen.StartButton.HasFocus()).IsTrue();
		string first = menu.HeroScreen.NameLabel.Text;
		Press(JoyButton.DpadRight);
		string picked = menu.HeroScreen.NameLabel.Text;
		AssertBool(picked != first).IsTrue();
		Vector3 start = menu.Stage.Hero.GlobalPosition;
		Press(JoyButton.A);
		await TestFactories.AwaitPhysicsUntil(runner, () => menu.Stage.Hero.GlobalPosition.Z < start.Z - 1, 2);
		AssertInt(changes.Count).IsEqual(0);
		AssertBool(menu.HeroScreen.Visible).IsFalse();
		await TestFactories.AwaitPhysicsUntil(runner, () => changes.Count > 0, 3);
		AssertString(changes.Single()).IsEqual(GameSession.CutsceneScenePath);
		AssertString(GameSession.Instance.ActiveCharacterClass.DisplayName).IsEqual(picked);

		void Press(JoyButton button)
		{
			menu.GetViewport().PushInput(new InputEventJoypadButton { ButtonIndex = button, Pressed = true });
			menu.GetViewport().PushInput(new InputEventJoypadButton { ButtonIndex = button, Pressed = false });
		}
	}

	/// <summary>A failed resume restores the title. A second press skips the move and loads the chosen run once.</summary>
	[TestCase]
	public async Task ContinueRecoversFromAMissingSaveAndCanSkipTheDescent()
	{
		using var saves = new ScratchSaves();
		var changes = new System.Collections.Generic.List<string>();
		GameSession.Instance.SceneChangeOverride = changes.Add;
		var save = new SaveGame { SlotId = Slot, CharacterClassId = "knight", Seed = Seed, DungeonDepth = 5 };
		save.Player.Inventory.PackPath = "res://scenes/items/backpacks/backpack_adventurer.tres";
		AssertBool(SaveService.Save(save)).IsTrue();
		using ISceneRunner runner = TestFactories.LoadScene(GameSession.MenuScenePath);
		var menu = (MainMenu)runner.Scene();
		await TestFactories.AwaitPhysicsFrames(runner, 3);
		AssertBool(menu.ContinueButton.HasFocus()).IsTrue();
		AssertString(menu.ContinueCaption.Text).IsEqual("Knight · Depth 5");
		menu.ContinueButton.EmitSignal(BaseButton.SignalName.Pressed);
		AssertBool(SaveService.Delete(Slot)).IsTrue();
		menu.GetViewport().PushInput(new InputEventScreenTouch { Index = 0, Pressed = true });
		menu.GetViewport().PushInput(new InputEventScreenTouch { Index = 0, Pressed = false });
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertBool(menu.StartButton.HasFocus() && menu.TitleScreen.Visible).IsTrue();
		AssertInt(changes.Count).IsEqual(0);

		AssertBool(SaveService.Save(save)).IsTrue();
		menu.StartButton.EmitSignal(BaseButton.SignalName.Pressed);
		menu.Notification((int)Node.NotificationWMGoBackRequest);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		menu.ContinueButton.EmitSignal(BaseButton.SignalName.Pressed);
		AssertInt(changes.Count).IsEqual(0);
		menu.GetViewport().PushInput(new InputEventJoypadButton { ButtonIndex = JoyButton.A, Pressed = true });
		menu.GetViewport().PushInput(new InputEventJoypadButton { ButtonIndex = JoyButton.A, Pressed = false });
		await TestFactories.AwaitPhysicsFrames(runner, 3);
		AssertString(changes.Single()).IsEqual(GameSession.GameplayScenePath);
		AssertInt((int)GameSession.Instance.ActiveDungeonDepth).IsEqual(5);
	}

	/// <summary>A save that could not be read once shows again as soon as it can, though its file never changed.</summary>
	[TestCase]
	public void ASaveThatFailedToReadIsReadAgain()
	{
		using var saves = new ScratchSaves();
		AssertBool(SaveService.Save(new SaveGame { SlotId = Slot, CharacterClassId = "knight", Seed = Seed, DungeonDepth = 5 })).IsTrue();
		string path = ProjectSettings.GlobalizePath(SaveService.GetSlotPath(Slot));
		System.IO.UnixFileMode mode = System.IO.File.GetUnixFileMode(path);
		System.IO.File.SetUnixFileMode(path, System.IO.UnixFileMode.None);
		AssertBool(SaveService.ListSlots()[Slot - 1].HoldsRun).IsFalse();
		System.IO.File.SetUnixFileMode(path, mode);
		AssertBool(SaveService.ListSlots()[Slot - 1].HoldsRun).IsTrue();
	}

	/// <summary>With every slot taken a new run still begins with its hero, and only then asks which run to replace.</summary>
	[TestCase]
	public async Task ANewRunPicksItsHeroBeforeTheRunItReplaces()
	{
		using var saves = new ScratchSaves();
		for (int slot = 1; slot <= SaveService.SlotCount; slot++)
		{
			AssertBool(SaveService.Save(new SaveGame { SlotId = slot, CharacterClassId = "barbarian", Seed = Seed, DungeonDepth = 2 })).IsTrue();
		}

		using ISceneRunner runner = TestFactories.LoadScene("res://scenes/menu/main_menu.tscn");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		var menu = (MainMenu)runner.Scene();
		menu.NewRunButton.EmitSignal(BaseButton.SignalName.Pressed);
		AssertBool(menu.HeroScreen.Visible).IsTrue();
		AssertBool(menu.RunsScreen.Visible).IsFalse();

		menu.HeroScreen.StartButton.EmitSignal(BaseButton.SignalName.Pressed);
		AssertBool(menu.RunsScreen.Visible).IsTrue();
		AssertString(menu.RunsScreen.Title).IsEqual("Replace a Run");
		AssertBool(GameSession.Instance.IsGameActive).IsFalse();

		// Choosing a run only asks; backing out of the choice returns to the hero.
		menu.CardRow.GetChild<RunCard>(0).EmitSignal(BaseButton.SignalName.Pressed);
		AssertBool(menu.ReplaceDialog.Visible).IsTrue();
		AssertBool(GameSession.Instance.IsGameActive).IsFalse();
		// Cancel answers the dialog first, then leaves the page.
		void Cancel()
		{
			foreach (bool pressed in new[] { true, false }) menu.GetViewport().PushInput(new InputEventAction { Action = "ui_cancel", Pressed = pressed });
		}
		Cancel();
		AssertBool(!menu.ReplaceDialog.Visible && menu.RunsScreen.Visible).IsTrue();
		Cancel();
		AssertBool(menu.HeroScreen.Visible).IsTrue();
	}

	/// <summary>The disguised chest is visible on the level, but only waking it reveals the creature.</summary>
	[TestCase]
	public async Task DisguisedMimicOnlyEntersTheJournalAfterWakingInView()
	{
		using var saves = new ScratchSaves();
		GameSession.Instance.BeginRun(Slot, "barbarian", Seed);
		using ISceneRunner runner = TestFactories.LoadScene(MainScene);
		var main = (Main)runner.Scene();
		var level = main.GetNode<Level>("Level");
		var hero = (Player)main.GetTree().GetFirstNodeInGroup("player");
		var mimic = TestFactories.SpawnCombatMonster(level, hero.GlobalPosition + Vector3.Right,
			"JournalMimic", "res://scenes/enemies/mimic/chest_mimic.tscn");
		await TestFactories.AwaitPhysicsFrames(runner, 18);
		var journal = BestiaryProgress.Current;
		AssertBool(journal.HasSeen(mimic.Definition.Id)).IsFalse();
		mimic.AmbushComponent.Wake(hero);
		await TestFactories.AwaitPhysicsUntil(runner, () => journal.IsUnread(mimic.Definition.Id), 2);
		var menu = main.GetNode<RunMenu>("RunMenu");
		menu.Open(hero, RunMenuPage.Bestiary);
		var tab = menu.BestiaryTab;
		tab.Preview.IdleSeconds = 2;
		int index = tab.Entries.ToList().FindIndex(entry => entry.Monster.Id == mimic.Definition.Id);
		tab.Grid.GetChild<BestiarySlot>(index).Button.GrabFocus();
		await TestFactories.AwaitPhysicsUntil(runner, () => tab.Preview.Active, 1);
		AssertInt(tab.Scroll.ScrollVertical).IsGreater(0);
		AssertString(tab.Heading.Text).IsEqual(mimic.Definition.DisplayName);
		var clip = tab.Preview.FindChildren("*", "AnimationPlayer", true, false).OfType<AnimationPlayer>().Single();
		string idle = clip.AssignedAnimation;
		AssertBool(clip.IsPlaying()).IsTrue();
		// The bite poses on the attack clock, as in combat, then the idle resumes.
		await TestFactories.AwaitPhysicsUntil(runner, () => clip.AssignedAnimation != idle, 3);
		await TestFactories.AwaitPhysicsUntil(runner, () => clip.IsPlaying() && clip.AssignedAnimation == idle, 3);
		AssertBool(journal.IsUnread(mimic.Definition.Id)).IsFalse();
		menu.Close();
		AssertBool(tab.Preview.Active || tab.Entries.Count > 0).IsFalse();
	}

	/// <summary>Discovery survives a fresh journal load. Only a deliberate, sustained selection clears a star.</summary>
	[TestCase]
	public async Task BestiaryWorksWithoutASlotAndRemembersWhatWasRead()
	{
		using var saves = new ScratchSaves();
		var progress = BestiaryProgress.Current;
		progress.Discover("skeleton_minion");
		// Sighted before its page was removed: it must not keep the star lit.
		progress.Discover("gone");
		string path = BestiaryProgress.FilePath;
		AssertBool(new BestiaryProgress(path).IsUnread("skeleton_minion")).IsTrue();
		using ISceneRunner runner = TestFactories.LoadScene("res://scenes/menu/main_menu.tscn");
		var menu = (MainMenu)runner.Scene();
		await TestFactories.AwaitPhysicsFrames(runner);
		AssertObject(menu.BestiaryButton.Icon).IsNotNull();
		// Opened with a controller, the page's Back shows the controller's button at once, and a key switches it back.
		var viewport = menu.GetViewport();
		viewport.PushInput(new InputEventJoypadButton { ButtonIndex = JoyButton.DpadDown, Pressed = true });
		viewport.PushInput(new InputEventJoypadButton { ButtonIndex = JoyButton.DpadDown, Pressed = false });
		menu.BestiaryButton.EmitSignal(BaseButton.SignalName.Pressed);
		AssertBool(menu.BestiaryScreen.BackButton.Hint.UseGamepad).IsTrue();
		var tab = menu.Journal;
		await TestFactories.AwaitPhysicsFrames(runner, 65);
		AssertBool(progress.IsUnread("skeleton_minion")).IsTrue();
		AssertBool(tab.Preview.Active).IsTrue();
		viewport.PushInput(new InputEventKey { PhysicalKeycode = Key.Right, Pressed = true });
		viewport.PushInput(new InputEventKey { PhysicalKeycode = Key.Right, Pressed = false });
		AssertBool(menu.BestiaryScreen.BackButton.Hint.UseGamepad).IsFalse();
		AssertString(tab.Heading.Text).IsEqual("Unknown creature");
		AssertInt(tab.Matchups.GetChildCount()).IsEqual(0);
		AssertBool(tab.Preview.Active).IsFalse();
		viewport.PushInput(new InputEventJoypadButton { ButtonIndex = JoyButton.DpadLeft, Pressed = true });
		viewport.PushInput(new InputEventJoypadButton { ButtonIndex = JoyButton.DpadLeft, Pressed = false });
		AssertString(tab.Heading.Text).IsEqual("Skeleton Minion");
		AssertBool(tab.Matchups.GetChildren().OfType<TextureRect>().Any(icon => icon.Texture != null)).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => !progress.IsUnread("skeleton_minion"), 2);
		for (int row = 0; row < 4; row++)
		{
			viewport.PushInput(new InputEventKey { PhysicalKeycode = Key.Down, Pressed = true });
			viewport.PushInput(new InputEventKey { PhysicalKeycode = Key.Down, Pressed = false });
		}
		await TestFactories.AwaitPhysicsFrames(runner);
		AssertInt(tab.Scroll.ScrollVertical).IsGreater(0);
		AssertString(tab.Heading.Text).IsEqual("Unknown creature");
		menu.BestiaryScreen.BackButton.EmitSignal(BaseButton.SignalName.Pressed);
		AssertBool(menu.TitleScreen.Visible && menu.BestiaryButton.Icon == null).IsTrue();
		var reopened = new BestiaryProgress(path);
		reopened.Discover("skeleton_minion");
		AssertBool(reopened.HasSeen("skeleton_minion") && !reopened.IsUnread("skeleton_minion")).IsTrue();
		AssertBool(SaveService.ListSlots().Any(slot => slot.HasSave)).IsFalse();
	}

	/// <summary>A damaged journal is kept aside for recovery, and a new one records sightings again.</summary>
	[TestCase]
	public void DamagedJournalIsKeptAsideAndReplaced()
	{
		using var saves = new ScratchSaves();
		string file = ProjectSettings.GlobalizePath(BestiaryProgress.FilePath);
		Directory.CreateDirectory(Path.GetDirectoryName(file));
		File.WriteAllText(file, "{ \"rat\": tru");
		new BestiaryProgress(BestiaryProgress.FilePath).Discover("rat");
		AssertBool(new BestiaryProgress(BestiaryProgress.FilePath).IsUnread("rat")).IsTrue();
		AssertString(File.ReadAllText(file + ".corrupt")).IsEqual("{ \"rat\": tru");
	}
}