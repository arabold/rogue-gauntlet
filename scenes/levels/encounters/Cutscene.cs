using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// A moment the whole game stops for. After a short cue the game pauses, the camera glides from the hero to the subject,
/// turning if the player looks at its back (<see cref="GameCameraRig.Stage"/>), the subject performs, and the view returns
/// to the hero as the player left it. Holding the attack button, or a finger on the screen, skips it (<see cref="SkipPrompt"/>). It waits for any
/// menu that already holds the game.
/// </summary>
public abstract partial class Cutscene : Node
{
	[ExportGroup("Timing")]
	/// <summary>What led to the cutscene has this long before the game pauses.</summary>
	[Export(PropertyHint.Range, "0.1,3,0.05,suffix:s")] public float CueSeconds { get; set; } = .45f;
	[Export(PropertyHint.Range, "0.1,3,0.05,suffix:s")] public float ApproachSeconds { get; set; } = .9f;
	/// <summary>How long the view rests on the subject once the performance is over.</summary>
	[Export(PropertyHint.Range, "0,3,0.05,suffix:s")] public float RestSeconds { get; set; } = .5f;
	[Export(PropertyHint.Range, "0.1,3,0.05,suffix:s")] public float ReturnSeconds { get; set; } = .75f;
	/// <summary>The way back after a skip.</summary>
	[Export(PropertyHint.Range, "0.05,3,0.05,suffix:s")] public float SkippedReturnSeconds { get; set; } = .3f;

	[ExportGroup("Interface")]
	[Export] public SkipPrompt SkipPrompt { get; set; }

	private enum Step { Waiting, Cue, Approach, Performance, Return }

	/// <summary>A performance that never ends must not hold the game.</summary>
	private const float LongestPerformance = 12f;
	/// <summary>Flames this near the subject, which the shot may show, burn on.</summary>
	private const float FlameReach = 24f;

	private readonly List<(Node Node, ProcessModeEnum Mode)> _running = [];
	private GameCameraRig _camera;
	private Step _step;
	private float _rested, _weight, _returnFrom, _returnSeconds;

	protected Level Level { get; private set; }
	/// <summary>Seconds since the current part of the cutscene began.</summary>
	protected float Elapsed { get; private set; }
	protected bool IsPerforming => _step == Step.Performance;

	/// <summary>Whether the cutscene has the stage, the game paused for it.</summary>
	public bool IsPlaying => _step > Step.Cue;

	/// <summary>The view of the subject; null once it is gone.</summary>
	protected abstract CameraShot? Shot { get; }

	/// <summary>The game has just paused for the cutscene.</summary>
	protected virtual void OnBegin() { }
	/// <summary>The camera has arrived.</summary>
	protected abstract void OnPerform();
	/// <summary>Carries the performance on; true once there is nothing left to see.</summary>
	protected abstract bool Perform();
	/// <summary>Puts everything where the performance would have left it.</summary>
	protected abstract void Complete();
	/// <summary>The game is about to go on.</summary>
	protected virtual void OnEnd() { }
	/// <summary>The hero died, or the subject vanished, before the game paused: there is nobody to show it to.</summary>
	protected virtual void OnCancelled() { }

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;
		Enter(Step.Waiting);
	}

	protected void Prepare(Level level) => Level = level;

	/// <summary>Starts the cutscene unless it already runs.</summary>
	public virtual void Play()
	{
		if (_step != Step.Waiting) return;
		// Explored before the pause, for the fog redraws itself with the game.
		if (Level.Floor.GatekeeperRoom is { } room) Level.Discovery?.RevealRoom(room.Id);
		Enter(Step.Cue);
	}

	public override void _Process(double delta)
	{
		// The cue still belongs to the game, which a menu may have paused.
		if (_step == Step.Cue && GetTree().Paused) return;
		Elapsed += (float)delta;
		switch (_step)
		{
			case Step.Cue when Elapsed >= CueSeconds:
				Begin();
				break;
			case Step.Approach:
				Look(Elapsed / ApproachSeconds);
				if (Elapsed < ApproachSeconds) break;
				OnPerform();
				Enter(Step.Performance);
				break;
			case Step.Performance:
				Look(1);
				if (Perform())
				{
					_rested += (float)delta;
					if (_rested >= RestSeconds) Leave(ReturnSeconds);
				}
				else if (Elapsed >= LongestPerformance)
				{
					Complete();
					Leave(ReturnSeconds);
				}
				break;
			case Step.Return:
				Look(_returnFrom * (1 - Mathf.Min(1, Elapsed / _returnSeconds)));
				if (Elapsed >= _returnSeconds)
				{
					End();
					return;
				}
				break;
		}
		if (IsPlaying && SkipPrompt.Advance((float)delta, _step != Step.Return)) Skip();
	}

	private void Begin()
	{
		// A hero who died on the threshold gets the death screen instead.
		if (Shot is not { } shot || GetTree().GetFirstNodeInGroup("player") is Player { IsDead: true })
		{
			Enter(Step.Waiting);
			OnCancelled();
			return;
		}
		GetTree().Paused = true;
		SignalBus.EmitGamePaused(true);
		_camera = GameCameraRig.Of(this);
		_rested = 0;
		SkipPrompt.Reset();
		OnBegin();
		KeepSceneryRunning(shot.Center);
		Enter(Step.Approach);
	}

	/// <summary>Lets <paramref name="node"/> and all under it run through the pause, until the cutscene ends.</summary>
	protected void KeepRunning(Node node)
	{
		if (node == null) return;
		_running.Add((node, node.ProcessMode));
		node.ProcessMode = ProcessModeEnum.Always;
	}

	/// <summary>The flames, embers and air in the shot do not freeze with the game, and walls are cut for its view.</summary>
	private void KeepSceneryRunning(Vector3 center)
	{
		KeepRunning(Level.Atmosphere);
		KeepRunning(Level.Discovery?.Cutaway);
		foreach (var flame in Level.MapGenerator.FindChildren("*", "GPUParticles3D", true, false).OfType<GpuParticles3D>())
			if (flame.ProcessMode == ProcessModeEnum.Inherit && flame.GlobalPosition.HorizontalDistanceTo(center) < FlameReach) KeepRunning(flame);
	}

	private void Look(float weight)
	{
		_weight = weight;
		if (IsInstanceValid(_camera) && Shot is { } shot) _camera.Stage(shot, Mathf.SmoothStep(0, 1, weight));
	}

	/// <summary>Jumps to the end of the performance and hands the game back.</summary>
	public void Skip()
	{
		if (_step is not (Step.Approach or Step.Performance)) return;
		Complete();
		Leave(SkippedReturnSeconds);
	}

	private void Leave(float seconds)
	{
		_returnFrom = _weight;
		_returnSeconds = seconds;
		Enter(Step.Return);
	}

	private void Enter(Step step)
	{
		_step = step;
		Elapsed = 0;
		SetProcess(step != Step.Waiting);
	}

	private void End()
	{
		Enter(Step.Waiting);
		SkipPrompt.Reset();
		OnEnd();
		foreach (var (node, mode) in _running)
			if (IsInstanceValid(node)) node.ProcessMode = mode;
		_running.Clear();
		if (IsInstanceValid(_camera)) _camera.EndShot();
		GetTree().Paused = false;
		SignalBus.EmitGamePaused(false);
	}

	/// <summary>A floor torn down in mid-cutscene never leaves the game paused.</summary>
	public override void _ExitTree()
	{
		if (IsPlaying) End();
	}
}