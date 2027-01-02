namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Data-driven 3D cutscenes: Opening and Closing Dawn drive a real moving perspective camera over the Garrison
/// descent gate and dungeon realms with standoff silhouettes, squint cues, light shafts, endgame gear, and class kickers.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class CutscenePlayerTest
{
	private const string PlayerScenePath = "res://scenes/cutscenes/cutscene_player.tscn";
	private const string OpeningPath = "res://scenes/cutscenes/sequences/opening_cutscene.tres";
	private const string ClosingPath = "res://scenes/cutscenes/sequences/closing_dawn_cutscene.tres";
	private const string ClosingBeamPath = "res://scenes/levels/stairs/closing_door_light_beam.tscn";
	private const string MainScenePath = "res://scenes/main/main.tscn";

	[TestCase]
	public async Task OpeningCutscenePlaysAllMovingPerspectiveBeatsForEveryClass()
	{
		CharacterCatalog catalog = TestFactories.Load<CharacterCatalog>(CharacterCatalog.DefaultCatalogPath);
		CutsceneSequence authored = TestFactories.Load<CutsceneSequence>(OpeningPath);
		AssertInt(authored.Beats.Length).IsEqual(12);
		AssertBool(authored.UseDescentGateStage).IsTrue();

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
			AssertBool(player.Stage.IsDescentGateStage).IsTrue();
			AssertObject(player.Stage.ActiveDescentGate).IsNotNull();
			AssertString(player.CaptionBand.ActiveText).IsEqual(authored.Beats[0].Caption);

			// Beat index 9: low-angle Garrison Descent Gate standoff silhouette.
			await TestFactories.AwaitPhysicsUntil(runner, () => player.CurrentBeatIndex == 9, 3);
			AssertBool(player.SlideStage.IsShowing).IsFalse();
			AssertBool(player.SlideStage.IsFadingOut).IsTrue();
			AssertBool(player.CaptionBand.IsShowing).IsTrue();
			AssertBool(player.Stage.IsDawnMood).IsFalse();
			AssertBool(player.Stage.IsDescentGateStage).IsTrue();
			AssertBool(player.Stage.Hero.IsCustomPoseActive).IsTrue();
			AssertBool(player.Stage.HeroLight.Visible).IsFalse();
			AssertBool(player.Stage.DawnSunLight.Visible).IsFalse();
			AssertBool(player.Stage.OpeningRimLight.Visible).IsTrue();
			AssertBool(player.Stage.AbyssLight.Visible).IsTrue();
			AssertBool(player.Stage.SunShafts.Visible).IsFalse();
			AssertObject(player.Stage.Camera.Projection).IsEqual(Camera3D.ProjectionType.Perspective);
			AssertString(player.CaptionBand.ActiveText).IsEqual(authored.Beats[9].Caption);

			Vector3 beat9CamStart = player.Stage.Camera.GlobalPosition;
			await TestFactories.AwaitPhysicsFrames(runner, 3);
			AssertInt(player.CurrentBeatIndex).IsEqual(9);
			AssertBool(beat9CamStart.DistanceTo(player.Stage.Camera.GlobalPosition) > 0.05f).IsTrue();

			// Beat index 10: 3/4 side-front close-up clears standoff pose and suppresses HeroLight against hotspot glare.
			await TestFactories.AwaitPhysicsUntil(runner, () => player.CurrentBeatIndex == 10, 2);
			AssertBool(player.Stage.Hero.IsCustomPoseActive).IsFalse();
			AssertBool(player.Stage.HeroLight.Visible).IsFalse();
			Vector3 beat10Cam = player.Stage.Camera.GlobalPosition;
			AssertBool(beat9CamStart.DistanceTo(beat10Cam) > 0.5f).IsTrue();

			// Beat index 11: continuous march into swallowing threshold darkness.
			await TestFactories.AwaitPhysicsUntil(runner, () => player.CurrentBeatIndex == 11, 2);
			AssertBool(player.Stage.HeroLight.Visible).IsTrue();
			AssertBool(player.Stage.ActiveDescentGate.DarknessVeils.Visible).IsTrue();
			AssertBool(player.Stage.ActiveDescentGate.DoorGlowLight.Visible).IsFalse();
			AssertBool(player.Stage.AbyssLight.Visible).IsFalse();
			AssertString(player.Stage.Hero.CurrentClip).IsEqual("Walking_A");

			await TestFactories.AwaitPhysicsUntil(runner, () => finishedCount == 1, 3);
			player.Finished -= OnFinished;

			AssertBool(player.IsPlaying).IsFalse();
			AssertBool(player.CaptionBand.IsShowing).IsFalse();
			AssertBool(player.SlideStage.IsShowing).IsFalse();
			AssertBool(player.SlideStage.IsFadingOut).IsFalse();
			AssertInt(player.CurrentBeatIndex).IsEqual(12);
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

		// The audio system plays only what belongs to the running scene.
		SceneTree tree = player.GetTree();
		Node running = tree.CurrentScene;
		tree.CurrentScene = player;

		int finishedCount = 0;
		player.Finished += () => finishedCount++;
		player.Start(opening, catalog.DefaultClass);
		AssertBool(player.IsPlaying).IsTrue();
		var audio = GameSession.Instance.GetNode<AudioController>("AudioController");
		AssertObject(audio.StorySound).IsEqual(opening.Soundtrack.Variants[0]);

		var cancel = new InputEventAction { Action = "ui_cancel", Pressed = false };
		player.GetViewport().PushInput(cancel);
		await TestFactories.AwaitPhysicsFrames(runner, 1);

		AssertBool(player.IsPlaying).IsFalse();
		AssertObject(audio.StorySound).IsNull();
		AssertBool(player.SlideStage.IsShowing).IsFalse();
		AssertBool(player.CaptionBand.IsShowing).IsFalse();
		AssertInt(finishedCount).IsEqual(1);
		tree.CurrentScene = running;
	}

	/// <summary>The soundtrack stays with its story: a pause holds it, and nothing of it is left once the player skips on.</summary>
	[TestCase]
	public async Task SoundtrackPausesWithTheStoryAndNoVoiceOutlivesIt()
	{
		CutsceneSequence opening = TestFactories.Load<CutsceneSequence>(OpeningPath);
		using ISceneRunner runner = TestFactories.LoadScene(PlayerScenePath);
		var player = (CutscenePlayer)runner.Scene();
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		SceneTree tree = player.GetTree();
		Node running = tree.CurrentScene;
		tree.CurrentScene = player;
		try
		{
			var audio = GameSession.Instance.GetNode<AudioController>("AudioController");
			SignalBus.EmitStorySoundEmitted(opening.Soundtrack, player);
			AudioStreamPlayer first = audio.StoryVoiceA.Playing ? audio.StoryVoiceA : audio.StoryVoiceB;
			tree.Paused = true;
			AssertBool(first.StreamPaused).IsTrue();
			tree.Paused = false;
			AssertBool(first.StreamPaused).IsFalse();

			// The player moves on early and skips the rest before the first voice has faded out.
			SignalBus.EmitStorySoundEmitted(opening.Soundtrack, player, 30f);
			await TestFactories.AwaitPhysicsSeconds(runner, audio.StoryFadeSeconds * 0.25f);
			AssertBool(audio.StoryVoiceA.Playing && audio.StoryVoiceB.Playing).IsTrue();
			SignalBus.EmitStorySoundEmitted(null, player);
			await TestFactories.AwaitPhysicsSeconds(runner, audio.StoryFadeSeconds + 0.1f);
			AssertBool(audio.StoryVoiceA.Playing || audio.StoryVoiceB.Playing).IsFalse();
		}
		finally
		{
			tree.Paused = false;
			tree.CurrentScene = running;
		}
	}

	/// <summary>A story is cut like a film: its soundtrack is one piece, and a blow may shake the picture before the one it belongs to.</summary>
	[TestCase]
	public async Task SoundAndShakesFollowTheStoryAcrossItsPictures()
	{
		CharacterCatalog catalog = TestFactories.Load<CharacterCatalog>(CharacterCatalog.DefaultCatalogPath);
		CutsceneSequence opening = TestFactories.Load<CutsceneSequence>(OpeningPath);
		var blow = new CutsceneShake { At = -0.5f, Strength = 0.01f, Seconds = 0.4f };
		CutsceneBeat first = (CutsceneBeat)opening.Beats[0].Duplicate(), second = (CutsceneBeat)opening.Beats[1].Duplicate();
		first.Duration = 1f;
		second.Shakes = [blow];
		var story = new CutsceneSequence { Beats = [first, second], Soundtrack = opening.Soundtrack };

		using ISceneRunner runner = TestFactories.LoadScene(PlayerScenePath);
		var player = (CutscenePlayer)runner.Scene();
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		SceneTree tree = player.GetTree();
		Node running = tree.CurrentScene;
		tree.CurrentScene = player;
		try
		{
			player.Start(story, catalog.DefaultClass);
			var audio = GameSession.Instance.GetNode<AudioController>("AudioController");
			await TestFactories.AwaitPhysicsSeconds(runner, 0.4f);
			AssertVector(player.SlideStage.ShakeOffset).IsEqual(Vector2.Zero);
			await TestFactories.AwaitPhysicsSeconds(runner, 0.2f);
			AssertInt(player.CurrentBeatIndex).IsEqual(0);
			AssertFloat(player.SlideStage.ShakeOffset.Length()).IsGreater(0f);

			await TestFactories.AwaitPhysicsUntil(runner, () => player.CurrentBeatIndex == 1, 2f);
			AssertObject(audio.StorySound).IsEqual(opening.Soundtrack.Variants[0]);
			await TestFactories.AwaitPhysicsFrames(runner, 2);
			AssertVector(player.SlideStage.ShakeOffset).IsEqual(Vector2.Zero);
			player.Skip();
		}
		finally
		{
			tree.CurrentScene = running;
		}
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
		var beat = (CutsceneBeat)authored.Beats[6].Duplicate(true);
		beat.Duration = 4.0f;
		var fastSlide = new CutsceneSequence { Beats = [beat] };

		using ISceneRunner runner = TestFactories.LoadScene(PlayerScenePath);
		var player = (CutscenePlayer)runner.Scene();
		await TestFactories.AwaitPhysicsFrames(runner, 2);

		player.Start(fastSlide, catalog.DefaultClass);
		AssertInt(player.CaptionBand.SentenceCount).IsEqual(2);
		AssertInt(player.CaptionBand.ActiveSentenceIndex).IsEqual(0);
		AssertInt(player.CaptionBand.VisibleWordCount).IsEqual(0);
		int firstSentenceWords = player.CaptionBand.ActiveSentenceText.Split(' ').Length;

		await TestFactories.AwaitPhysicsSeconds(runner, 0.70f);
		AssertInt(player.CaptionBand.ActiveSentenceIndex).IsEqual(0);
		int midWords = player.CaptionBand.VisibleWordCount;
		AssertBool(midWords > 0 && midWords < firstSentenceWords).IsTrue();

		await TestFactories.AwaitPhysicsUntil(runner, () => player.CaptionBand.ActiveSentenceIndex == 1, 4);
		AssertString(player.CaptionBand.ActiveSentenceText)
			.IsEqual("Centuries turned, until the Long Night faded into little more than a fireside tale.");
	}

	[TestCase]
	public async Task AllCutsceneBeatsHaveNonEmptyCaptionsAndValidVoiceTimings()
	{
		CharacterCatalog catalog = TestFactories.Load<CharacterCatalog>(CharacterCatalog.DefaultCatalogPath);
		CutsceneSequence opening = TestFactories.Load<CutsceneSequence>(OpeningPath);
		CutsceneSequence closing = TestFactories.Load<CutsceneSequence>(ClosingPath);

		foreach (CutsceneSequence seq in new[] { opening, closing })
		{
			AssertBool(seq.Music.Validate(out string musicError)).OverrideFailureMessage(musicError).IsTrue();
			AssertBool(seq.Soundtrack.Validate(out string soundError)).OverrideFailureMessage(soundError).IsTrue();
			// A soundtrack mixed for other durations would drift off its pictures.
			AssertFloat(seq.Soundtrack.Variants[0].GetLength()).IsEqualApprox(seq.Beats.Sum(beat => beat.Duration), 0.1);
			foreach (CutsceneBeat beat in seq.Beats)
			{
				AssertString(beat.Caption).IsNotEmpty();
				AssertObject(beat.VoiceTrack?.Clip).IsNotNull();
				string[] lines = beat.Caption.Split('\n', System.StringSplitOptions.RemoveEmptyEntries | System.StringSplitOptions.TrimEntries);
				int words = lines.Sum(l => l.Split(' ', System.StringSplitOptions.RemoveEmptyEntries).Length);
				AssertInt(beat.VoiceTrack.WordStartTimes.Length).IsEqual(words);
				AssertInt(beat.VoiceTrack.WordEndTimes.Length).IsEqual(words);
				AssertInt(beat.VoiceTrack.SentenceEndTimes.Length).IsEqual(lines.Length);
			}
		}

		CutsceneBeat kickerBeat = closing.Beats[6];
		var classCaptions = catalog.Classes.Select(c => kickerBeat.ResolveCaption(c.Id)).ToArray();
		AssertInt(classCaptions.Distinct().Count()).IsEqual(catalog.Classes.Count);
		foreach (CharacterClass cls in catalog.Classes)
		{
			CutsceneVoiceTrack clsTrack = kickerBeat.ResolveVoiceTrack(cls.Id);
			AssertObject(clsTrack?.Clip).IsNotNull();
			string[] clsLines = kickerBeat.ResolveCaption(cls.Id).Split('\n', System.StringSplitOptions.RemoveEmptyEntries | System.StringSplitOptions.TrimEntries);
			int clsWords = clsLines.Sum(l => l.Split(' ', System.StringSplitOptions.RemoveEmptyEntries).Length);
			AssertInt(clsTrack.WordStartTimes.Length).IsEqual(clsWords);
			AssertInt(clsTrack.WordEndTimes.Length).IsEqual(clsWords);
			AssertInt(clsTrack.SentenceEndTimes.Length).IsEqual(clsLines.Length);
		}

		using ISceneRunner runner = TestFactories.LoadScene(PlayerScenePath);
		var player = (CutscenePlayer)runner.Scene();
		await TestFactories.AwaitPhysicsFrames(runner, 2);

		player.Start(opening, catalog.DefaultClass);
		AssertInt(player.CaptionBand.VisibleWordCount).IsEqual(0);
		int firstSentenceWords = player.CaptionBand.ActiveSentenceText.Split(' ').Length;
		await TestFactories.AwaitPhysicsSeconds(runner, 1.2f);
		AssertInt(player.CaptionBand.VisibleWordCount).IsEqual(0);

		await TestFactories.AwaitPhysicsSeconds(runner, 2.5f);
		AssertInt(player.CaptionBand.ActiveSentenceIndex).IsEqual(0);
		int midWords = player.CaptionBand.VisibleWordCount;
		AssertBool(midWords > 0 && midWords < firstSentenceWords).IsTrue();

		float lingerWait = Mathf.Max(0.2f, opening.Beats[0].Duration - 0.30f - 3.70f);
		await TestFactories.AwaitPhysicsSeconds(runner, lingerWait);
		AssertInt(player.CurrentBeatIndex).IsEqual(0);
		AssertBool(player.SlideStage.IsShowing).IsTrue();
		AssertInt(player.CaptionBand.VisibleWordCount).IsEqual(0);
	}

	[TestCase]
	public async Task ClosingDawnCutsceneShowsEndgameGearExtinguishesTorchesAndUsesClassKicker()
	{
		CharacterCatalog catalog = TestFactories.Load<CharacterCatalog>(CharacterCatalog.DefaultCatalogPath);
		CutsceneSequence authored = TestFactories.Load<CutsceneSequence>(ClosingPath);
		AssertInt(authored.Beats.Length).IsEqual(8);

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

			await TestFactories.AwaitPhysicsUntil(runner, () => player.CurrentBeatIndex == 7, 2);
			AssertBool(player.SlideStage.IsShowing).IsTrue();
			AssertBool(player.CaptionBand.IsShowing).IsTrue();
			AssertString(player.CaptionBand.ActiveText).IsEqual(authored.Beats[7].Caption);

			await TestFactories.AwaitPhysicsUntil(runner, () => finishedCount == 1, 3);
			player.Finished -= OnFinished;
			AssertBool(player.IsPlaying).IsFalse();
			AssertBool(player.SlideStage.IsShowing).IsFalse();
			AssertBool(player.CaptionBand.IsShowing).IsFalse();
			AssertInt(player.CurrentBeatIndex).IsEqual(8);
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
			fast.Beats[10].Duration = 1.6f;
			fast.Beats[10].CameraTweenSeconds = 0.5f;
			fast.Beats[10].HeroEyeCueDelay = 0.25f;
			fast.Beats[11].Duration = 0.1f;

			player.Start(fast, characterClass);
			AssertBool(player.Stage.Hero.Eyes.HasEyes).IsTrue();

			await TestFactories.AwaitPhysicsUntil(runner, () => player.CurrentBeatIndex == 10, 2);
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
	public async Task OpeningCloseUpGlancesAsideWithoutSpinningTheHero()
	{
		CharacterCatalog catalog = TestFactories.Load<CharacterCatalog>(CharacterCatalog.DefaultCatalogPath);
		CutsceneSequence authored = TestFactories.Load<CutsceneSequence>(OpeningPath);
		var standoff = (CutsceneBeat)authored.Beats.Single(beat => beat.HeroStandoffPose).Duplicate();
		CutsceneBeat closeUp = authored.Beats.Single(beat => beat.HeroTurnDeltaDegrees != 0f);
		standoff.Duration = 0.5f;
		var story = new CutsceneSequence { Beats = [standoff, closeUp], UseDescentGateStage = authored.UseDescentGateStage };

		using ISceneRunner runner = TestFactories.LoadScene(PlayerScenePath);
		var player = (CutscenePlayer)runner.Scene();
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		player.Start(story, catalog.DefaultClass);
		HeroShowcase hero = player.Stage.Hero;
		Vector3 facing = hero.GlobalBasis.Z;
		// The hero faces half a turn, which reads back as 180° or -180° depending on the processor's rounding.
		hero.Rotation = new Vector3(0f, -hero.Rotation.Y, 0f);

		await TestFactories.AwaitPhysicsUntil(runner, () => player.CurrentBeatIndex == 1, 2);
		float widestTurn = 0f;
		for (int frame = 0; frame < 120; frame++)
		{
			await TestFactories.AwaitPhysicsFrames(runner, 1);
			widestTurn = Mathf.Max(widestTurn, Mathf.RadToDeg(facing.AngleTo(hero.GlobalBasis.Z)));
		}

		AssertFloat(widestTurn).IsEqualApprox(Mathf.Abs(closeUp.HeroTurnDeltaDegrees), 1f);
		AssertFloat(Mathf.RadToDeg(facing.AngleTo(hero.GlobalBasis.Z))).IsLess(1f);
	}

	[TestCase]
	public async Task SessionDrivenOpeningSkipPauseAndAndroidBackWork()
	{
		using var sessionGuard = new ScratchSaves();
		var sceneChanges = new System.Collections.Generic.List<string>();
		GameSession.Instance.SceneChangeOverride = path => sceneChanges.Add(path);
		bool originalQuitOnBack = ((SceneTree)Engine.GetMainLoop()).QuitOnGoBack;

		GameSession.Instance.StartNewGame(1, "mage", 9001);
		AssertString(sceneChanges.LastOrDefault() ?? "").IsEqual(GameSession.CutsceneScenePath);
		AssertObject(GameSession.Instance.PendingCutscene).IsEqual(GameSession.PendingCutsceneKind.Opening);
		AssertBool(GameSession.Instance.PendingFirstDescentDoorClose).IsFalse();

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
			AssertBool(GameSession.Instance.PendingFirstDescentDoorClose).IsTrue();
			AssertString(sceneChanges.LastOrDefault() ?? "").IsEqual(GameSession.GameplayScenePath);
		}

		AssertBool(GameSession.Instance.ConsumeFirstDescentDoorClose()).IsTrue();
		AssertBool(GameSession.Instance.ConsumeFirstDescentDoorClose()).IsFalse();
		AssertBool(((SceneTree)Engine.GetMainLoop()).QuitOnGoBack).IsEqual(originalQuitOnBack);
	}

	[TestCase]
	public async Task ClosingDoorLightBeamNarrowsAndFreesItselfInSimulatedTime()
	{
		PackedScene beamScene = TestFactories.Load<PackedScene>(ClosingBeamPath);
		var beam = beamScene.Instantiate<ClosingDoorLightBeam>();
		beam.HoldSeconds = 0.1f;
		beam.CloseSeconds = 0.35f;

		using ISceneRunner runner = TestFactories.LoadScene(PlayerScenePath);
		runner.Scene().AddChild(beam);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertFloat(beam.OpenAmount).IsEqual(1f);
		AssertBool(beam.HasClosed).IsFalse();
		AssertObject(beam.LeftDoorLeaf).IsNotNull();
		AssertObject(beam.RightDoorLeaf).IsNotNull();
		float openLeftX = beam.LeftDoorLeaf.Position.X;
		float openRightX = beam.RightDoorLeaf.Position.X;
		AssertFloat(openLeftX).IsLess(-0.7f);
		AssertFloat(openRightX).IsGreater(0.7f);

		await TestFactories.AwaitPhysicsUntil(runner, () => beam.OpenAmount < 0.6f && beam.OpenAmount > 0.05f, 2);
		AssertFloat(beam.LeftDoorLeaf.Position.X).IsGreater(openLeftX);
		AssertFloat(beam.RightDoorLeaf.Position.X).IsLess(openRightX);
		await TestFactories.AwaitPhysicsUntil(runner, () => !GodotObject.IsInstanceValid(beam), 2);
	}

	[TestCase]
	public async Task RealmBannerShowsOnRealmFirstFloorDescentAndStaysHiddenOtherwise()
	{
		using var sessionGuard = new ScratchSaves();
		GameSession.Instance.SceneChangeOverride = _ => { };
		GameSession.Instance.BeginRun(1, "knight", 7001, depth: 1);
		GameSession.Instance.FinishOpeningCutscene();
		AssertBool(GameSession.Instance.PendingFirstDescentDoorClose).IsTrue();

		using (ISceneRunner runner = TestFactories.LoadScene(MainScenePath))
		{
			await TestFactories.AwaitPhysicsFrames(runner, 4);
			var main = (Main)runner.Scene();
			var level = main.GetNode<Level>("Level");
			AssertObject(main.Hud.RealmBanner).IsNotNull();
			AssertBool(main.Hud.RealmBanner.IsShowing).IsTrue();
			AssertString(main.Hud.RealmBanner.DisplayedName).IsEqual("The Garrison");
			AssertBool(GameSession.Instance.PendingFirstDescentDoorClose).IsFalse();
			AssertInt(level.FindChildren("*", nameof(ClosingDoorLightBeam), true, false).OfType<ClosingDoorLightBeam>().Count()).IsEqual(1);
		}

		GameSession.Instance.BeginRun(1, "knight", 7001, depth: 6);
		using (ISceneRunner runner = TestFactories.LoadScene(MainScenePath))
		{
			await TestFactories.AwaitPhysicsFrames(runner, 4);
			var main = (Main)runner.Scene();
			AssertBool(main.Hud.RealmBanner.IsShowing).IsTrue();
			AssertString(main.Hud.RealmBanner.DisplayedName).IsEqual("The Prison");
			AssertInt(main.GetNode<Level>("Level").FindChildren("*", nameof(ClosingDoorLightBeam), true, false).OfType<ClosingDoorLightBeam>().Count()).IsEqual(0);
		}

		GameSession.Instance.BeginRun(1, "knight", 7001, depth: 2);
		using (ISceneRunner runner = TestFactories.LoadScene(MainScenePath))
		{
			await TestFactories.AwaitPhysicsFrames(runner, 4);
			var main = (Main)runner.Scene();
			AssertBool(main.Hud.RealmBanner.IsShowing).IsFalse();
		}
	}

	[TestCase]
	public async Task StorybookDipToBlackTransitionDipsAndRevealsNextSlide()
	{
		CharacterCatalog catalog = TestFactories.Load<CharacterCatalog>(CharacterCatalog.DefaultCatalogPath);
		CutsceneSequence authored = TestFactories.Load<CutsceneSequence>(OpeningPath);
		AssertObject(authored.Beats[1].Slide.Mood).IsEqual(StorybookSlideMood.DyingDusk);
		AssertObject(authored.Beats[2].Slide.Mood).IsEqual(StorybookSlideMood.EndlessDark);
		AssertFloat(authored.Beats[2].Slide.CrossfadeSeconds).IsGreater(0f);
		AssertFloat(authored.Beats[3].Slide.CrossfadeSeconds).IsEqual(0f);
		AssertFloat(authored.Beats[3].Slide.DipToBlackSeconds).IsEqual(0f);
		AssertFloat(authored.Beats[6].Slide.StartPan.Y).IsGreater(authored.Beats[6].Slide.EndPan.Y);
		AssertBool(authored.Beats[9].TriggerTremor).IsFalse();

		var fast = FastCopy(authored, duration: 0.25f, move: 0.1f);
		fast.Beats[2].Duration = 1.2f;
		fast.Beats[2].Slide.DipToBlackSeconds = 0.3f;
		fast.Beats[2].Slide.CrossfadeSeconds = 0f;

		using ISceneRunner runner = TestFactories.LoadScene(PlayerScenePath);
		var player = (CutscenePlayer)runner.Scene();
		await TestFactories.AwaitPhysicsFrames(runner, 2);

		player.Start(fast, catalog.DefaultClass);
		await TestFactories.AwaitPhysicsUntil(runner, () => player.CurrentBeatIndex == 2, 2);
		AssertBool(player.SlideStage.IsDippingToBlack).IsTrue();

		await TestFactories.AwaitPhysicsSeconds(runner, 0.35f);
		AssertBool(player.SlideStage.IsDippingToBlack).IsFalse();
		AssertBool(player.SlideStage.IsShowing).IsTrue();
	}

	[TestCase]
	public async Task SlideVoiceTrackWaitsForTextDelayAndOffsetsSpeakerAlignedCaptions()
	{
		CharacterCatalog catalog = TestFactories.Load<CharacterCatalog>(CharacterCatalog.DefaultCatalogPath);
		CutsceneSequence authored = TestFactories.Load<CutsceneSequence>(OpeningPath);
		var slide = (StorybookSlideProfile)authored.Beats[0].Slide.Duplicate();
		slide.TextDelaySeconds = 1.0f;

		var voiceTrack = new CutsceneVoiceTrack
		{
			Clip = new AudioStreamWav
			{
				Data = new byte[4800],
				MixRate = 48000,
				Format = AudioStreamWav.FormatEnum.Format16Bits,
			},
			WordStartTimes = [0.0f, 0.35f, 0.75f],
			WordEndTimes = [0.30f, 0.70f, 1.20f],
			SentenceEndTimes = [1.20f],
		};
		var beat = new CutsceneBeat
		{
			Duration = 6.0f,
			Caption = "Dawn breaks softly.",
			Slide = slide,
			VoiceTrack = voiceTrack,
		};
		var sequence = new CutsceneSequence { Beats = [beat] };

		using ISceneRunner runner = TestFactories.LoadScene(PlayerScenePath);
		var player = (CutscenePlayer)runner.Scene();
		await TestFactories.AwaitPhysicsFrames(runner, 2);

		player.Start(sequence, catalog.DefaultClass);
		AssertBool(player.IsVoicePending).IsTrue();
		AssertInt(player.CaptionBand.VisibleWordCount).IsEqual(0);

		await TestFactories.AwaitPhysicsSeconds(runner, 0.6f);
		AssertBool(player.IsVoicePending).IsTrue();
		AssertInt(player.CaptionBand.VisibleWordCount).IsEqual(0);

		await TestFactories.AwaitPhysicsSeconds(runner, 0.85f);
		AssertBool(player.IsVoicePending).IsFalse();
		AssertInt(player.CaptionBand.VisibleWordCount).IsGreater(0);
	}

	[TestCase]
	public async Task LoadingScreenCoverBlackBlocksInputWhilePausedAndRevealBlackReleasesIt()
	{
		LoadingScreen loading = LoadingScreen.Instance;
		AssertObject(loading).IsNotNull();

		using ISceneRunner runner = TestFactories.LoadScene(PlayerScenePath);
		await TestFactories.AwaitPhysicsFrames(runner, 2);

		SceneTree tree = loading.GetTree();
		bool wasPaused = tree.Paused;
		try
		{
			tree.Paused = true;
			Task coverTask = loading.CoverBlack(0.08f);
			AssertBool(loading.IsBlockingInput).IsTrue();
			AssertObject(loading.BlackCurtain.MouseFilter).IsEqual(Control.MouseFilterEnum.Stop);

			await TestFactories.AwaitPhysicsUntil(runner, () => coverTask.IsCompleted, 2);
			await coverTask;

			loading.RevealBlack(0.15f, 0.0f);
			AssertBool(loading.IsBlockingInput).IsFalse();
			AssertObject(loading.BlackCurtain.MouseFilter).IsEqual(Control.MouseFilterEnum.Ignore);
		}
		finally
		{
			tree.Paused = wasPaused;
			loading.Dismiss();
		}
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
}
