using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

/// <summary>
/// Coordinates game flow between menus, gameplay, and save slots. A run saves on arrival at every floor and when the
/// player leaves the game, never on demand mid-floor. Death or shattering the World-Anchor ends it for good: its save
/// becomes an ended record that the menu can show but not continue.
/// </summary>
public partial class GameSession : Node
{
	public static GameSession Instance { get; private set; }

	public const string MenuScenePath = "res://scenes/menu/main_menu.tscn";
	public const string GameplayScenePath = "res://scenes/main/main.tscn";
	public const string CutsceneScenePath = "res://scenes/cutscenes/cutscene_player.tscn";

	public enum PendingCutsceneKind
	{
		None = 0,
		Opening = 1,
		ClosingDawn = 2,
	}

	public PendingCutsceneKind PendingCutscene { get; private set; }
	public bool PendingFirstDescentDoorClose { get; private set; }
	public Inventory VictoryInventory { get; private set; }
	/// <summary>Test hook: intercepts full-tree scene changes while running under the GdUnit4 scene runner.</summary>
	internal Action<string> SceneChangeOverride { get; set; }

	public int ActiveSlotId { get; private set; }
	public uint ActiveDungeonDepth { get; private set; } = 1;
	public bool IsGameActive => ActiveSlotId > 0;

	/// <summary>
	/// True once the active run has ended in death or victory: its slot holds the completion record and nothing saves or
	/// continues the run again.
	/// </summary>
	public bool IsRunOver => _activeSave != null && _activeSave.Outcome != RunOutcome.InProgress;

	/// <summary>
	/// What the run had reached when it ended in death or victory, for the end screen; null while active. A scene run
	/// without a game gets a record too, which is never written.
	/// </summary>
	public SaveSlotMetadata EndedRun { get; private set; }

	private RunState _run;

	/// <summary>
	/// The active run, handed to each level. Starting or loading a game creates it; anything that plays without one
	/// (a scene run directly, or back at the menu) gets a fresh randomly seeded run on first use. UI-wide item display
	/// reads identification from here; gameplay reads it from its level.
	/// </summary>
	public RunState Run => _run ??= new RunState(RunState.CreateSeed());

	/// <summary>Debug harnesses: replaces the active run with an unsaved one, so gameplay and UI share its state.</summary>
	public void StartUnsavedRun(ulong runSeed)
	{
		if (IsGameActive) throw new InvalidOperationException("An unsaved run cannot replace an active game.");
		_run = new RunState(runSeed);
	}

	/// <summary>Id of the run's character class; empty when no game is active.</summary>
	public string ActiveCharacterClassId { get; private set; } = "";

	/// <summary>
	/// The run's character class, resolved from the catalog at game start. Null when no
	/// game is active (e.g. running main.tscn directly), in which case the player keeps
	/// its authored appearance and stats.
	/// </summary>
	public CharacterClass ActiveCharacterClass { get; private set; }

	private CharacterCatalog _characterCatalog;

	public enum LevelTravelDirection
	{
		Up = 1,
		Down = 2
	}

	public LevelTravelDirection? PendingTravelDirection { get; private set; }
	/// <summary>When the stair-arrival lock lifts, on <see cref="FrameClock"/>; zero when no arrival holds it.</summary>
	private double _stairUnlockAt;
	private const double StairArrivalLockSeconds = 1.0;

	private SaveGame _activeSave;
	private SaveGame _pendingLoadedSave;
	private bool _isSceneTransitioning;
	private bool _saveAfterNextSpawn;
	private FloorProfile _pendingDebugProfileOverride;

	/// <summary>True while reloading a saved in-floor position rather than entering a floor via stairs.</summary>
	internal bool IsRestoringSavedFloor => _pendingLoadedSave?.Player?.ApplyTransform == true;

	/// <summary>Autoloads are built before the engine loads the startup scene, which no load boundary precedes.</summary>
	public GameSession() => ResourceCacheGuard.BeginStartup();

