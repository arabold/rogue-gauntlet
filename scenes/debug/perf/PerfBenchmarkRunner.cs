using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

/// <summary>
/// On-device performance and visual comparison harness driven by <c>user://perf_bench_config.json</c>.
/// Stages a world (<c>floor</c>, <c>room</c>, or <c>arena</c>), runs a sequence of effect/shader/workload cases with
/// warmup, GPU/CPU/frame-time sampling, and optional matched screenshots, and writes <c>results.json</c> under
/// <c>user://perf_results/&lt;run_id&gt;/</c>.
/// </summary>
public partial class PerfBenchmarkRunner : Node
{
	public const string ConfigPath = "user://perf_bench_config.json";
	private const string ResultsRoot = "user://perf_results";

	[Export] public PackedScene FloorScene { get; set; }
	[Export] public PackedScene RoomScene { get; set; }
	[Export] public PackedScene ArenaScene { get; set; }
	[Export] public Shader VignetteShader { get; set; }
	[Export] public double SettleSeconds { get; set; } = 1.5;

	private static readonly JsonSerializerOptions JsonOptions = new()
	{
		PropertyNameCaseInsensitive = true,
		ReadCommentHandling = JsonCommentHandling.Skip,
		WriteIndented = true,
	};

	private static readonly StringName MoveLeft = "move_left";
	private static readonly StringName MoveRight = "move_right";
	private static readonly StringName MoveUp = "move_up";
	private static readonly StringName MoveDown = "move_down";
	private static readonly StringName EnemyGroup = "enemy";

	private enum RunPhase
	{
		WaitingForWorld,
		Prewarming,
		Warmup,
		Measuring,
		PausedForScreenshot,
		Done,
	}

	private BenchmarkConfig _config;
	private Node _world;
	private DebugMenu _menu;
	private WorldLighting _lighting;
	private ScreenEffect _focusBlur;
	private GameCameraRig _rig;
	private Rid _viewportRid;
	private string _runDir;

	private RunPhase _phase = RunPhase.WaitingForWorld;
	private double _settledSeconds;
	private int _caseIndex = -1;

	// Baseline snapshot captured after world settle.
	private float _baselineScaling3D = 1f;
	private int _baselineMaxFps;
	private bool _baselineSsao;
	private bool _baselineGlow;
	private bool _baselineOverheadShadows;
	private bool _baselineDark;
	private float _baselineFocusBlurIntensity;
	private float _baselineCameraSize;
	private Basis _baselineCameraBasis;
	private ColorRect _vignettePreview;
	private readonly Dictionary<ulong, bool> _authoredPositionalShadows = [];
	private readonly Dictionary<ulong, (bool ShadowEnabled, OmniLight3D.ShadowMode ShadowMode, uint CasterMask, bool FadeEnabled, float FadeShadow, float FadeLength)> _authoredLightFixtures = [];
	private readonly HashSet<Light3D> _positionalLights = [];
	private readonly HashSet<LightFixture> _lightFixtures = [];
	private readonly Dictionary<string, SpellDefinition> _preloadedSpells = [];
	private readonly Dictionary<string, PackedScene> _preloadedEnemyScenes = [];
	private bool _positionalShadowsEnabled = true;

	// Scenario-level starting position & orientation.
	private Vector3 _scenarioStartPosition;
	private Vector3 _scenarioStartForward = Vector3.Forward;

	// Active case state.
	private CaseConfig _activeCase;
	private int _warmupFrame;
	private double _warmupClock;
	private int _nextWarmupEvent;
	private double _firstFrameMs;
	private double _warmupMaxFrameMs;
	private ulong _caseToggleStartUsec;
	private ulong _caseStartFrame;
	private ulong _lastFrameUsec;
	private double _measureClock;
	private int _nextEvent;
	private bool _screenshotTaken;
	private int _skipMetricFrames;
	private Image _pendingScreenshotImage;
	private string _targetFilter = "";

	// Input / movement state within a case.
	private readonly List<(double Until, StringName Action)> _held = [];
	private (double Until, Vector3 Direction, bool TowardEnemy)? _walk;
	private bool _steeringActive;
	private CameraPose? _pose;
	private (CameraPose From, CameraPose To, double Start, double Seconds, string Ease, string Focus, float Lift, Vector3 Offset) _move;
	private bool _cameraOverrideActive;

	// Transient non-pooled nodes spawned during a case.
	private readonly List<Node> _caseTransientNodes = [];

	// Per-frame samples.
	private readonly List<double> _frameMs = [];
	private readonly List<double> _gpuMs = [];
	private readonly List<double> _cpuMs = [];
	private readonly List<double> _processMs = [];
	private readonly List<double> _physicsMs = [];
	private readonly List<double> _drawCalls = [];
	private readonly List<double> _primitives = [];
	private readonly List<double> _objects = [];
	private readonly List<double> _videoMemMb = [];

	private readonly List<CaseResult> _results = [];

	public override void _Ready()
	{
		ProcessPhysicsPriority = CombatPhysics.Input - 40;
		ProcessPriority = 100;
		ProcessMode = ProcessModeEnum.Always;
		DisplayServer.ScreenSetKeepOn(true);

		if (!Godot.FileAccess.FileExists(ConfigPath))
		{
			Fail($"missing {ConfigPath}.");
			return;
		}

		string jsonText = Godot.FileAccess.GetFileAsString(ConfigPath);
		// Consumed before parsing: SceneDebugBootstrap redirects every launch here while the file exists, so an invalid one
		// must not survive its own failure.
		DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(ConfigPath));
		try
		{
			_config = JsonSerializer.Deserialize<BenchmarkConfig>(jsonText, JsonOptions);
		}
		catch (JsonException exception)
		{
			Fail($"invalid config: {exception.Message}");
			return;
		}
		if (_config is not { Cases.Length: > 0 })
		{
			Fail("config has no cases.");
			return;
		}

		_runDir = $"{ResultsRoot}/{_config.RunId}";
		DirAccess.MakeDirRecursiveAbsolute(_runDir);
		using (var savedConfig = Godot.FileAccess.Open($"{_runDir}/config.json", Godot.FileAccess.ModeFlags.Write))
		{
			savedConfig?.StoreString(jsonText);
		}

		_viewportRid = GetViewport().GetViewportRid();
		RenderingServer.ViewportSetMeasureRenderTime(_viewportRid, true);

		GameDebug.InterfaceHidden = true;
		GameDebug.DoorXrayEnabled = true;
		GameDebug.MonsterXrayEnabled = true;
		GameDebug.LootXrayEnabled = true;
		GameDebug.WallCutawayEnabled = true;
		GameDebug.SpellLightsEnabled = true;

		if (_config.World == "room")
		{
			_world = RoomScene.Instantiate();
			AddChild(_world);
			Callable.From(StageRoom).CallDeferred();
		}
		else if (_config.World == "arena")
		{
			_world = ArenaScene.Instantiate();
			AddChild(_world);
		}
		else
		{
			GameSession.Instance.PrepareUnsavedFloor(_config.Seed, _config.Depth);
			_world = FloorScene.Instantiate();
			AddChild(_world);
		}

