namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Data-driven 3D cutscenes: Opening and Closing Dawn drive a real moving perspective camera over the Garrison
/// descent hall with chiaroscuro/dawn shadows, light shafts, extinguished torches, endgame gear, and class kickers.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class CutscenePlayerTest
{
	private const string PlayerScenePath = "res://scenes/cutscenes/cutscene_player.tscn";
	private const string OpeningPath = "res://scenes/cutscenes/sequences/opening_cutscene.tres";
	private const string ClosingPath = "res://scenes/cutscenes/sequences/closing_dawn_cutscene.tres";

	[TestCase]
	public async Task OpeningCutscenePlaysAllMovingPerspectiveBeatsForEveryClass()
	{
		CharacterCatalog catalog = TestFactories.Load<CharacterCatalog>(CharacterCatalog.DefaultCatalogPath);
		CutsceneSequence authored = TestFactories.Load<CutsceneSequence>(OpeningPath);
		AssertInt(authored.Beats.Length).IsEqual(7);

		using ISceneRunner runner = TestFactories.LoadScene(PlayerScenePath);
		var player = (CutscenePlayer)runner.Scene();
		await TestFactories.AwaitPhysicsFrames(runner, 2);

		foreach (CharacterClass characterClass in catalog.Classes)
		{
			var fast = FastCopy(authored);

			int finishedCount = 0;
			player.Finished += OnFinished;
			void OnFinished() => finishedCount++;

			player.Start(fast, characterClass);
			AssertBool(player.IsPlaying).IsTrue();
			AssertBool(player.SlideStage.IsShowing).IsTrue();
			AssertBool(player.CaptionBand.IsShowing).IsTrue();
			AssertString(player.CaptionBand.ActiveText).IsEqual(authored.Beats[0].Caption);

			await TestFactories.AwaitPhysicsUntil(runner, () => player.CurrentBeatIndex == 3, 3);
			AssertBool(player.SlideStage.IsShowing).IsFalse();
			AssertBool(player.SlideStage.IsFadingOut).IsTrue();
			AssertBool(player.CaptionBand.IsShowing).IsTrue();
			AssertBool(player.Stage.IsDawnMood).IsFalse();
			AssertBool(player.Stage.DawnSunLight.Visible).IsFalse();
			AssertBool(player.Stage.OpeningRimLight.Visible).IsTrue();
			AssertBool(player.Stage.AbyssLight.Visible).IsTrue();
			AssertBool(player.Stage.SunShafts.Visible).IsFalse();
			AssertObject(player.Stage.Camera.Projection).IsEqual(Camera3D.ProjectionType.Perspective);
			AssertString(player.CaptionBand.ActiveText).IsEqual(authored.Beats[3].Caption);

			Vector3 beat3CamStart = player.Stage.Camera.GlobalPosition;
			await TestFactories.AwaitPhysicsFrames(runner, 3);
			AssertInt(player.CurrentBeatIndex).IsEqual(3);
			AssertBool(beat3CamStart.DistanceTo(player.Stage.Camera.GlobalPosition) > 0.15f).IsTrue();

			await TestFactories.AwaitPhysicsUntil(runner, () => player.CurrentBeatIndex == 4, 2);
			Vector3 beat4Cam = player.Stage.Camera.GlobalPosition;
			AssertBool(beat3CamStart.DistanceTo(beat4Cam) > 0.5f).IsTrue();

			await TestFactories.AwaitPhysicsUntil(runner, () => finishedCount == 1, 3);
			player.Finished -= OnFinished;

			AssertBool(player.IsPlaying).IsFalse();
			AssertBool(player.CaptionBand.IsShowing).IsFalse();
			AssertBool(player.SlideStage.IsShowing).IsFalse();
			AssertBool(player.SlideStage.IsFadingOut).IsFalse();
			AssertInt(player.CurrentBeatIndex).IsEqual(7);
		}
	}

	[TestCase]
	public async Task SkippingCutsceneEndsImmediately()
	{
		CharacterCatalog catalog = TestFactories.Load<CharacterCatalog>(CharacterCatalog.DefaultCatalogPath);
		CutsceneSequence opening = TestFactories.Load<CutsceneSequence>(OpeningPath);

		using ISceneRunner runner = TestFactories.LoadScene(PlayerScenePath);
		var player = (CutscenePlayer)runner.Scene();
		await TestFactories.AwaitPhysicsFrames(runner, 2);

		int finishedCount = 0;
		player.Finished += () => finishedCount++;
		player.Start(opening, catalog.DefaultClass);
		AssertBool(player.IsPlaying).IsTrue();

		var cancel = new InputEventAction { Action = "ui_cancel", Pressed = false };
		player.GetViewport().PushInput(cancel);
		await TestFactories.AwaitPhysicsFrames(runner, 1);

		AssertBool(player.IsPlaying).IsFalse();
		AssertBool(player.SlideStage.IsShowing).IsFalse();
		AssertBool(player.CaptionBand.IsShowing).IsFalse();
		AssertInt(finishedCount).IsEqual(1);
	}

	[TestCase]
	public async Task AcceptActionAdvancesStorybookSlideWithoutSkippingCutscene()
	{
		CharacterCatalog catalog = TestFactories.Load<CharacterCatalog>(CharacterCatalog.DefaultCatalogPath);
		CutsceneSequence opening = TestFactories.Load<CutsceneSequence>(OpeningPath);

		using ISceneRunner runner = TestFactories.LoadScene(PlayerScenePath);
		var player = (CutscenePlayer)runner.Scene();
		await TestFactories.AwaitPhysicsFrames(runner, 2);

		player.Start(opening, catalog.DefaultClass);
		AssertBool(player.IsPlaying).IsTrue();
		AssertInt(player.CurrentBeatIndex).IsEqual(0);
		AssertBool(player.SlideStage.IsShowing).IsTrue();
		AssertBool(player.CaptionBand.IsShowing).IsTrue();

		var accept = new InputEventAction { Action = "ui_accept", Pressed = false };
		player.GetViewport().PushInput(accept);
		await TestFactories.AwaitPhysicsFrames(runner, 1);

		AssertBool(player.IsPlaying).IsTrue();
		AssertInt(player.CurrentBeatIndex).IsEqual(1);
		AssertBool(player.SlideStage.IsShowing).IsTrue();
		AssertString(player.CaptionBand.ActiveText).IsEqual(opening.Beats[1].Caption);

		var cancel = new InputEventAction { Action = "ui_cancel", Pressed = false };
		player.GetViewport().PushInput(cancel);
		await TestFactories.AwaitPhysicsFrames(runner, 1);

		AssertBool(player.IsPlaying).IsFalse();
		AssertBool(player.SlideStage.IsShowing).IsFalse();
		AssertBool(player.CaptionBand.IsShowing).IsFalse();
	}

	[TestCase]
	public async Task StorybookSlideRevealsWordsProgressivelyOneSentenceAtATime()
	{
		CharacterCatalog catalog = TestFactories.Load<CharacterCatalog>(CharacterCatalog.DefaultCatalogPath);
		CutsceneSequence authored = TestFactories.Load<CutsceneSequence>(OpeningPath);
		var fastFirstSlide = (CutsceneSequence)authored.Duplicate(true);
		fastFirstSlide.Beats[0].Duration = 6.0f;

		using ISceneRunner runner = TestFactories.LoadScene(PlayerScenePath);
		var player = (CutscenePlayer)runner.Scene();
		await TestFactories.AwaitPhysicsFrames(runner, 2);

		player.Start(fastFirstSlide, catalog.DefaultClass);
		AssertInt(player.CaptionBand.SentenceCount).IsEqual(3);
		AssertInt(player.CaptionBand.ActiveSentenceIndex).IsEqual(0);
		AssertInt(player.CaptionBand.VisibleWordCount).IsEqual(0);
		int firstSentenceWords = player.CaptionBand.ActiveSentenceText.Split(' ').Length;

		await TestFactories.AwaitPhysicsSeconds(runner, 0.70f);
		AssertInt(player.CaptionBand.ActiveSentenceIndex).IsEqual(0);
		int midWords = player.CaptionBand.VisibleWordCount;
		AssertBool(midWords > 0 && midWords < firstSentenceWords).IsTrue();

		await TestFactories.AwaitPhysicsUntil(runner, () => player.CaptionBand.ActiveSentenceIndex == 1, 4);
		AssertString(player.CaptionBand.ActiveSentenceText)
			.IsEqual("Something ancient stirred beneath the stone — and dragged the kingdoms down into the abyss.");

		await TestFactories.AwaitPhysicsUntil(runner, () => player.CaptionBand.ActiveSentenceIndex == 2, 4);
		AssertString(player.CaptionBand.ActiveSentenceText)
			.IsEqual("Tower, temple, and throne were swallowed whole.");
	}

	[TestCase]
	public async Task AllCutsceneBeatsHaveVoiceClipsAndAlignedWordTimings()
	{
		CharacterCatalog catalog = TestFactories.Load<CharacterCatalog>(CharacterCatalog.DefaultCatalogPath);
		CutsceneSequence opening = TestFactories.Load<CutsceneSequence>(OpeningPath);
		CutsceneSequence closing = TestFactories.Load<CutsceneSequence>(ClosingPath);

		foreach (CutsceneSequence seq in new[] { opening, closing })
		{
			foreach (CutsceneBeat beat in seq.Beats)
			{
				AssertObject(beat.VoiceTrack).IsNotNull();
				AssertObject(beat.VoiceTrack.Clip).IsNotNull();
				string[] lines = beat.Caption.Split('\n', System.StringSplitOptions.RemoveEmptyEntries | System.StringSplitOptions.TrimEntries);
				int words = lines.Sum(l => l.Split(' ', System.StringSplitOptions.RemoveEmptyEntries).Length);
				AssertInt(beat.VoiceTrack.WordStartTimes.Length).IsEqual(words);
				AssertInt(beat.VoiceTrack.WordEndTimes.Length).IsEqual(words);
				AssertInt(beat.VoiceTrack.SentenceEndTimes.Length).IsEqual(lines.Length);
			}
		}

		CutsceneBeat kickerBeat = closing.Beats[6];
		var classVoices = catalog.Classes.Select(c => kickerBeat.ResolveVoiceTrack(c.Id)?.Clip).ToArray();
		AssertInt(classVoices.Distinct().Count()).IsEqual(catalog.Classes.Count);

		using ISceneRunner runner = TestFactories.LoadScene(PlayerScenePath);
		var player = (CutscenePlayer)runner.Scene();
		await TestFactories.AwaitPhysicsFrames(runner, 2);

		player.Start(opening, catalog.DefaultClass);
		AssertInt(player.CaptionBand.VisibleWordCount).IsEqual(0);
		await TestFactories.AwaitPhysicsSeconds(runner, 1.2f);
		AssertInt(player.CaptionBand.ActiveSentenceIndex).IsEqual(0);
		int midWords = player.CaptionBand.VisibleWordCount;
		AssertBool(midWords > 0 && midWords < 12).IsTrue();
	}

	[TestCase]
	public async Task ClosingDawnCutsceneShowsEndgameGearExtinguishesTorchesAndUsesClassKicker()
	{
		CharacterCatalog catalog = TestFactories.Load<CharacterCatalog>(CharacterCatalog.DefaultCatalogPath);
		CutsceneSequence authored = TestFactories.Load<CutsceneSequence>(ClosingPath);
		AssertInt(authored.Beats.Length).IsEqual(9);

		var plate = TestFactories.Load<Item>("res://scenes/items/armor/body/gilded_full_plate.tres");
		var helm = TestFactories.Load<Item>("res://scenes/items/armor/helmet/blacksteel_cathedral_helm.tres");
		var axe = TestFactories.Load<Item>("res://scenes/items/weapons/double_axe_royal.tres");

		using ISceneRunner runner = TestFactories.LoadScene(PlayerScenePath);
		var player = (CutscenePlayer)runner.Scene();
		await TestFactories.AwaitPhysicsFrames(runner, 2);

		foreach (CharacterClass characterClass in catalog.Classes)
		{
			var endgame = new Inventory
			{
				Items =
				[
					new InventoryItemSlot { Item = plate, Quantity = 1 },
					new InventoryItemSlot { Item = helm, Quantity = 1 },
					new InventoryItemSlot { Item = axe, Quantity = 1 },
				],
			}.CreateRuntimeCopy();
			endgame.EquipAll();

			var fast = FastCopy(authored);

			int finishedCount = 0;
			player.Finished += OnFinished;
			void OnFinished() => finishedCount++;

			player.Start(fast, characterClass, endgame);
			AssertBool(player.Stage.IsDawnMood).IsTrue();
			AssertBool(player.Stage.Hero.Visible).IsFalse();
			AssertBool(player.Stage.DawnSunLight.Visible).IsFalse();
			AssertString(player.Stage.AssembledRoom.Type.Id).IsEqual("chain_hall");
			AssertObject(player.Stage.Hero.Inventory.EquippedItems[EquipmentSlot.Chest]?.Item).IsEqual(endgame.EquippedItems[EquipmentSlot.Chest]?.Item);
			AssertObject(player.Stage.Hero.Inventory.EquippedItems[EquipmentSlot.Head]?.Item).IsEqual(endgame.EquippedItems[EquipmentSlot.Head]?.Item);
			AssertObject(player.Stage.Hero.Inventory.EquippedItems[EquipmentSlot.WeaponHand]).IsNull();
			AssertObject(player.Stage.Hero.Inventory.EquippedItems[EquipmentSlot.ShieldHand]).IsNull();
			AssertObject(endgame.EquippedWeapon).IsNotNull();

			await TestFactories.AwaitPhysicsUntil(runner, () => player.CurrentBeatIndex == 1, 2);
			AssertString(player.Stage.AssembledRoom.Type.Id).IsEqual("nave");
			AssertBool(player.Stage.Hero.Visible).IsFalse();
			AssertBool(player.Stage.DawnSunLight.Visible).IsFalse();

			await TestFactories.AwaitPhysicsUntil(runner, () => player.CurrentBeatIndex == 2, 2);
			AssertString(player.Stage.AssembledRoom.Type.Id).IsEqual("crystal_cavern");
			AssertBool(player.Stage.DawnSunLight.Visible).IsFalse();

			await TestFactories.AwaitPhysicsUntil(runner, () => player.CurrentBeatIndex == 3, 2);
			AssertString(player.Stage.AssembledRoom.Type.Id).IsEqual("cistern_hall");
			AssertBool(player.Stage.DawnSunLight.Visible).IsFalse();

			await TestFactories.AwaitPhysicsUntil(runner, () => player.CurrentBeatIndex == 4, 2);
			AssertString(player.Stage.AssembledRoom.Type.Id).IsEqual("prison");
			AssertBool(player.Stage.DawnSunLight.Visible).IsFalse();

			await TestFactories.AwaitPhysicsUntil(runner, () => player.CurrentBeatIndex == 5, 2);
			AssertString(player.Stage.AssembledRoom.Type.Id).IsEqual("cutscene_descent_hall");
			AssertBool(player.Stage.Hero.Visible).IsTrue();
			AssertBool(player.Stage.DawnSunLight.Visible).IsTrue();
			AssertBool(player.Stage.OpeningRimLight.Visible).IsFalse();
			AssertBool(player.Stage.AbyssLight.Visible).IsFalse();
			AssertBool(player.Stage.SunShafts.Visible).IsTrue();
			AssertBool(player.Stage.AssembledRoom.FindChildren("*", "", true, false).OfType<LightFixture>().All(f => !f.IsLit)).IsTrue();
			AssertBool(player.Stage.Hero.GlobalPosition.Y >= -1.55f).IsTrue();

			await TestFactories.AwaitPhysicsUntil(runner, () => player.CurrentBeatIndex == 6, 2);
			AssertString(player.CaptionBand.ActiveText).IsEqual(authored.Beats[6].ResolveCaption(characterClass.Id));
			AssertFloat(Mathf.Abs(player.Stage.Hero.GlobalPosition.Y)).IsLess(0.05f);

			await TestFactories.AwaitPhysicsUntil(runner, () => player.CurrentBeatIndex == 8, 2);
			AssertBool(player.SlideStage.IsShowing).IsTrue();
			AssertBool(player.CaptionBand.IsShowing).IsTrue();
			AssertString(player.CaptionBand.ActiveText).IsEqual(authored.Beats[8].Caption);

			await TestFactories.AwaitPhysicsUntil(runner, () => finishedCount == 1, 3);
			player.Finished -= OnFinished;
			AssertBool(player.IsPlaying).IsFalse();
			AssertBool(player.SlideStage.IsShowing).IsFalse();
			AssertBool(player.CaptionBand.IsShowing).IsFalse();
			AssertInt(player.CurrentBeatIndex).IsEqual(9);
		}
	}

	[TestCase]
	public async Task HeroShowcaseEyesBlinkAndSquintAcrossAllClasses()
	{
		CharacterCatalog catalog = TestFactories.Load<CharacterCatalog>(CharacterCatalog.DefaultCatalogPath);
		CutsceneSequence authored = TestFactories.Load<CutsceneSequence>(OpeningPath);

		using ISceneRunner runner = TestFactories.LoadScene(PlayerScenePath);
		var player = (CutscenePlayer)runner.Scene();
		await TestFactories.AwaitPhysicsFrames(runner, 2);

		foreach (CharacterClass characterClass in catalog.Classes)
		{
			var fast = FastCopy(authored, duration: 0.08f, move: 0.05f);
			fast.Beats[5].Duration = 1.6f;
			fast.Beats[5].CameraTweenSeconds = 0.5f;
			fast.Beats[5].HeroEyeCueDelay = 0.25f;
			fast.Beats[6].Duration = 0.1f;

			player.Start(fast, characterClass);
			AssertBool(player.Stage.Hero.Eyes.HasEyes).IsTrue();

			await TestFactories.AwaitPhysicsUntil(runner, () => player.CurrentBeatIndex == 5, 2);
			AssertFloat(player.Stage.Hero.Eyes.CurrentSquint).IsLess(0.05f);

			await TestFactories.AwaitPhysicsUntil(runner, () => player.Stage.Hero.Eyes.CurrentSquint > 0.7f, 2);
			AssertFloat(player.Stage.Hero.Eyes.CurrentLookDown).IsGreater(0.6f);

			player.Stage.Hero.TriggerBlink(0.18f);
			await TestFactories.AwaitPhysicsUntil(runner, () => player.Stage.Hero.Eyes.CurrentBlink > 0.7f, 1);
			await TestFactories.AwaitPhysicsUntil(runner, () => player.Stage.Hero.Eyes.CurrentBlink < 0.05f, 1);

			player.Skip();
			await TestFactories.AwaitPhysicsFrames(runner, 1);
		}
	}

	[TestCase]
	public async Task SessionDrivenOpeningSkipPauseAndAndroidBackWork()
	{
		using var sessionGuard = new SessionTestScope();
		var sceneChanges = new System.Collections.Generic.List<string>();
		GameSession.Instance.SceneChangeOverride = path => sceneChanges.Add(path);
		bool originalQuitOnBack = ((SceneTree)Engine.GetMainLoop()).QuitOnGoBack;

		GameSession.Instance.StartNewGame(1, "mage", 9001);
		AssertString(sceneChanges.LastOrDefault() ?? "").IsEqual(GameSession.CutsceneScenePath);
		AssertObject(GameSession.Instance.PendingCutscene).IsEqual(GameSession.PendingCutsceneKind.Opening);

		using (ISceneRunner runner = TestFactories.LoadScene(PlayerScenePath))
		{
			var player = (CutscenePlayer)runner.Scene();
			await TestFactories.AwaitPhysicsFrames(runner, 2);

			AssertBool(player.IsPlaying).IsTrue();
			AssertObject(player.ActiveSequence).IsEqual(player.OpeningSequence);
			AssertBool(player.GetTree().QuitOnGoBack).IsFalse();

			float beforePause = player.SlideStage.SlideElapsed;
			GameSession.Instance.Notification((int)Node.NotificationApplicationPaused);
			AssertBool(player.GetTree().Paused).IsTrue();
			await TestFactories.AwaitPhysicsFrames(runner, 5);
			AssertFloat(player.SlideStage.SlideElapsed).IsEqual(beforePause);

			GameSession.Instance.Notification((int)Node.NotificationApplicationResumed);
			AssertBool(player.GetTree().Paused).IsFalse();
			await TestFactories.AwaitPhysicsFrames(runner, 3);
			AssertBool(player.SlideStage.SlideElapsed > beforePause).IsTrue();

			player.Notification((int)Node.NotificationWMGoBackRequest);
			await TestFactories.AwaitPhysicsFrames(runner, 2);
			AssertBool(player.IsPlaying).IsFalse();
			AssertObject(GameSession.Instance.PendingCutscene).IsEqual(GameSession.PendingCutsceneKind.None);
			AssertString(sceneChanges.LastOrDefault() ?? "").IsEqual(GameSession.GameplayScenePath);
		}

		AssertBool(((SceneTree)Engine.GetMainLoop()).QuitOnGoBack).IsEqual(originalQuitOnBack);
	}

	private static CutsceneSequence FastCopy(CutsceneSequence authored, float duration = 0.14f, float move = 0.08f)
	{
		var fast = (CutsceneSequence)authored.Duplicate(true);
		foreach (CutsceneBeat beat in fast.Beats)
		{
			beat.Duration = duration;
			beat.CameraTweenSeconds = move;
			beat.HeroMoveSeconds = move;
		}
		return fast;
	}

	private sealed class SessionTestScope : System.IDisposable
	{
		private readonly string _previousSaveDir = SaveService.SaveDirectory;
		private readonly string _saveDir = $"user://test-saves-{System.Guid.NewGuid():N}";
		private readonly bool _previousQuitOnBack = ((SceneTree)Engine.GetMainLoop()).QuitOnGoBack;

		public SessionTestScope() => SaveService.SaveDirectory = _saveDir;

		public void Dispose()
		{
			GameSession.Instance.SceneChangeOverride = null;
			GameSession.Instance.ClearSession();
			var tree = (SceneTree)Engine.GetMainLoop();
			tree.Paused = false;
			tree.QuitOnGoBack = _previousQuitOnBack;
			SaveService.SaveDirectory = _previousSaveDir;
			string path = ProjectSettings.GlobalizePath(_saveDir);
			if (System.IO.Directory.Exists(path)) System.IO.Directory.Delete(path, true);
		}
	}
}