	public override void _Ready()
	{
		ResourceCacheGuard.EndStartup();
		if (Instance != null && GodotObject.IsInstanceValid(Instance))
		{
			GD.PrintErr("Multiple GameSession instances detected.");
			QueueFree();
			return;
		}

		Instance = this;
		ProcessMode = ProcessModeEnum.Always;

		this.SubscribeUntilExit(
			SignalBus.Instance,
			signalBus =>
			{
				signalBus.PlayerSpawned += OnPlayerSpawned;
				signalBus.PlayerDeath += OnPlayerDeath;
				signalBus.RunVictory += OnRunVictory;
			},
			signalBus =>
			{
				signalBus.PlayerSpawned -= OnPlayerSpawned;
				signalBus.PlayerDeath -= OnPlayerDeath;
				signalBus.RunVictory -= OnRunVictory;
			});
	}

	/// <summary>Android Back from System exits only after the current run is safe.</summary>
	public bool SaveAndExit()
	{
		if (!SaveRun(interrupt: true)) return false;
		GetTree().Quit();
		return true;
	}

	private bool _pausedForApplication;

	public override void _Notification(int what)
	{
		// Closing the window leaves the game, so the run is saved to continue from here.
		if (what == NotificationWMCloseRequest)
		{
			SaveRun(interrupt: true);
		}
		else if (what == NotificationApplicationPaused && IsGameActive && !IsRunOver && IsInsideTree())
		{
			SaveRun(interrupt: true);
			if (!GetTree().Paused)
			{
				_pausedForApplication = true;
				GetTree().Paused = true;
			}
		}
		else if (what == NotificationApplicationResumed && _pausedForApplication)
		{
			_pausedForApplication = false;
			GetTree().Paused = false;
		}
	}

	public override void _ExitTree()
	{
		if (Instance == this)
		{
			Instance = null;
		}

		base._ExitTree();
	}

	/// <summary>Starts a run in <paramref name="slotId"/>; <paramref name="seed"/> replays a known run instead of a fresh one.</summary>
	public void StartNewGame(int slotId, string characterClassId = null, ulong? seed = null)
	{
		if (_isSceneTransitioning)
		{
			return;
		}

		BeginRun(slotId, characterClassId, seed);
		EnterCutscene(PendingCutsceneKind.Opening);
	}

	/// <summary>Leaves the opening cutscene for Floor 1 gameplay.</summary>
	public void FinishOpeningCutscene()
	{
		PendingCutscene = PendingCutsceneKind.None;
		PendingFirstDescentDoorClose = true;
		EnterGameplay();
	}

	/// <summary>Consumes the one-time Depth 1 closing-door beam trigger set when finishing the opening cutscene.</summary>
	public bool ConsumeFirstDescentDoorClose()
	{
		if (!PendingFirstDescentDoorClose)
		{
			return false;
		}
		PendingFirstDescentDoorClose = false;
		return true;
	}

	/// <summary>Transitions from Depth 25's World-Anchor climax to the Closing Dawn bookend cutscene.</summary>
	public void EnterClosingCutscene() => EnterCutscene(PendingCutsceneKind.ClosingDawn);

	private void EnterCutscene(PendingCutsceneKind kind)
	{
		PendingCutscene = kind;
		if (SceneChangeOverride != null)
		{
			GetTree().Paused = false;
			SignalBus.EmitGamePaused(false);
			LoadingScreen.Instance?.Dismiss();
			SceneChangeOverride(CutsceneScenePath);
			return;
		}
		TransitionToCutsceneAsync(kind);
	}

	private async void TransitionToCutsceneAsync(PendingCutsceneKind kind)
	{
		if (_isSceneTransitioning)
		{
			return;
		}

		_isSceneTransitioning = true;
		SignalBus.EmitGamePaused(true);
		GetViewport()?.GuiReleaseFocus();
		bool fadeFromMenu = kind == PendingCutsceneKind.Opening && LoadingScreen.Instance != null && FindPlayer() == null;
		if (fadeFromMenu)
		{
			GetTree().Paused = true;
			await LoadingScreen.Instance.CoverBlack(0.75f);
		}
		else
		{
			// Not paused: the scene changes within this frame, and a pause would tear a gap into the soundtrack that
			// carries the World-Anchor's shatter into the ending.
			LoadingScreen.Instance?.Dismiss();
		}
		ResourceCacheGuard.LoadProtected(() => GetTree().ChangeSceneToFile(CutsceneScenePath));
		GetTree().Paused = false;
		SignalBus.EmitGamePaused(false);
		_isSceneTransitioning = false;
	}