		this.SubscribeUntilExit(GetTree(), tree => tree.NodeAdded += OnTreeNodeAdded, tree => tree.NodeAdded -= OnTreeNodeAdded);
		GD.Print($"PERF_BENCH_BOOT run_id={_config.RunId} world={_config.World} cases={_config.Cases.Length}");
	}

	/// <summary>Ends the run with exit code 1 and no results, so a broken setup never passes for a measurement.</summary>
	private void Fail(string reason)
	{
		_phase = RunPhase.Done;
		GD.PushError($"PerfBenchmarkRunner: {reason}");
		GetTree().Quit(1);
	}

	private void StageRoom()
	{
		var harness = _world.GetNode<RoomGenerationHarness>("Harness");
		int realm = harness.Realms.ToList().FindIndex(candidate => candidate.Id == _config.Realm);
		if (realm < 0)
		{
			Fail($"unknown realm '{_config.Realm}'.");
			return;
		}
		harness.Seed = (uint)_config.Seed;
		harness.SelectRealm(realm);
		int room = harness.Recipes.ToList().FindIndex(recipe => recipe?.Id == _config.Room || recipe?.Id.EndsWith("." + _config.Room) == true);
		if (room < 0)
		{
			Fail($"realm '{_config.Realm}' has no room '{_config.Room}'.");
			return;
		}
		harness.SelectRecipe(room);
		if (_config.Rotation != 0) harness.RotatePreview(_config.Rotation);
		harness.Regenerate();
	}

	private void OnTreeNodeAdded(Node node)
	{
		if (node is LightFixture fixture)
		{
			// A fixture caps its light's shadow distance on the Mobile renderer when it is ready; the baseline is what ships.
			if (fixture.IsNodeReady()) TrackLightFixture(fixture);
			else fixture.Connect(Node.SignalName.Ready, Callable.From(() => TrackLightFixture(fixture)), (uint)ConnectFlags.OneShot);
		}
		if (node is OmniLight3D or SpotLight3D)
		{
			TrackPositionalLight((Light3D)node);
		}

		if (_phase is RunPhase.Warmup or RunPhase.Measuring)
		{
			if (node is SpellEffectGroup or TimedEffect or LingeringAreaField or MeteorStrikeVisual
				or EarthSpellVisual or FallingMeteorVisual or LightningArc or Projectile)
			{
				_caseTransientNodes.Add(node);
			}
		}
	}

	private void TrackLightFixture(LightFixture fixture)
	{
		_lightFixtures.Add(fixture);
		if (fixture.Light is { } fixtureLight)
		{
			ulong id = fixtureLight.GetInstanceId();
			_authoredLightFixtures.TryAdd(id, (
				// The running case may already have switched the light's shadow off.
				_authoredPositionalShadows.TryGetValue(id, out bool authored) ? authored : fixtureLight.ShadowEnabled,
				fixtureLight.OmniShadowMode,
				fixtureLight.ShadowCasterMask,
				fixtureLight.DistanceFadeEnabled,
				fixtureLight.DistanceFadeShadow,
				fixtureLight.DistanceFadeLength));
		}
	}

	private void TrackPositionalLight(Light3D light)
	{
		if (light == _lighting?.OverheadLight)
		{
			return;
		}
		_positionalLights.Add(light);
		_authoredPositionalShadows.TryAdd(light.GetInstanceId(), light.ShadowEnabled);
		if (!_positionalShadowsEnabled)
		{
			light.ShadowEnabled = false;
		}
	}

	public override void _PhysicsProcess(double delta)
	{
		if (_phase == RunPhase.WaitingForWorld)
		{
			_menu ??= _world?.FindChildren("*", "", true, false).OfType<DebugMenu>().FirstOrDefault();
			bool levelReady = _config.World != "floor" || _menu?.Level?.Floor != null;
			if (_menu?.Player == null || !levelReady || (_settledSeconds += delta) < SettleSeconds)
			{
				return;
			}
			try
			{
				InitializeScenario();
			}
			catch (Exception exception)
			{
				Fail($"scenario setup failed: {exception}");
				return;
			}
			if (_config.PrewarmShaders)
			{
				_phase = RunPhase.Prewarming;
				_ = RunPrewarmAndStartAsync();
			}
			else
			{
				StartNextCase();
			}
			return;
		}

		if (_phase is RunPhase.Prewarming or RunPhase.PausedForScreenshot or RunPhase.Done || _menu?.Player == null)
		{
			return;
		}

		double step = delta / Math.Max(Engine.TimeScale, 0.01);
		if (_phase == RunPhase.Warmup)
		{
			while (_nextWarmupEvent < _activeCase.WarmupEvents.Length && _activeCase.WarmupEvents[_nextWarmupEvent].At <= _warmupClock)
			{
				RunEvent(_activeCase.WarmupEvents[_nextWarmupEvent++]);
			}
			_warmupClock += step;
			ReleaseExpiredHolds(_warmupClock);
			Steer();
			return;
		}

		if (_phase == RunPhase.Measuring)
		{
			while (_nextEvent < _activeCase.Events.Length && _activeCase.Events[_nextEvent].At <= _measureClock)
			{
				RunEvent(_activeCase.Events[_nextEvent++]);
			}
			_measureClock += step;
			ReleaseExpiredHolds(_measureClock);
			Steer();
		}
	}

	public override void _Process(double delta)
	{
		if (_phase is RunPhase.WaitingForWorld or RunPhase.Prewarming or RunPhase.PausedForScreenshot or RunPhase.Done)
		{
			return;
		}

		UpdateCamera();

		// Started earlier in this frame, which has not been drawn yet.
		if (_phase == RunPhase.Warmup && Engine.GetProcessFrames() == _caseStartFrame)
		{
			return;
		}

		ulong nowUsec = Time.GetTicksUsec();
		double frameMs = _lastFrameUsec == 0 ? delta * 1000.0 : (nowUsec - _lastFrameUsec) / 1000.0;
		_lastFrameUsec = nowUsec;

		if (_phase == RunPhase.Warmup)
		{
			if (_warmupFrame == 0)
			{
				_firstFrameMs = (nowUsec - _caseToggleStartUsec) / 1000.0;
			}
			if (frameMs > _warmupMaxFrameMs)
			{
				_warmupMaxFrameMs = frameMs;
			}
			_warmupFrame++;
			if (_warmupFrame >= Math.Max(2, _activeCase.WarmupFrames))
			{
				_phase = RunPhase.Measuring;
				// A camera move carries on across the switch of clocks instead of replaying.
				_move.Start -= _warmupClock;
				_measureClock = 0;
				_nextEvent = 0;
				_screenshotTaken = false;
				_skipMetricFrames = 0;
				_pendingScreenshotImage = null;
				ReleaseAllInputs();
				ClearSamples();
				_lastFrameUsec = Time.GetTicksUsec();
			}
			return;
		}

		if (_phase == RunPhase.Measuring)
		{
			if (_skipMetricFrames > 0)
			{
				_skipMetricFrames--;
			}
			else
			{
				RecordSample(frameMs);
			}

			if (_activeCase.CaptureScreenshot && !_screenshotTaken
				&& _activeCase.ScreenshotAtSeconds >= 0 && _activeCase.ScreenshotAtSeconds < _activeCase.DurationSeconds
				&& _measureClock >= _activeCase.ScreenshotAtSeconds)
			{
				_screenshotTaken = true;
				_phase = RunPhase.PausedForScreenshot;
				_ = CaptureScreenshotToMemoryAsync();
				return;
			}

			if (_measureClock >= _activeCase.DurationSeconds)
			{
				FinalizeCurrentCase();
				if (_activeCase.CaptureScreenshot && (_pendingScreenshotImage != null || !_screenshotTaken))
				{
					_phase = RunPhase.PausedForScreenshot;
					_ = SavePendingOrEndScreenshotAsync(_activeCase.Id);
					return;
				}
				StartNextCase();
			}
		}
	}

	private void InitializeScenario()
	{
		_lighting = _menu.DebugWorld?.Lighting;
		_focusBlur = _menu.FocusBlur;

		foreach (Node node in _world.FindChildren("*", "", true, false))
		{
			if (_config.World == "arena" && node is CombatPracticeTarget target)
			{
				target.QueueFree();
			}
			else if (_config.OpenDoors && node is Door door && door.IsDiscovered && door.Lock?.IsLocked != true)
			{
				door.IsOpen = true;
			}
			else if (node is GameCameraRig rig)
			{
				_rig ??= rig;
			}
			else if (node is ScreenEffect effect && effect.Name == "FocusBlur")
			{
				_focusBlur ??= effect;
			}
			else if (node is LightFixture fixture)
			{
				TrackLightFixture(fixture);
			}
			else if (node is OmniLight3D or SpotLight3D)
			{
				TrackPositionalLight((Light3D)node);
			}
		}

		_baselineScaling3D = GetViewport().Scaling3DScale;
		_baselineMaxFps = Engine.MaxFps;
		_baselineSsao = _lighting?.Environment?.SsaoEnabled ?? false;
		_baselineGlow = _lighting?.Environment?.GlowEnabled ?? false;
		_baselineOverheadShadows = _lighting?.OverheadLight?.ShadowEnabled ?? false;
		_baselineDark = _lighting?.IsDark ?? false;
		_baselineFocusBlurIntensity = _focusBlur?.Intensity ?? 0f;
		if (_rig != null)
		{
			_baselineCameraSize = _rig.Camera.Size;
			_baselineCameraBasis = _rig.PhantomCamera.GlobalBasis;
		}

		if (_config.RevealMap && _menu.Level != null)
		{
			_menu.GetTool<LevelTool>().RevealMap();
		}
		if (_config.ClearExistingEnemies)
		{
			ClearAllEnemies();
		}
		else if (_config.FreezeEnemies)
		{
			FreezeAllEnemies();
		}

		Player player = _menu.Player;
		ApplyHeroSettings(player);

		foreach (SpawnSpec spec in _config.SpawnEnemies)
		{
			if (!string.IsNullOrEmpty(spec.Path) && !_preloadedEnemyScenes.ContainsKey(spec.Path))
			{
				_preloadedEnemyScenes[spec.Path] = ResourceLoader.Load<PackedScene>(spec.Path);
			}
		}
		foreach (CaseConfig cfg in _config.Cases)
		{
			foreach (CaseEvent ev in cfg.WarmupEvents.Concat(cfg.Events))
			{
				if (ev.Do == "cast" && !string.IsNullOrEmpty(ev.Path) && !_preloadedSpells.ContainsKey(ev.Path))
				{
					_preloadedSpells[ev.Path] = ResourceLoader.Load<SpellDefinition>(ev.Path);
				}
			}
		}

		if (!string.IsNullOrEmpty(_config.EquipWeapon))
		{
			var items = _menu.GetTool<ItemSpawnTool>();
			var crystal = string.IsNullOrEmpty(_config.EquipCrystal) ? null : ResourceLoader.Load<SpellCrystal>(_config.EquipCrystal);
			items.Give(items.Create(ResourceLoader.Load<Item>(_config.EquipWeapon), crystal), equip: true);
		}

		// Compute and teleport hero to scenario start position.
		Vector3 startTarget = Horizontal(_config.HeroPosition);
		if (!string.IsNullOrEmpty(_config.TeleportRoom))
		{
			startTarget += RoomMiddle(_config.TeleportRoom);
		}
		if (!string.IsNullOrEmpty(_config.TeleportRoom) || (_config.HeroPosition is { Length: >= 2 }))
		{
			_scenarioStartPosition = _menu.DebugWorld.FindFreePositionNear(startTarget with { Y = player.GlobalPosition.Y }) with { Y = player.GlobalPosition.Y };
			player.GlobalPosition = _scenarioStartPosition;
			player.ResetPhysicsInterpolation();
		}
		else
		{
			_scenarioStartPosition = player.GlobalPosition;
		}

		if (_config.HeroFace is { Length: >= 2 })
		{
			_scenarioStartForward = Horizontal(_config.HeroFace).Normalized();
			player.MovementComponent.FaceDirection(_scenarioStartForward);
		}
		else
		{
			_scenarioStartForward = (-player.GlobalBasis.Z).Normalized();
		}

		if (_config.Camera != null)
		{
			SetCameraImmediate(_config.Camera);
		}

		if (!_config.RespawnEnemiesEachCase)
		{
			SpawnScenarioEnemies();
		}

		GD.Print($"PERF_BENCH_START run_id={_config.RunId} renderer={RenderingServer.GetCurrentRenderingMethod()} " +
			$"gpu={RenderingServer.GetVideoAdapterName()} viewport={GetViewport().GetVisibleRect().Size} " +
			$"scale3d={_baselineScaling3D:0.##} max_fps={_baselineMaxFps}");
	}

	private async Task RunPrewarmAndStartAsync()
	{
		await RogueGauntlet.ShaderPrewarmer.PrewarmAsync(this, GetViewport().GetCamera3D());
		if (!IsInstanceValid(this) || !IsInsideTree())
		{
			return;
		}
		StartNextCase();
	}

	private void StartNextCase()
	{
		_caseIndex++;
		if (_caseIndex >= _config.Cases.Length)
		{
			FinishRun();
			return;
		}

		_activeCase = _config.Cases[_caseIndex];
		_activeCase.WarmupEvents = _activeCase.WarmupEvents.OrderBy(ev => ev.At).ToArray();
		_activeCase.Events = _activeCase.Events.OrderBy(ev => ev.At).ToArray();
		_targetFilter = _config.TargetFilter ?? "";

		if (_activeCase.ResetBetweenCases)
		{
			ResetTransientState();
		}
		if (_config.RespawnEnemiesEachCase || _activeCase.RespawnEnemies)
		{
			ClearAllEnemies();
			SpawnScenarioEnemies();
		}

		ApplyCaseEffects(_activeCase);

		if (_activeCase.Camera != null)
		{
			SetCameraImmediate(_activeCase.Camera);
		}
		else if (_config.Camera != null)
		{
			SetCameraImmediate(_config.Camera);
		}
		else
		{
			_cameraOverrideActive = false;
			_pose = null;
			if (_rig != null)
			{
				// Following keeps the current zoom and angle, so an earlier case's view has to be undone.
				_rig.Camera.Size = _baselineCameraSize;
				_rig.PhantomCamera.GlobalBasis = _baselineCameraBasis;
				_rig.Follow(_menu.Player);
			}
		}

		_caseToggleStartUsec = Time.GetTicksUsec();
		_lastFrameUsec = _caseToggleStartUsec;
		_caseStartFrame = Engine.GetProcessFrames();
		_warmupFrame = 0;
		_warmupClock = 0;
		_nextWarmupEvent = 0;
		_firstFrameMs = 0;
		_warmupMaxFrameMs = 0;
		_phase = RunPhase.Warmup;
	}

	private void ResetTransientState()
	{
		ReleaseAllInputs();
		Engine.TimeScale = 1.0;

		CancelCasterSpells(_menu.Player?.SpellCaster);
		foreach (Node node in GetTree().GetNodesInGroup(EnemyGroup))
		{
			if (node is EnemyBase enemy && IsInstanceValid(enemy))
			{
				CancelCasterSpells(enemy.SpellCaster);
			}
		}

		ScenePool.DespawnAllActive();
		foreach (Node node in _caseTransientNodes)
		{
			if (IsInstanceValid(node) && !ScenePool.IsTracked(node))
			{
				node.QueueFree();
			}
		}
		_caseTransientNodes.Clear();

		Player player = _menu.Player;
		HeroTool heroTool = _menu.GetTool<HeroTool>();
		heroTool.ClearStatuses();
		player.BuffController?.ClearBuffs();
		heroTool.Reset();
		ApplyHeroSettings(player);
		player.GlobalPosition = _scenarioStartPosition;
		player.ResetPhysicsInterpolation();
		player.MovementComponent.FaceDirection(_scenarioStartForward);
	}

	private void ApplyHeroSettings(Player player)
	{
		player.HurtBoxComponent.Invulnerable = _config.HeroInvulnerable;
		if (_config.HeroUnlimitedMana)
		{
			player.ManaComponent.Unlimited = true;
		}
		else
		{
			player.ManaComponent.Unlimited = false;
			player.ManaComponent.SetMana(999, 999);
		}
	}

	private void FreezeAllEnemies()
	{
		foreach (Node node in GetTree().GetNodesInGroup(EnemyGroup))
		{
			if (node is EnemyBase enemy && IsInstanceValid(enemy) && enemy.EnemyBehaviorComponent != null)
			{
				enemy.EnemyBehaviorComponent.AIEnabled = false;
				enemy.Velocity = Vector3.Zero;
			}
		}
	}

	private void ClearAllEnemies()
	{
		_menu.GetTool<MonsterTool>().Clear();
		foreach (Node node in GetTree().GetNodesInGroup(EnemyGroup).ToArray())
		{
			if (IsInstanceValid(node) && node is EnemyBase)
			{
				node.GetParent()?.RemoveChild(node);
				node.QueueFree();
			}
		}
	}

	private void SpawnScenarioEnemies()
	{
		MonsterTool monsters = _menu.GetTool<MonsterTool>();
		monsters.AIEnabled = false;
		monsters.Invulnerable = false;
		foreach (SpawnSpec spec in _config.SpawnEnemies)
		{
			int before = monsters.Spawned.Count;
			monsters.Count = Math.Max(1, spec.Count);
			PackedScene scene = _preloadedEnemyScenes.TryGetValue(spec.Path, out var cached)
				? cached
				: ResourceLoader.Load<PackedScene>(spec.Path);
			monsters.Spawn(scene, spec.Distance > 0 ? spec.Distance : null, animate: false);
			for (int i = before; i < monsters.Spawned.Count; i++)
			{
				Node3D spawned = monsters.Spawned[i];
				if (MonsterTool.HurtBoxOf(spawned) is { } hurtBox)
				{
					hurtBox.Invulnerable = spec.Invulnerable;
				}
				if (spawned is EnemyBase enemy && enemy.EnemyBehaviorComponent != null)
				{
					if (spec.AiEnabled)
					{
						_ = EnableEnemyAiAfterSettleAsync(enemy);
					}
					else
					{
						enemy.EnemyBehaviorComponent.AIEnabled = false;
					}
				}
			}
		}
	}

	private async Task EnableEnemyAiAfterSettleAsync(EnemyBase enemy)
	{
		SceneTree tree = GetTree();
		if (tree == null) return;
		await ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
		await ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
		if (IsInstanceValid(this) && IsInsideTree()
			&& IsInstanceValid(enemy) && enemy.IsInsideTree() && !enemy.IsDead
			&& enemy.EnemyBehaviorComponent != null)
		{
			enemy.EnemyBehaviorComponent.AIEnabled = true;
		}
	}

	private static void CancelCasterSpells(SpellCaster caster)
	{
		if (!IsInstanceValid(caster))
		{
			return;
		}
		foreach (Node child in caster.GetChildren())
		{
			if (child is ICombatSpell spell)
			{
				spell.Cancel();
			}
		}
	}

	private void ReleaseAllInputs()
	{
		foreach (var held in _held)
		{
			Input.ActionRelease(held.Action);
		}
		_held.Clear();
		_walk = null;
		_steeringActive = false;
		Input.ActionRelease(MoveLeft);
		Input.ActionRelease(MoveRight);
		Input.ActionRelease(MoveUp);
		Input.ActionRelease(MoveDown);
	}

	private void ApplyCaseEffects(CaseConfig cfg)
	{
		if (_lighting != null)
		{
			_lighting.DisabledEffects = ParseDisabledEffects(cfg.DisableEffects);
			_lighting.IsDark = cfg.DarkLevel ?? _config.DarkLevel;
			if (_lighting.Environment != null)
			{
				_lighting.Environment.SsaoEnabled = cfg.SsaoEnabled ?? _baselineSsao;
				_lighting.Environment.GlowEnabled = cfg.GlowEnabled ?? _baselineGlow;
			}
			if (_lighting.OverheadLight != null)
			{
				_lighting.OverheadLight.ShadowEnabled = cfg.OverheadShadows ?? _baselineOverheadShadows;
			}
		}

		SetPositionalShadows(cfg.PositionalShadows ?? true);
		const uint StaticCasterMask = 1u | 2u | 16u;
		bool hasMode = !string.IsNullOrEmpty(cfg.StaticLightShadowMode);
		_lightFixtures.RemoveWhere(fixture => !IsInstanceValid(fixture));
		foreach (LightFixture fixture in _lightFixtures)
		{
			if (!IsInstanceValid(fixture) || fixture.Light is not { } light) continue;
			ulong id = light.GetInstanceId();
			if (!_authoredLightFixtures.TryGetValue(id, out var baseline))
			{
				baseline = (
					light.ShadowEnabled,
					light.OmniShadowMode,
					light.ShadowCasterMask,
					light.DistanceFadeEnabled,
					light.DistanceFadeShadow,
					light.DistanceFadeLength);
				_authoredLightFixtures[id] = baseline;
			}

			if (hasMode)
			{
				if (!baseline.ShadowEnabled || cfg.StaticLightShadowMode == "off")
				{
					light.ShadowEnabled = false;
				}
				else
				{
					(OmniLight3D.ShadowMode mode, uint mask, float fadeShadow, float fadeLength)? modeSpec = cfg.StaticLightShadowMode switch
					{
						"static_dp" => (OmniLight3D.ShadowMode.DualParaboloid, StaticCasterMask, 18f, 4f),
						"static_cube" => (OmniLight3D.ShadowMode.Cube, StaticCasterMask, 18f, 4f),
						"full_dp" => (OmniLight3D.ShadowMode.DualParaboloid, uint.MaxValue, 18f, 4f),
						"full_dp_26" => (OmniLight3D.ShadowMode.DualParaboloid, uint.MaxValue, 26f, 6f),
						"full_cube" => (OmniLight3D.ShadowMode.Cube, uint.MaxValue, 50f, 10f),
						_ => null,
					};
					if (modeSpec is { } spec)
					{
						light.ShadowEnabled = true;
						light.OmniShadowMode = spec.mode;
						light.ShadowCasterMask = spec.mask;
						light.DistanceFadeEnabled = true;
						light.DistanceFadeShadow = spec.fadeShadow;
						light.DistanceFadeLength = spec.fadeLength;
					}
					else
					{
						GD.PushWarning($"PerfBenchmarkRunner: unknown StaticLightShadowMode '{cfg.StaticLightShadowMode}'.");
					}
				}
			}
			else
			{
				light.OmniShadowMode = baseline.ShadowMode;
				light.ShadowCasterMask = baseline.CasterMask;
				light.DistanceFadeEnabled = baseline.FadeEnabled;
				light.DistanceFadeShadow = baseline.FadeShadow;
				light.DistanceFadeLength = baseline.FadeLength;
				light.ShadowEnabled = cfg.ForceStaticLightShadows.HasValue
					? cfg.ForceStaticLightShadows.Value && baseline.ShadowEnabled
					: (cfg.PositionalShadows ?? true) && baseline.ShadowEnabled;
			}

			if (light is FlickeringLight flicker)
			{
				flicker.SetProcess(cfg.StaticLightFlicker ?? (flicker.Profile != null && flicker.IsVisibleInTree()));
			}
		}

		GameDebug.SpellLightsEnabled = cfg.SpellLights ?? true;
		if (_focusBlur != null)
		{
			_focusBlur.Intensity = cfg.FocusBlur.HasValue
				? (cfg.FocusBlur.Value ? 0.5f : 0f)
				: _baselineFocusBlurIntensity;
		}

		bool showVignette = cfg.VignettePreview == true;
		if (showVignette && _vignettePreview == null)
		{
			Node parent = _focusBlur?.GetParent() ?? _world;
			if (parent != null && VignetteShader != null)
			{
				_vignettePreview = new ColorRect
				{
					Name = "VignettePreview",
					MouseFilter = Control.MouseFilterEnum.Ignore,
					Material = new ShaderMaterial { Shader = VignetteShader },
				};
				_vignettePreview.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
				parent.AddChild(_vignettePreview);
			}
		}
		if (IsInstanceValid(_vignettePreview))
		{
			_vignettePreview.Visible = showVignette;
		}

		VisualEffectsTool.SetAllXrays(cfg.Xrays ?? true);

		GameDebug.WallCutawayEnabled = cfg.WallCutaway ?? true;
		SurfaceShaderComparison.Options = ParseShaderOptions(cfg.SurfaceShaderOptions);

		GetViewport().Scaling3DScale = cfg.Scaling3DScale ?? _baselineScaling3D;
		Engine.MaxFps = cfg.MaxFps ?? _baselineMaxFps;
		bool showHudOnly = cfg.ShowHudWithoutDebugMenu == true;
		_menu.GetTool<VisualEffectsTool>().InterfaceHidden = showHudOnly ? false : (cfg.InterfaceHidden ?? true);
		_menu.Visible = showHudOnly ? false : OS.IsDebugBuild();
	}

	private void SetPositionalShadows(bool enabled)
	{
		_positionalShadowsEnabled = enabled;
		_positionalLights.RemoveWhere(light => !IsInstanceValid(light));
		foreach (Light3D light in _positionalLights)
		{
			if (!IsInstanceValid(light)) continue;
			ulong id = light.GetInstanceId();
			if (!_authoredPositionalShadows.ContainsKey(id))
			{
				_authoredPositionalShadows[id] = light.ShadowEnabled;
			}
			light.ShadowEnabled = enabled && _authoredPositionalShadows[id];
		}
	}

	private static EnvironmentalEffect ParseDisabledEffects(string[] names)
	{
		EnvironmentalEffect disabled = EnvironmentalEffect.None;
		if (names == null) return disabled;
		EnvironmentalEffect all = AllFlags<EnvironmentalEffect>();
		foreach (string raw in names)
		{
			if (string.IsNullOrWhiteSpace(raw)) continue;
			if (raw.Equals("All", StringComparison.OrdinalIgnoreCase))
			{
				disabled |= all;
			}
			else if (raw.Equals("AllOptional", StringComparison.OrdinalIgnoreCase))
			{
				disabled |= all & ~EnvironmentalEffect.OverheadLight;
			}
			else if (Enum.TryParse<EnvironmentalEffect>(raw, ignoreCase: true, out var flag))
			{
				disabled |= flag;
			}
			else
			{
				GD.PushWarning($"PerfBenchmarkRunner: unknown EnvironmentalEffect '{raw}'.");
			}
		}
		return disabled;
	}

	private static SurfaceShaderOption ParseShaderOptions(string[] names)
	{
		SurfaceShaderOption opts = SurfaceShaderOption.None;
		if (names == null) return opts;
		SurfaceShaderOption all = AllFlags<SurfaceShaderOption>();
		foreach (string raw in names)
		{
			if (string.IsNullOrWhiteSpace(raw)) continue;
			if (raw.Equals("All", StringComparison.OrdinalIgnoreCase))
			{
				opts |= all;
			}
			else if (Enum.TryParse<SurfaceShaderOption>(raw, ignoreCase: true, out var flag))
			{
				opts |= flag;
			}
			else
			{
				GD.PushWarning($"PerfBenchmarkRunner: unknown SurfaceShaderOption '{raw}'.");
			}
		}
		return opts;
	}

	private static T AllFlags<T>() where T : struct, Enum
	{
		int mask = 0;
		foreach (T value in Enum.GetValues<T>())
		{
			mask |= Convert.ToInt32(value);
		}
		return (T)Enum.ToObject(typeof(T), mask);
	}

	private void RunEvent(CaseEvent ev)
	{
		Player player = _menu.Player;
		switch (ev.Do)
		{
			case "cast":
			{
				SpellDefinition spell = _preloadedSpells.TryGetValue(ev.Path, out var cached)
					? cached
					: ResourceLoader.Load<SpellDefinition>(ev.Path);
				_menu.GetTool<SpellCastTool>().Cast(spell, Math.Max(1, ev.Level));
				break;
			}
			case "mana":
				player.ManaComponent.SetMana(999, 999);
				break;
			case "heal":
				_menu.GetTool<HeroTool>().Reset();
				break;
			case "press":
				Input.ActionPress(ev.Action, ev.Strength);
				double until = (_phase == RunPhase.Warmup ? _warmupClock : _measureClock) + ev.Seconds;
				_held.Add((until, ev.Action));
				break;
			case "walk":
				Vector3 heading = ev.Path == "enemy" ? Vector3.Zero : Horizontal(ev.Vector);
				double walkUntil = (_phase == RunPhase.Warmup ? _warmupClock : _measureClock) + ev.Seconds;
				_walk = (walkUntil, heading * ev.Strength, ev.Path == "enemy");
				break;
			case "face":
				if (ev.Path == "enemy")
				{
					Vector3 toward = TowardNearestEnemy();
					if (toward.LengthSquared() > 0.001f) player.MovementComponent.FaceDirection(toward);
				}
				else
				{
					player.MovementComponent.FaceDirection(Horizontal(ev.Vector));
				}
				break;
			case "hurt":
				EnemyBase target = NearestEnemy();
				if (target != null)
				{
					target.HealthComponent.TakeDamage(target.HealthComponent.MaxHealth * ev.Strength);
				}
				break;
			case "target":
				_targetFilter = ev.Path ?? "";
				break;
			case "camera":
				if (_rig != null)
				{
					CameraPose current = _pose ?? new CameraPose(_rig.Camera.Size, Mathf.DegToRad(_rig.Profile.YawDegrees),
						Mathf.DegToRad(_rig.Profile.PitchDegrees), FocusPoint("hero", 0));
					var to = new CameraPose(ev.Size ?? current.Size, ev.Yaw is { } y ? Mathf.DegToRad(y) : current.Yaw,
						ev.Pitch is { } p ? Mathf.DegToRad(p) : current.Pitch, current.Focus);
					double start = _phase == RunPhase.Warmup ? _warmupClock : _measureClock;
					_move = (current, to, start, ev.Seconds, ev.Ease, ev.Focus, ev.Lift, Horizontal(ev.Vector));
					_pose = current;
					_cameraOverrideActive = true;
				}
				break;
			default:
				GD.PushWarning($"PerfBenchmarkRunner: unknown event '{ev.Do}'.");
				break;
		}
	}

	private void ReleaseExpiredHolds(double clock)
	{
		for (int i = _held.Count - 1; i >= 0; i--)
		{
			if (_held[i].Until > clock) continue;
			Input.ActionRelease(_held[i].Action);
			_held.RemoveAt(i);
		}
	}

	private void Steer()
	{
		double clock = _phase == RunPhase.Warmup ? _warmupClock : _measureClock;
		Vector2 raw = Vector2.Zero;
		if (_walk is { } walk && walk.Until > clock && GetViewport().GetCamera3D() is { } camera)
		{
			Vector3 direction = walk.TowardEnemy ? TowardNearestEnemy() : walk.Direction;
			float pace = Mathf.Min(direction.Length(), 1f);
			if (pace > 0.01f) direction = direction.Normalized() * (0.5f + 0.5f * pace);
			Vector3 right = camera.GlobalBasis.X with { Y = 0 };
			Vector3 toward = camera.GlobalBasis.Z with { Y = 0 };
			raw = new Vector2(direction.Dot(right.Normalized()), direction.Dot(toward.Normalized()));
			_steeringActive = true;
		}
		else
		{
			_walk = null;
			if (!_steeringActive)
			{
				return;
			}
			_steeringActive = false;
		}
		Press(MoveRight, raw.X);
		Press(MoveLeft, -raw.X);
		Press(MoveDown, raw.Y);
		Press(MoveUp, -raw.Y);
	}

	private static void Press(StringName action, float strength)
	{
		if (strength > 0.01f) Input.ActionPress(action, Mathf.Min(strength, 1f));
		else Input.ActionRelease(action);
	}

	private Vector3 TowardNearestEnemy() =>
		NearestEnemy() is { } nearest ? ((nearest.GlobalPosition - _menu.Player.GlobalPosition) with { Y = 0 }).Normalized() : Vector3.Zero;

	private EnemyBase NearestEnemy()
	{
		Vector3 hero = _menu.Player.GlobalPosition;
		EnemyBase best = null;
		float bestDistSq = float.PositiveInfinity;
		foreach (Node node in GetTree().GetNodesInGroup(EnemyGroup))
		{
			if (node is not EnemyBase enemy || enemy.IsDead || !enemy.SceneFilePath.Contains(_targetFilter))
			{
				continue;
			}
			float distSq = enemy.GlobalPosition.DistanceSquaredTo(hero);
			if (distSq < bestDistSq)
			{
				bestDistSq = distSq;
				best = enemy;
			}
		}
		return best;
	}

	private Vector3 RoomMiddle(string name)
	{
		GeneratedFloor floor = _menu.Level?.Floor ?? throw new InvalidOperationException("Rooms need a generated floor.");
		RoomRegion room = name == "largest"
			? floor.Rooms.MaxBy(region => region.Tiles.Count)
			: floor.Rooms.FirstOrDefault(region => region.TypeId.Contains(name) || region.SlotId == name)
			?? throw new InvalidDataException($"The floor has no room '{name}'.");
		Vector2 mean = room.Tiles.Aggregate(Vector2.Zero, (sum, tile) => sum + tile) / room.Tiles.Count;
		Vector2I middle = room.Tiles.MinBy(tile => ((Vector2)tile).DistanceSquaredTo(mean));
		return floor.Map.TileToWorld(middle.X, middle.Y);
	}

	private void SetCameraImmediate(CameraSpec spec)
	{
		if (_rig == null) return;
		float size = spec.Size ?? _rig.Profile.Size;
		float yaw = Mathf.DegToRad(spec.Yaw ?? _rig.Profile.YawDegrees);
		float pitch = Mathf.DegToRad(spec.Pitch ?? _rig.Profile.PitchDegrees);
		Vector3 focus = FocusPoint(spec.Focus, spec.Lift) + Horizontal(spec.Offset);
		var pose = new CameraPose(size, yaw, pitch, focus);
		_move = (pose, pose, 0, 0, "linear", spec.Focus, spec.Lift, Horizontal(spec.Offset));
		_pose = pose;
		_cameraOverrideActive = true;
		ApplyPoseToRig(pose);
	}

	private void UpdateCamera()
	{
		if (!_cameraOverrideActive || _pose == null || _rig == null) return;
		double clock = _phase == RunPhase.Warmup ? _warmupClock : _measureClock;
		var move = _move;
		float eased = Eased(move.Ease, move.Seconds <= 0 ? 1 : (clock - move.Start) / move.Seconds);
		var pose = new CameraPose(
			Mathf.Lerp(move.From.Size, move.To.Size, eased),
			Mathf.LerpAngle(move.From.Yaw, move.To.Yaw, eased),
			Mathf.Lerp(move.From.Pitch, move.To.Pitch, eased),
			move.From.Focus.Lerp(FocusPoint(move.Focus, move.Lift) + move.Offset, eased));
		_pose = pose;
		ApplyPoseToRig(pose);
	}

	private void ApplyPoseToRig(CameraPose pose)
	{
		Basis basis = new Basis(Vector3.Up, pose.Yaw) * new Basis(Vector3.Right, -pose.Pitch);
		_rig.Camera.Size = pose.Size;
		float distance = Mathf.Max(_rig.Profile.Distance, pose.Size * 1.5f);
		_rig.PhantomCamera.GlobalTransform = new Transform3D(basis, pose.Focus + basis.Z * distance);
	}

	private Vector3 FocusPoint(string focus, float lift)
	{
		Vector3 hero = _menu.Player.GlobalPosition;
		Vector3 point = focus != "hero" && NearestEnemy()?.GlobalPosition is { } enemy
			? focus == "between" ? (hero + enemy) / 2f : enemy
			: hero;
		return point + Vector3.Up * lift;
	}

	private static float Eased(string ease, double progress)
	{
		float t = Mathf.Clamp((float)progress, 0f, 1f);
		return ease switch
		{
			"linear" => t,
			"in" => t * t * t,
			"out" => 1f - Mathf.Pow(1f - t, 3f),
			_ => t * t * (3f - 2f * t),
		};
	}

	private void ClearSamples()
	{
		_frameMs.Clear();
		_gpuMs.Clear();
		_cpuMs.Clear();
		_processMs.Clear();
		_physicsMs.Clear();
		_drawCalls.Clear();
		_primitives.Clear();
		_objects.Clear();
		_videoMemMb.Clear();
	}

	private void RecordSample(double frameMs)
	{
		_frameMs.Add(frameMs);
		_gpuMs.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(_viewportRid));
		_cpuMs.Add(RenderingServer.ViewportGetMeasuredRenderTimeCpu(_viewportRid));
		_processMs.Add(Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000.0);
		_physicsMs.Add(Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000.0);
		_drawCalls.Add(Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame));
		_primitives.Add(Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame));
		_objects.Add(Performance.GetMonitor(Performance.Monitor.RenderTotalObjectsInFrame));
		_videoMemMb.Add(Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / (1024.0 * 1024.0));
	}

	private async Task CaptureScreenshotToMemoryAsync()
	{
		try
		{
			await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
			if (!IsInstanceValid(this) || !IsInsideTree()) return;
			_pendingScreenshotImage = GetViewport().GetTexture().GetImage();
		}
		finally
		{
			if (IsInstanceValid(this) && _phase == RunPhase.PausedForScreenshot)
			{
				_skipMetricFrames = 3;
				_lastFrameUsec = Time.GetTicksUsec();
				_phase = RunPhase.Measuring;
			}
		}
	}

	private async Task SavePendingOrEndScreenshotAsync(string caseId)
	{
		try
		{
			if (_pendingScreenshotImage == null)
			{
				await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
				if (!IsInstanceValid(this) || !IsInsideTree()) return;
				_pendingScreenshotImage = GetViewport().GetTexture().GetImage();
			}
			string outPath = $"{_runDir}/{caseId}.png";
			Error err = _pendingScreenshotImage.SavePng(outPath);
			if (err != Error.Ok)
			{
				GD.PushWarning($"PerfBenchmarkRunner: SavePng({outPath}) failed: {err}");
			}
		}
		finally
		{
			_pendingScreenshotImage = null;
			if (IsInstanceValid(this) && _phase == RunPhase.PausedForScreenshot)
			{
				StartNextCase();
			}
		}
	}

	private void FinalizeCurrentCase()
	{
		MetricStats frameStats = ComputeStats(_frameMs);
		MetricStats gpuStats = ComputeStats(_gpuMs);
		MetricStats cpuStats = ComputeStats(_cpuMs);
		MetricStats processStats = ComputeStats(_processMs);
		MetricStats physicsStats = ComputeStats(_physicsMs);

		int over167 = _frameMs.Count(v => v > 16.67);
		int over333 = _frameMs.Count(v => v > 33.33);
		double pctOver167 = _frameMs.Count > 0 ? 100.0 * over167 / _frameMs.Count : 0;
		double pctOver333 = _frameMs.Count > 0 ? 100.0 * over333 / _frameMs.Count : 0;
		double avgFps = frameStats.Avg > 0 ? 1000.0 / frameStats.Avg : 0;

		var result = new CaseResult
		{
			Id = _activeCase.Id,
			Workload = _activeCase.Workload,
			SampleCount = _frameMs.Count,
			DurationSeconds = _measureClock,
			FirstFrameMs = _firstFrameMs,
			WarmupMaxFrameMs = _warmupMaxFrameMs,
			AvgFps = avgFps,
			PctOver16_7ms = pctOver167,
			PctOver33_3ms = pctOver333,
			FrameMs = frameStats,
			GpuMs = gpuStats,
			CpuMs = cpuStats,
			ProcessMs = processStats,
			PhysicsMs = physicsStats,
			DrawCallsAvg = _drawCalls.Count > 0 ? _drawCalls.Average() : 0,
			PrimitivesAvg = _primitives.Count > 0 ? _primitives.Average() : 0,
			ObjectsAvg = _objects.Count > 0 ? _objects.Average() : 0,
			VideoMemMbAvg = _videoMemMb.Count > 0 ? _videoMemMb.Average() : 0,
			Screenshot = _activeCase.CaptureScreenshot ? $"{_activeCase.Id}.png" : null,
		};
		_results.Add(result);

		GD.Print($"PERF_BENCH_CASE id={result.Id} n={result.SampleCount} fps={result.AvgFps:0.0} " +
			$"gpu_avg={gpuStats.Avg:0.00}ms gpu_p95={gpuStats.P95:0.00}ms " +
			$"cpu_avg={cpuStats.Avg:0.00}ms frame_avg={frameStats.Avg:0.00}ms frame_p95={frameStats.P95:0.00}ms " +
			$"over16.7={pctOver167:0.0}% first={_firstFrameMs:0.0}ms draw={result.DrawCallsAvg:0}");
	}

	private void FinishRun()
	{
		_phase = RunPhase.Done;
		ReleaseAllInputs();
		SurfaceShaderComparison.Options = SurfaceShaderOption.None;
		GameDebug.SpellLightsEnabled = true;
		GameDebug.WallCutawayEnabled = true;
		VisualEffectsTool.SetAllXrays(true);
		Engine.TimeScale = 1.0;

		var summary = new RunResults
		{
			RunId = _config.RunId,
			World = _config.World,
			Realm = _config.Realm,
			Room = _config.Room,
			Depth = _config.Depth,
			Seed = _config.Seed,
			DeviceModel = OS.GetModelName(),
			OsName = OS.GetName(),
			RenderingMethod = RenderingServer.GetCurrentRenderingMethod(),
			GpuAdapter = RenderingServer.GetVideoAdapterName(),
			ViewportWidth = (int)GetViewport().GetVisibleRect().Size.X,
			ViewportHeight = (int)GetViewport().GetVisibleRect().Size.Y,
			BaselineScaling3DScale = _baselineScaling3D,
			BaselineMaxFps = _baselineMaxFps,
			Cases = _results.ToArray(),
		};

		string json = JsonSerializer.Serialize(summary, JsonOptions);
		string resultsPath = $"{_runDir}/results.json";
		using (var file = Godot.FileAccess.Open(resultsPath, Godot.FileAccess.ModeFlags.Write))
		{
			file.StoreString(json);
		}
		GD.Print($"PERF_BENCH_DONE run_id={_config.RunId} path={ProjectSettings.GlobalizePath(resultsPath)}");
		GetTree().Quit(0);
	}

	private static MetricStats ComputeStats(List<double> values)
	{
		if (values.Count == 0) return new MetricStats();
		double[] sorted = values.OrderBy(v => v).ToArray();
		return new MetricStats
		{
			Avg = values.Average(),
			Min = sorted[0],
			P50 = Percentile(sorted, 0.50),
			P95 = Percentile(sorted, 0.95),
			P99 = Percentile(sorted, 0.99),
			Max = sorted[^1],
		};
	}

	private static double Percentile(double[] sorted, double p)
	{
		if (sorted.Length == 0) return 0;
		double idx = p * (sorted.Length - 1);
		int lo = (int)Math.Floor(idx);
		int hi = (int)Math.Ceiling(idx);
		if (lo == hi) return sorted[lo];
		return sorted[lo] + (sorted[hi] - sorted[lo]) * (idx - lo);
	}

	private static Vector3 Horizontal(float[] vector) =>
		vector is { Length: >= 2 } ? new Vector3(vector[0], 0, vector[1]) : Vector3.Zero;

	private readonly record struct CameraPose(float Size, float Yaw, float Pitch, Vector3 Focus);

	public sealed class BenchmarkConfig
	{
		public string RunId { get; set; } = "default";
		public string World { get; set; } = "floor";
		public ulong Seed { get; set; } = 11;
		public uint Depth { get; set; } = 1;
		public string Realm { get; set; } = "";
		public string Room { get; set; } = "";
		public int Rotation { get; set; }
		public bool RevealMap { get; set; } = true;
		public bool OpenDoors { get; set; } = true;
		public bool DarkLevel { get; set; }
		public bool ClearExistingEnemies { get; set; }
		public bool FreezeEnemies { get; set; }
		public bool RespawnEnemiesEachCase { get; set; }
		public bool HeroInvulnerable { get; set; } = true;
		public bool HeroUnlimitedMana { get; set; } = true;
		public bool PrewarmShaders { get; set; }
		public string TeleportRoom { get; set; } = "";
		public float[] HeroPosition { get; set; } = [];
		public float[] HeroFace { get; set; } = [];
		public string EquipWeapon { get; set; } = "";
		public string EquipCrystal { get; set; } = "";
		public string TargetFilter { get; set; } = "";
		public CameraSpec Camera { get; set; }
		public SpawnSpec[] SpawnEnemies { get; set; } = [];
		public CaseConfig[] Cases { get; set; } = [];
	}

	public sealed class SpawnSpec
	{
		public string Path { get; set; } = "";
		public int Count { get; set; } = 1;
		public float Distance { get; set; }
		public bool AiEnabled { get; set; }
		public bool Invulnerable { get; set; } = true;
	}

	public sealed class CameraSpec
	{
		public float? Size { get; set; }
		public float? Yaw { get; set; }
		public float? Pitch { get; set; }
		public string Focus { get; set; } = "hero";
		public float Lift { get; set; }
		public float[] Offset { get; set; } = [];
	}

	public sealed class CaseConfig
	{
		public string Id { get; set; } = "";
		public string Workload { get; set; } = "exploration_still";
		public double DurationSeconds { get; set; } = 4.0;
		public int WarmupFrames { get; set; } = 30;
		public bool ResetBetweenCases { get; set; } = true;
		public bool RespawnEnemies { get; set; }
		public bool CaptureScreenshot { get; set; }
		public double ScreenshotAtSeconds { get; set; } = -1.0;

		public string[] DisableEffects { get; set; } = [];
		public bool? SsaoEnabled { get; set; }
		public bool? GlowEnabled { get; set; }
		public bool? OverheadShadows { get; set; }
		public bool? PositionalShadows { get; set; }
		public bool? ForceStaticLightShadows { get; set; }
		public string StaticLightShadowMode { get; set; } = "";
		public bool? StaticLightFlicker { get; set; }
		public bool? SpellLights { get; set; }
		public bool? FocusBlur { get; set; }
		public bool? VignettePreview { get; set; }
		public bool? Xrays { get; set; }
		public bool? WallCutaway { get; set; }
		public string[] SurfaceShaderOptions { get; set; } = [];
		public float? Scaling3DScale { get; set; }
		public bool? InterfaceHidden { get; set; }
		public bool? ShowHudWithoutDebugMenu { get; set; }
		public bool? DarkLevel { get; set; }
		public int? MaxFps { get; set; }

		public CameraSpec Camera { get; set; }
		public CaseEvent[] WarmupEvents { get; set; } = [];
		public CaseEvent[] Events { get; set; } = [];
	}

	public sealed class CaseEvent
	{
		public double At { get; set; }
		public string Do { get; set; } = "";
		public string Path { get; set; } = "";
		public string Action { get; set; } = "";
		public int Level { get; set; } = 1;
		public float Strength { get; set; } = 1f;
		public double Seconds { get; set; } = 0.1;
		public float[] Vector { get; set; } = [];
		public float? Size { get; set; }
		public float? Yaw { get; set; }
		public float? Pitch { get; set; }
		public string Focus { get; set; } = "hero";
		public float Lift { get; set; }
		public string Ease { get; set; } = "smooth";
	}

	public sealed class MetricStats
	{
		public double Avg { get; set; }
		public double Min { get; set; }
		public double P50 { get; set; }
		public double P95 { get; set; }
		public double P99 { get; set; }
		public double Max { get; set; }
	}

	public sealed class CaseResult
	{
		public string Id { get; set; }
		public string Workload { get; set; }
		public int SampleCount { get; set; }
		public double DurationSeconds { get; set; }
		public double FirstFrameMs { get; set; }
		public double WarmupMaxFrameMs { get; set; }
		public double AvgFps { get; set; }
		public double PctOver16_7ms { get; set; }
		public double PctOver33_3ms { get; set; }
		public MetricStats FrameMs { get; set; }
		public MetricStats GpuMs { get; set; }
		public MetricStats CpuMs { get; set; }
		public MetricStats ProcessMs { get; set; }
		public MetricStats PhysicsMs { get; set; }
		public double DrawCallsAvg { get; set; }
		public double PrimitivesAvg { get; set; }
		public double ObjectsAvg { get; set; }
		public double VideoMemMbAvg { get; set; }
		[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
		public string Screenshot { get; set; }
	}

	public sealed class RunResults
	{
		public string RunId { get; set; }
		public string World { get; set; }
		public string Realm { get; set; }
		public string Room { get; set; }
		public uint Depth { get; set; }
		public ulong Seed { get; set; }
		public string DeviceModel { get; set; }
		public string OsName { get; set; }
		public string RenderingMethod { get; set; }
		public string GpuAdapter { get; set; }
		public int ViewportWidth { get; set; }
		public int ViewportHeight { get; set; }
		public float BaselineScaling3DScale { get; set; }
		public int BaselineMaxFps { get; set; }
		public CaseResult[] Cases { get; set; }
	}
}