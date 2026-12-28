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
		AssertInt(authored.Beats.Length).IsEqual(4);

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
			AssertBool(player.Stage.IsDawnMood).IsFalse();
			AssertBool(player.Stage.DawnSunLight.Visible).IsFalse();
			AssertBool(player.Stage.OpeningRimLight.Visible).IsTrue();
			AssertBool(player.Stage.AbyssLight.Visible).IsTrue();
			AssertBool(player.Stage.SunShafts.Visible).IsFalse();
			AssertObject(player.Stage.Camera.Projection).IsEqual(Camera3D.ProjectionType.Perspective);
			AssertString(player.CaptionLabel.Text).IsEqual(authored.Beats[0].Caption);

			Vector3 beat0CamStart = player.Stage.Camera.GlobalPosition;
			await TestFactories.AwaitPhysicsUntil(runner, () => player.CurrentBeatIndex == 1, 2);
			Vector3 beat1Cam = player.Stage.Camera.GlobalPosition;
			AssertBool(beat0CamStart.DistanceTo(beat1Cam) > 0.5f).IsTrue();

			await TestFactories.AwaitPhysicsUntil(runner, () => finishedCount == 1, 3);
			player.Finished -= OnFinished;

			AssertBool(player.IsPlaying).IsFalse();
			AssertBool(player.CaptionPanel.Visible).IsFalse();
			AssertInt(player.CurrentBeatIndex).IsEqual(4);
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
		AssertInt(finishedCount).IsEqual(1);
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
			AssertString(player.CaptionLabel.Text).IsEqual(authored.Beats[6].ResolveCaption(characterClass.Id));
			AssertFloat(Mathf.Abs(player.Stage.Hero.GlobalPosition.Y)).IsLess(0.05f);

			await TestFactories.AwaitPhysicsUntil(runner, () => finishedCount == 1, 3);
			player.Finished -= OnFinished;
			AssertBool(player.IsPlaying).IsFalse();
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
			fast.Beats[2].Duration = 1.6f;
			fast.Beats[2].CameraTweenSeconds = 0.5f;
			fast.Beats[2].HeroEyeCueDelay = 0.25f;
			fast.Beats[3].Duration = 0.1f;

			player.Start(fast, characterClass);
			AssertBool(player.Stage.Hero.Eyes.HasEyes).IsTrue();

			await TestFactories.AwaitPhysicsUntil(runner, () => player.CurrentBeatIndex == 2, 2);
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