	/// <summary>
	/// Sets up a fresh run in <paramref name="slotId"/> without changing scenes. The slot keeps its previous save until
	/// the run arrives on its first floor and saves there.
	/// </summary>
	internal void BeginRun(int slotId, string characterClassId = null, ulong? seed = null, uint depth = 1)
	{
		SaveService.GetSlotPath(slotId);
		ClearSession();
		ActiveSlotId = slotId;
		ActiveDungeonDepth = Math.Max(1u, depth);
		ResolveCharacterClass(characterClassId);
		_run = new RunState(seed ?? RunState.CreateSeed(), startingGear: ActiveCharacterClass?.StartingGear);
		GD.Print($"Starting run with seed {Run.RunSeed}.");
		PendingTravelDirection = LevelTravelDirection.Down;
		_saveAfterNextSpawn = true;

		// The hero knows their own supplies: class starting consumables are never disguised.
		foreach (string typeId in ActiveCharacterClass?.PreIdentifiedTypeIds ?? Array.Empty<string>())
		{
			Run.Identification.Identify(typeId);
		}

		string now = DateTime.UtcNow.ToString("O");
		_activeSave = new SaveGame
		{
			SlotId = slotId,
			RunId = Guid.NewGuid().ToString("N"),
			CreatedAtUtc = now,
			SavedAtUtc = now,
			CharacterClassId = ActiveCharacterClassId,
			Seed = Run.RunSeed,
			DungeonDepth = ActiveDungeonDepth,
		};
	}

	/// <summary>Opens the gameplay scene behind the loading screen; the first floor's arrival reveals it.</summary>
	private async void EnterGameplay()
	{
		GetTree().Paused = false;
		// The menu stays up under the card until the scene changes; nothing on it may act meanwhile.
		GetViewport().GuiReleaseFocus();
		if (SceneChangeOverride != null)
		{
			SceneChangeOverride(GameplayScenePath);
			return;
		}
		_isSceneTransitioning = true;
		await CoverScreen();
		// Keep drawing the depth card while resources load. Instantiate on the main thread. The load spans frames, so it
		// cannot run without collections; settling first keeps the menu's dropped wrappers from racing it.
		ResourceCacheGuard.Settle();
		if (ResourceLoader.LoadThreadedRequest(GameplayScenePath, "PackedScene") == Error.Ok)
		{
			while (ResourceLoader.LoadThreadedGetStatus(GameplayScenePath) == ResourceLoader.ThreadLoadStatus.InProgress)
				await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
			if (ResourceLoader.LoadThreadedGet(GameplayScenePath) is PackedScene scene
				&& GetTree().ChangeSceneToPacked(scene) == Error.Ok) return;
		}
		GD.PushError("Could not load the gameplay scene.");
		ReturnToMenu();
	}

	/// <summary>
	/// Debug: configures an unsaved run at <paramref name="runSeed"/> and <paramref name="depth"/>, optionally pinning
	/// <paramref name="profileOverride"/> for the starting floor without entering gameplay.
	/// </summary>
	internal void PrepareUnsavedFloor(ulong runSeed, uint depth, FloorProfile profileOverride = null)
	{
		ClearSession();
		_run = new RunState(runSeed);
		ActiveDungeonDepth = Math.Max(1u, depth);
		_pendingDebugProfileOverride = profileOverride;
	}

	/// <summary>
	/// Debug: the next hero to spawn wears the class named <paramref name="characterClassId"/>, its model, stats and starting
	/// gear, without a run being started, as a shot of the shot recorder asks.
	/// </summary>
	internal void UseCharacterClass(string characterClassId) => ResolveCharacterClass(characterClassId);

