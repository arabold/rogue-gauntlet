using Godot;
using RogueGauntlet;
using System.Linq;

/// <summary>
/// The gameplay scene: has the session configure and generate the level, binds the screen effects to the hero, and
/// reports the run on the death screen once the hero dies. The <see cref="GameCameraRig"/>
/// follows the hero on its own.
/// </summary>
public partial class Main : Node
{
	private Tween _endScreenDelay;
	private bool _pausedForEndScreen;

	/// <summary>Full-screen effects bound to the player when it spawns. Optional.</summary>
	[Export] public ScreenEffectsLayer ScreenEffects { get; set; }

	/// <summary>In-run HUD hidden during the Depth 25 World-Anchor climax so exit overlays never mix.</summary>
	[Export] public Hud Hud { get; set; }

	/// <summary>One-time Depth 1 closing-door light beam played above the arrival stairs on a fresh run.</summary>
	[Export] public PackedScene ClosingDoorLightBeamScene { get; set; }

	/// <summary>Reports the ended run and leaves for the menu. Optional: unassigned, the scene carries on.</summary>
	[Export] public DeathScreen DeathScreen { get; set; }

	/// <summary>Seconds the hero's death plays out before the game pauses under the death screen.</summary>
	[Export(PropertyHint.Range, "0,10,0.1")] public float DeathScreenDelay { get; set; } = 2.5f;

	/// <summary>Seconds the Anchor shatter plays out before leaving for the closing dawn cutscene or victory screen.</summary>
	[Export(PropertyHint.Range, "0,10,0.1")] public float VictoryScreenDelay { get; set; } = 5.3f;

	/// <summary>When true in an active game, victory transitions to the Closing Dawn bookend before the victory record.</summary>
	[Export] public bool PlayClosingCutsceneOnVictory { get; set; } = true;

	public override async void _Ready()
	{
		GD.Print("Main scene is ready");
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
		if (DeathScreen != null)
		{
			DeathScreen.Dismissed += () => GameSession.Instance?.ReturnToMenu();
		}

		var level = GetNode<Level>("Level");
		GameSession.Instance?.ConfigureLevel(level);
		bool hasLoadingScreen = LoadingScreen.Instance?.IsCovering == true;
		if (hasLoadingScreen)
		{
			// Do not simulate a partially generated floor between loading frames.
			SceneTree tree = GetTree();
			bool wasPaused = tree.Paused;
			tree.Paused = true;
			try
			{
				await ShaderPrewarmer.PrewarmAsync(this, GetViewport().GetCamera3D());
				if (!IsInstanceValid(level) || !level.IsInsideTree())
				{
					return;
				}
				await level.GenerateAsync(async () =>
				{
					await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
					if (!IsInstanceValid(level) || !level.IsInsideTree()) throw new System.OperationCanceledException();
				});
			}
			catch (System.OperationCanceledException) { return; }
			finally { if (IsInstanceValid(tree)) tree.Paused = wasPaused; }
		}
		else
		{
			level.Generate();
		}

		var player = GetTree().GetNodesInGroup("player").OfType<Player>().FirstOrDefault();
		if (player != null)
		{
			OnPlayerSpawned(player);
		}
		SpawnFirstDescentDoorLight(level);
	}

	private void SpawnFirstDescentDoorLight(Level level)
	{
		if (level?.Depth != 1
			|| GameSession.Instance?.ConsumeFirstDescentDoorClose() != true
			|| ClosingDoorLightBeamScene == null
			|| level.Floor?.Arrival is not { } arrival)
		{
			return;
		}

		Vector3 walkDir = (arrival.WorldAutoWalkDirection with { Y = 0f }).Normalized();
		if (walkDir.LengthSquared() < 0.001f)
		{
			walkDir = Vector3.Back;
		}
		Vector3 xAxis = Vector3.Up.Cross(walkDir).Normalized();
		var beamBasis = new Basis(xAxis, Vector3.Up, walkDir).Orthonormalized();
		// Arrival.Landing sits 5 m downrange of the stair scene origin along walkDir.
		Vector3 stairOrigin = (arrival.Landing != null ? arrival.LandingPosition : arrival.GlobalPosition with { Y = 0f }) - walkDir * 5f;
		var beam = ClosingDoorLightBeamScene.Instantiate<Node3D>();
		beam.Transform = new Transform3D(beamBasis, stairOrigin);
		level.AddWorldNode(beam);
	}

	private void OnPlayerSpawned(Player player)
	{
		// Spawning can report the same player more than once; binding again connects each signal only once.
		ScreenEffects?.Bind(player);
	}

	private void OnPlayerDeath(Player player) =>
		ScheduleEndScreen(DeathScreenDelay, () => ShowDeathScreen(player));

	private void OnRunVictory(Player player)
	{
		if (Hud != null)
		{
			Hud.Visible = false;
		}
		ScheduleEndScreen(VictoryScreenDelay, ShowVictoryScreen);
	}

	private void ScheduleEndScreen(float delaySeconds, System.Action onElapsed)
	{
		if (DeathScreen == null)
		{
			return;
		}

		_endScreenDelay?.Kill();
		_endScreenDelay = CreateTween();
		_endScreenDelay.TweenInterval(delaySeconds);
		_endScreenDelay.TweenCallback(Callable.From(onElapsed));
	}

	private void ShowDeathScreen(Player player)
	{
		// A debug revive during the delay carries on playing.
		if (GodotObject.IsInstanceValid(player) && !player.IsDead || GameSession.Instance?.EndedRun is not { } run)
		{
			return;
		}

		OpenEndScreen(run);
	}

	private void ShowVictoryScreen()
	{
		if (GameSession.Instance?.EndedRun is not { Outcome: RunOutcome.Won } run)
		{
			return;
		}

		if (PlayClosingCutsceneOnVictory && GameSession.Instance.IsGameActive
			&& (GetTree().CurrentScene == this || GameSession.Instance.SceneChangeOverride != null))
		{
			GameSession.Instance.EnterClosingCutscene();
			return;
		}

		OpenEndScreen(run);
	}

	private void OpenEndScreen(SaveSlotMetadata run)
	{
		_pausedForEndScreen = true;
		GetTree().Paused = true;
		// The heart stops as the screen fades in; the near-death red stays.
		ScreenEffects?.StopMotion(DeathScreen.FadeInSeconds);
		DeathScreen.Open(run, GameSession.Instance.ActiveCharacterClass?.DisplayName);
	}

	public override void _ExitTree()
	{
		// Whatever runs after this scene must not inherit the end screen's pause.
		if (_pausedForEndScreen)
		{
			GetTree().Paused = false;
		}
		base._ExitTree();
	}
}