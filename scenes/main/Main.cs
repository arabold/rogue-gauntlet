using Godot;
using System.Linq;

/// <summary>
/// The gameplay scene: has the session configure and generate the level, binds the screen effects to the hero, and
/// reports the run on the death screen once the hero dies. The <see cref="GameCameraRig"/>
/// follows the hero on its own.
/// </summary>
public partial class Main : Node
{
	private Tween _deathScreenDelay;
	private bool _pausedForDeath;

	/// <summary>Records discoveries for real runs, leaving unsaved playtests out of the player's journal.</summary>
	[Export] public BestiaryObserver Bestiary { get; set; }

	/// <summary>Full-screen effects bound to the player when it spawns. Optional.</summary>
	[Export] public ScreenEffectsLayer ScreenEffects { get; set; }
	/// <summary>Optional nearby-world reflection capture, explicitly bound to the spawned hero.</summary>
	[Export] public LocalReflectionProbe Reflections { get; set; }

	/// <summary>Reports the fallen run and leaves for the menu. Optional: unassigned, the scene carries on after a death.</summary>
	[Export] public DeathScreen DeathScreen { get; set; }

	/// <summary>Seconds the hero's death plays out before the game pauses under the death screen.</summary>
	[Export(PropertyHint.Range, "0,10,0.1")] public float DeathScreenDelay { get; set; } = 2.5f;

	public override async void _Ready()
	{
		GD.Print("Main scene is ready");
		this.SubscribeUntilExit(
			SignalBus.Instance,
			signalBus =>
			{
				signalBus.PlayerSpawned += OnPlayerSpawned;
				signalBus.PlayerDeath += OnPlayerDeath;
			},
			signalBus =>
			{
				signalBus.PlayerSpawned -= OnPlayerSpawned;
				signalBus.PlayerDeath -= OnPlayerDeath;
			});
		if (DeathScreen != null)
		{
			DeathScreen.Dismissed += () => GameSession.Instance?.ReturnToMenu();
		}

		var level = GetNode<Level>("Level");
		Bestiary?.SetPhysicsProcess(GameSession.Instance?.IsGameActive == true);
		GameSession.Instance?.ConfigureLevel(level);
		if (LoadingScreen.Instance?.IsCovering == true)
		{
			// Do not simulate a partially generated floor between loading frames.
			SceneTree tree = GetTree();
			bool wasPaused = tree.Paused;
			tree.Paused = true;
			try
			{
				await level.GenerateAsync(async () =>
				{
					await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
					if (!IsInstanceValid(level) || !level.IsInsideTree()) throw new System.OperationCanceledException();
				});
			}
			catch (System.OperationCanceledException) { return; }
			finally { if (IsInstanceValid(tree)) tree.Paused = wasPaused; }
		}
		else level.Generate();

		var player = GetTree().GetNodesInGroup("player").OfType<Player>().FirstOrDefault();
		if (player != null)
		{
			OnPlayerSpawned(player);
		}
	}

	private void OnPlayerSpawned(Player player)
	{
		// Spawning can report the same player more than once; binding again connects each signal only once.
		ScreenEffects?.Bind(player);
		if (Reflections != null) Reflections.Focus = player;
	}

	private void OnPlayerDeath(Player player)
	{
		Bestiary?.SetPhysicsProcess(false);
		if (DeathScreen == null)
		{
			return;
		}

		_deathScreenDelay?.Kill();
		_deathScreenDelay = CreateTween();
		_deathScreenDelay.TweenInterval(DeathScreenDelay);
		_deathScreenDelay.TweenCallback(Callable.From(() => ShowDeathScreen(player)));
	}

	private void ShowDeathScreen(Player player)
	{
		// A debug revive during the delay carries on playing.
		if (GodotObject.IsInstanceValid(player) && !player.IsDead || GameSession.Instance?.FallenRun is not { } run)
		{
			return;
		}

		_pausedForDeath = true;
		GetTree().Paused = true;
		// The heart stops as the screen fades in; the near-death red stays.
		ScreenEffects?.StopMotion(DeathScreen.FadeInSeconds);
		DeathScreen.Open(run, GameSession.Instance.ActiveCharacterClass?.DisplayName);
	}

	public override void _ExitTree()
	{
		// Whatever runs after this scene must not inherit the death screen's pause.
		if (_pausedForDeath)
		{
			GetTree().Paused = false;
		}
		base._ExitTree();
	}
}