	/// <summary>
	/// Debug: launches the production gameplay scene (<c>main.tscn</c>) as an unsaved run on the selected
	/// <paramref name="depth"/>, <paramref name="runSeed"/>, and optional <paramref name="profileOverride"/>.
	/// </summary>
	public void PlayUnsavedFloor(ulong runSeed, uint depth, FloorProfile profileOverride = null)
	{
		if (_isSceneTransitioning)
		{
			return;
		}

		PrepareUnsavedFloor(runSeed, depth, profileOverride);
		string profileLabel = profileOverride?.ResourcePath?.GetFile().GetBaseName() ?? "realm plan";
		GD.Print($"Launching unsaved floor preview in gameplay: depth {ActiveDungeonDepth}, run seed {runSeed}, profile {profileLabel}.");
		EnterGameplay();
	}

	/// <summary>
	/// Debug: starts over from depth 1 with <paramref name="seed"/>, reproducing its floors, encounters, source rewards and
	/// disguises. An active game restarts in its slot and class, replacing that save; otherwise the scene reloads an
	/// unsaved run.
	/// </summary>
	public void ReplayRun(ulong seed)
	{
		if (IsGameActive)
		{
			StartNewGame(ActiveSlotId, ActiveCharacterClassId, seed);
			return;
		}
		if (_isSceneTransitioning)
		{
			return;
		}

		ClearSession();
		_run = new RunState(seed);
		GD.Print($"Replaying unsaved run with seed {seed}.");
		ReloadSceneDeferred();
	}

	/// <summary>Returns false if the menu needs to stay open because the run could not be resumed.</summary>
	public bool LoadGame(int slotId)
	{
		if (_isSceneTransitioning)
		{
			return false;
		}

		SaveGame saveGame = SaveService.Load(slotId);
		if (saveGame == null)
		{
			GD.PrintErr($"No save found in slot {slotId}.");
			return false;
		}
		if (saveGame.Outcome != RunOutcome.InProgress)
		{
			GD.PrintErr($"The run in slot {slotId} has ended and cannot be continued.");
			return false;
		}

		try
		{
			InventorySaveCodec.Restore(saveGame.Player.Inventory);
			foreach (var changes in saveGame.World.ItemChanges)
			{
				foreach (var record in changes.Overrides.Concat(changes.AddedItems)) { ItemSaveCodec.Restore(record.Item); }
			}
		}
		catch (Exception error)
		{
			GD.PushError($"Cannot load item state: {error.Message}");
			return false;
		}

		var identification = new IdentificationService();
		identification.Initialize(saveGame.Seed, saveGame.Identification?.IdentifiedTypeIds, BuildAssignmentMap(saveGame.Identification));
		ClearSession();
		ActiveSlotId = slotId;
		ResolveCharacterClass(saveGame.CharacterClassId);
		_run = new RunState(saveGame.Seed, saveGame.LootRollsConsumed, saveGame.World.ClearedEntityIds, identification,
			ActiveCharacterClass?.StartingGear, saveGame.Statistics);
		ActiveDungeonDepth = saveGame.DungeonDepth;
		PendingTravelDirection = null;
		_activeSave = saveGame;
		_pendingLoadedSave = saveGame;
		_saveAfterNextSpawn = false;
		RestoreNotes(saveGame.Notes);
		EnterGameplay();
		return true;
	}

	/// <summary>Hands the level this run and the floor's saved deltas; a generation failure returns to the menu.</summary>
	public void ConfigureLevel(Level level)
	{
		FloorProfile profileOverride = _pendingDebugProfileOverride;
		_pendingDebugProfileOverride = null;
		level.ConfigureGeneration(Run, ActiveDungeonDepth, FindLevelItemChanges(ActiveDungeonDepth), GetLevelExploration(ActiveDungeonDepth), profileOverride);
		level.SubscribeUntilExit(level, l => l.GenerationFailed += OnGenerationFailed, l => l.GenerationFailed -= OnGenerationFailed);
	}

	private void OnGenerationFailed(string reason) => CallDeferred(MethodName.ReturnToMenu);

	public bool CanUseTransition(LevelTravelDirection direction)
	{
		if (direction == LevelTravelDirection.Up && ActiveDungeonDepth == 1)
		{
			return false;
		}

		if (FrameClock.Seconds < _stairUnlockAt)
		{
			return false;
		}

		return true;
	}

	public void RegisterStairArrival(Player player)
	{
		_stairUnlockAt = FrameClock.Seconds + StairArrivalLockSeconds;
		PendingTravelDirection = null;
	}

	public bool ChangeDungeonDepth(LevelTravelDirection direction)
	{
		if (_isSceneTransitioning || !CanUseTransition(direction)) return false;
		uint depth = direction switch
		{
			LevelTravelDirection.Down when ActiveDungeonDepth < uint.MaxValue => ActiveDungeonDepth + 1,
			LevelTravelDirection.Up when ActiveDungeonDepth > 1 => ActiveDungeonDepth - 1,
			_ => 0,
		};
		return depth != 0 && TravelToDepth(depth, direction);
	}

	/// <summary>Debug travel to an exact floor, preserving the hero, run seed and visited-floor deltas while bypassing stair gates.</summary>
	public bool ChangeDungeonDepthDebug(uint depth)
	{
		if (depth == 0 || depth == ActiveDungeonDepth || CurrentLevel() == null) return false;
		return TravelToDepth(depth, depth > ActiveDungeonDepth ? LevelTravelDirection.Down : LevelTravelDirection.Up);
	}

	/// <summary>Captures the departure once for stair travel and debug jumps, then restores the hero at the destination's arrival.</summary>
	private bool TravelToDepth(uint depth, LevelTravelDirection direction)
	{
		if (_isSceneTransitioning) return false;

		Player player = FindPlayer();
		if (IsRunOver || player == null || player.IsDead)
		{
			return false;
		}

		// Cancel movement/combat actions (such as dodging onto stairs) before capturing, while letting item channels finish cleanly.
		if (!player.InventoryController.IsCommittingItemOperation && CurrentLevel()?.IsCommittingFloorChanges != true
			&& player.ActionGate?.CurrentKind != ActorActionKind.ItemUse)
		{
			player.ActionGate?.CancelCurrent(ActionInterruptReason.Invalidated);
		}

		if (!CanCapture(player))
		{
			return false;
		}

		EnsureActiveSave();
		try
		{
			StoreFloorDeltas();
			_activeSave.Player = PlayerSaveCodec.Capture(player, includeTransform: false);
			Run.CaptureStatistics();
		}
		catch (Exception error)
		{
			GD.PushError($"Cannot leave floor with invalid player or floor state: {error.Message}");
			return false;
		}
		_pendingLoadedSave = _activeSave;
		// Every floor is saved as the hero arrives on it.
		_saveAfterNextSpawn = true;

		ActiveDungeonDepth = depth;
		_pendingDebugProfileOverride = null;

		PendingTravelDirection = direction;
		_activeSave.DungeonDepth = ActiveDungeonDepth;

		GD.Print($"Transitioning {direction} to depth {ActiveDungeonDepth}...");

		_isSceneTransitioning = true;
		CoverAndReloadLevel();

		return true;
	}

	private RevealedLevelSaveData GetLevelExploration(uint dungeonDepth) => _activeSave?.World?.RevealedLevels?
		.FirstOrDefault(level => level.DungeonDepth == dungeonDepth);

	public void ResetCurrentLevelDebugState() => ResetLevelDebugState(ActiveDungeonDepth);

	/// <summary>Reset one floor's deltas for focused debug playtests without changing run depth.</summary>
	public void ResetLevelDebugState(uint depth)
	{
		Run.ForgetCleared(depth);
		if (_activeSave?.World == null)
		{
			return;
		}

		_activeSave.World.RevealedLevels.RemoveAll(level => level.DungeonDepth == depth);
		_activeSave.World.ItemChanges.RemoveAll(level => level.Depth == depth);
		_pendingLoadedSave = null;
	}

	/// <summary>Per-depth differences are applied to freshly regenerated seeded baselines.</summary>
	private LevelItemDeltaSaveData FindLevelItemChanges(uint depth) =>
		_activeSave?.World?.ItemChanges?.FirstOrDefault(change => change.Depth == depth);

	private Level CurrentLevel() => GetTree().CurrentScene?
		.FindChildren("*", "", true, false).OfType<Level>().FirstOrDefault();

	/// <summary>Store the current floor's item and exploration deltas before travel or disk capture.</summary>
	private void StoreFloorDeltas()
	{
		var level = CurrentLevel();
		if (level == null) { return; }
		var (items, exploration) = level.CaptureFloorDeltas();
		_activeSave.World.ItemChanges.RemoveAll(change => change.Depth == items.Depth);
		_activeSave.World.ItemChanges.Add(items);
		if (exploration.DungeonDepth != ActiveDungeonDepth) { return; }
		_activeSave.World.RevealedLevels.RemoveAll(revealed => revealed.DungeonDepth == exploration.DungeonDepth);
		_activeSave.World.RevealedLevels.Add(exploration);
	}

	private void EnsureActiveSave()
	{
		_activeSave ??= new SaveGame
		{
			SlotId = ActiveSlotId,
			RunId = Guid.NewGuid().ToString("N"),
			CreatedAtUtc = DateTime.UtcNow.ToString("O"),
		};
	}

	/// <summary>
	/// Writes the active run to its slot: on arrival at a floor, and when the player leaves the game. Between leaving a
	/// floor and arriving on the next, the hero captured on departure is written instead of the live scene.
	/// <paramref name="interrupt"/> abandons the hero's current action first, so leaving mid-swing still saves; loading
	/// restores a neutral stance anyway. With no game, or an ended run, there is nothing to write, which counts as saved.
	/// </summary>
	private bool SaveRun(bool interrupt = false)
	{
		if (!IsGameActive || IsRunOver || PendingCutscene != PendingCutsceneKind.None)
		{
			return true;
		}

		// A run that has not reached its first floor has nothing to save yet.
		Player player = null;
		bool travelling = _pendingLoadedSave != null;
		if (!travelling)
		{
			player = FindPlayer();
			if (player == null || player.IsDead)
			{
				return false;
			}
			if (interrupt)
			{
				player.ActionGate?.CancelCurrent(ActionInterruptReason.Invalidated);
			}
			if (!CanCapture(player))
			{
				GD.PrintErr("Cannot save while the player is acting or an item operation is committing.");
				return false;
			}
		}

		EnsureActiveSave();
		SaveGame saveGame = _activeSave;
		try
		{
			StampRun(saveGame, ActiveDungeonDepth);
			saveGame.LootRollsConsumed = Run.LootRollsConsumed;
			saveGame.World.ClearedEntityIds = Run.CaptureClearedIds();
			saveGame.Identification = CaptureIdentification();
			saveGame.Notes = CaptureNotes();
			if (player != null)
			{
				StoreFloorDeltas();
				saveGame.Player = PlayerSaveCodec.Capture(player, includeTransform: true);
			}

			if (!SaveService.Save(saveGame))
			{
				return false;
			}
		}
		catch (Exception error)
		{
			GD.PushError($"Cannot capture player or floor state: {error.Message}");
			return false;
		}

		GD.Print($"Saved game to slot {ActiveSlotId}.");
		return true;
	}

	/// <summary>
	/// Leaves the game for the menu, saving the run first unless it has ended. A failed save keeps the player in the
	/// game, so leaving never loses progress.
	/// </summary>
	public bool SaveAndReturnToMenu()
	{
		if (!SaveRun(interrupt: true))
		{
			return false;
		}

		ReturnToMenu();
		return true;
	}

	private void OnPlayerDeath(Player player) => RecordEndedRun(player, RunOutcome.Died);

	private void OnRunVictory(Player player)
	{
		if (!IsRunOver)
		{
			VictoryInventory = player?.Inventory?.CopyEquipped(includeHeld: true, duplicateItems: true);
		}
		RecordEndedRun(player, RunOutcome.Won);
	}

	/// <summary>
	/// Replaces the slot's playable save with an ended run record (death or victory), so the run cannot resume and the
	/// menu can still report how it finished.
	/// </summary>
	private void RecordEndedRun(Player player, RunOutcome outcome)
	{
		if (IsRunOver)
		{
			return;
		}

		// The record keeps only what the end screen and a replay of the run need, not the floors or the inventory.
		var record = new SaveGame
		{
			Outcome = outcome,
			RunId = _activeSave?.RunId ?? string.Empty,
			CreatedAtUtc = _activeSave?.CreatedAtUtc ?? string.Empty,
		};
		StampRun(record, player?.GetAncestorOrNull<Level>()?.Depth ?? ActiveDungeonDepth);
		if (player?.Stats != null)
		{
			record.Player.Stats = player.Stats.CreateSaveData();
		}
		EndedRun = SaveService.ToMetadata(ActiveSlotId, record);
		// A scene run without a game reports its outcome the same way but writes nothing.
		if (!IsGameActive)
		{
			return;
		}

		// Replacing the active save ends the run.
		_activeSave = record;
		_pendingLoadedSave = null;
		if (!SaveService.Save(record) && !SaveService.Delete(ActiveSlotId))
		{
			GD.PushError($"Slot {ActiveSlotId} still holds the ended run's playable save.");
		}
		string status = outcome == RunOutcome.Won ? "victory" : "death";
		GD.Print($"The run in slot {ActiveSlotId} ended in {status} at depth {record.DungeonDepth}.");
	}

	/// <summary>Writes the run's identity, <paramref name="depth"/> and statistics into <paramref name="save"/>.</summary>
	private void StampRun(SaveGame save, uint depth)
	{
		save.Version = SaveGame.CurrentVersion;
		save.SlotId = ActiveSlotId;
		save.CharacterClassId = ActiveCharacterClassId;
		save.SavedAtUtc = DateTime.UtcNow.ToString("O");
		save.Seed = Run.RunSeed;
		save.DungeonDepth = depth;
		save.Statistics = Run.CaptureStatistics();
	}

	private Player FindPlayer() => GetTree().GetNodesInGroup("player").OfType<Player>().FirstOrDefault();

	/// <summary>The hero's state can be captured only between actions and item or floor commits.</summary>
	private bool CanCapture(Player player) => player.ActionGate?.IsBusy != true
		&& !player.InventoryController.IsCommittingItemOperation && CurrentLevel()?.IsCommittingFloorChanges != true;

	public void ReturnToMenu()
	{
		GetTree().Paused = false;
		SignalBus.EmitGamePaused(false);
		// A floor that failed to generate returns here while the loading screen still covers it.
		LoadingScreen.Instance?.Dismiss();
		// The menu should not keep a run active just because this autoload survives
		// scene changes. Clearing here releases save data and prevents stale state reuse.
		ClearSession();
		if (SceneChangeOverride != null)
		{
			SceneChangeOverride(MenuScenePath);
			return;
		}
		ResourceCacheGuard.LoadProtected(() => GetTree().ChangeSceneToFile(MenuScenePath));
	}

	/// <summary>
	/// Resolves the run's class from the catalog. Unknown or empty ids use the catalog's default class.
	/// </summary>
	private void ResolveCharacterClass(string characterClassId)
	{
		_characterCatalog ??= CharacterCatalog.LoadDefault();
		ActiveCharacterClass = _characterCatalog?.FindById(characterClassId);
		if (ActiveCharacterClass == null)
		{
			if (!string.IsNullOrEmpty(characterClassId))
			{
				GD.PrintErr($"Unknown character class '{characterClassId}'; falling back to the default class.");
			}

			ActiveCharacterClass = _characterCatalog?.DefaultClass;
		}

		ActiveCharacterClassId = ActiveCharacterClass?.Id ?? SaveGame.DefaultCharacterClassId;
	}

	/// <summary>Forgets the active run, leaving no game active. Internal so tests can end a run without changing scenes.</summary>
	internal void ClearSession()
	{
		GameLog.ClearPlayerHistory();
		ActiveSlotId = 0;
		EndedRun = null;
		VictoryInventory = null;
		PendingCutscene = PendingCutsceneKind.None;
		PendingFirstDescentDoorClose = false;
		_run = null;
		ActiveDungeonDepth = 1;
		ActiveCharacterClassId = "";
		ActiveCharacterClass = null;
		PendingTravelDirection = null;
		_activeSave = null;
		_pendingLoadedSave = null;
		_stairUnlockAt = 0;
		_isSceneTransitioning = false;
		_saveAfterNextSpawn = false;
		_pendingDebugProfileOverride = null;
	}

	private static List<NoteEntrySaveData> CaptureNotes()
	{
		IReadOnlyList<LogEntry> history = GameLog.GetPlayerHistory();
		var notes = new List<NoteEntrySaveData>(history.Count);
		foreach (LogEntry entry in history)
		{
			notes.Add(new NoteEntrySaveData
			{
				Message = entry.Message,
				Severity = (int)entry.Severity,
			});
		}
		return notes;
	}

	private static void RestoreNotes(IEnumerable<NoteEntrySaveData> notes)
	{
		if (notes == null)
		{
			GameLog.ClearPlayerHistory();
			return;
		}

		var restored = new List<LogEntry>();
		foreach (NoteEntrySaveData note in notes)
		{
			if (note == null || string.IsNullOrEmpty(note.Message))
			{
				continue;
			}
			LogSeverity severity = Enum.IsDefined(typeof(LogSeverity), note.Severity)
				? (LogSeverity)note.Severity
				: LogSeverity.Info;
			restored.Add(new LogEntry(LogChannel.Player, note.Message, severity, LogCategory.General));
		}
		GameLog.RestorePlayerHistory(restored);
	}

	private IdentificationSaveData CaptureIdentification()
	{
		var data = new IdentificationSaveData
		{
			IdentifiedTypeIds = Run.Identification.GetIdentifiedTypeIds().ToList(),
		};

		foreach (KeyValuePair<string, string> assignment in Run.Identification.GetAssignmentDescriptors())
		{
			data.Assignments.Add(new AppearanceAssignmentSaveData
			{
				TypeId = assignment.Key,
				AppearanceDescriptor = assignment.Value,
			});
		}

		return data;
	}

	private static Dictionary<string, string> BuildAssignmentMap(IdentificationSaveData data)
	{
		var map = new Dictionary<string, string>();
		if (data?.Assignments != null)
		{
			foreach (AppearanceAssignmentSaveData assignment in data.Assignments)
			{
				if (!string.IsNullOrEmpty(assignment.TypeId))
				{
					map[assignment.TypeId] = assignment.AppearanceDescriptor;
				}
			}
		}

		return map;
	}

	private void OnPlayerSpawned(Player player)
	{
		if (_pendingLoadedSave?.Player != null)
		{
			// Loading still instantiates through the authored spawn point; the saved
			// transform is applied immediately before the level is revealed.
			PlayerSaveCodec.Apply(player, _pendingLoadedSave.Player);
			_pendingLoadedSave = null;
		}

		// A new run and every floor it travels to save as the hero arrives, still behind the loading screen.
		if (_saveAfterNextSpawn)
		{
			_saveAfterNextSpawn = false;
			SaveRun();
		}

		CallDeferred(MethodName.RevealAfterLevelSettled);
	}

	private async void CoverAndReloadLevel()
	{
		GetTree().Paused = false;
		await CoverScreen();
		if (IsRunOver || !_isSceneTransitioning)
		{
			// The hero died on the way out, or the session was cleared cleanly before transition completed.
			await RevealScreen();
			_isSceneTransitioning = false;
			return;
		}

		// This can start from the transition trigger's physics callback (BodyEntered), so
		// defer the reload to idle — reloading now would free the current scene's
		// collision bodies (including the player) mid-physics-step.
		ReloadSceneDeferred();
	}

	/// <summary>
	/// Reloads the current scene at idle time as a protected load (<see cref="ResourceCacheGuard"/>), since the reload
	/// asks the cache again for most of the resources the floor being left used.
	/// </summary>
	public void ReloadSceneDeferred() => CallDeferred(MethodName.ReloadScene);

	private void ReloadScene() => ResourceCacheGuard.LoadProtected(() => GetTree().ReloadCurrentScene());

	private async void RevealAfterLevelSettled()
	{
		// Player spawning can happen while Main is still wiring the camera. Let the
		// scene finish _Ready and process a frame before revealing the level.
		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		await RevealScreen();
		_isSceneTransitioning = false;
	}

	/// <summary>Shows the depth card for the floor the run is headed to; complete once it covers the screen.</summary>
	private Task CoverScreen() => LoadingScreen.Instance?.Cover(ActiveDungeonDepth) ?? Task.CompletedTask;

	private static Task RevealScreen() => LoadingScreen.Instance?.Reveal() ?? Task.CompletedTask;
}