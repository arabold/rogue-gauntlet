using Godot;

/// <summary>
/// Plays a <see cref="CutsceneSequence"/> over <see cref="CutsceneStage"/> using simulated delta time, showing
/// themed subtitles, voiceover hooks, and one-button skip. Drives Opening and Closing Dawn flows when entered via
/// <see cref="GameSession"/>, or can be driven directly via <see cref="Start"/> in tests.
/// </summary>
public partial class CutscenePlayer : Control
{
	[Signal] public delegate void FinishedEventHandler();

	[Export] public CutsceneStage Stage { get; set; }
	[Export] public CutsceneSequence OpeningSequence { get; set; }
	[Export] public CutsceneSequence ClosingDawnSequence { get; set; }
	[Export] public CharacterCatalog FallbackCatalog { get; set; }
	[Export] public AudioStreamPlayer VoicePlayer { get; set; }
	[Export] public Control TopBar { get; set; }
	[Export] public Control CaptionPanel { get; set; }
	[Export] public Label CaptionLabel { get; set; }
	[Export] public Button SkipButton { get; set; }
	[Export] public ColorRect Curtain { get; set; }
	[Export] public DeathScreen EndScreen { get; set; }

	private static readonly StringName CancelAction = "ui_cancel";

	public CutsceneSequence ActiveSequence { get; private set; }
	public int CurrentBeatIndex { get; private set; } = -1;
	public bool IsPlaying { get; private set; }

	private CharacterClass _activeClass;
	private double _beatRemaining;
	private Tween _curtainTween;
	private GameSession.PendingCutsceneKind _sessionKind;

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;
		SetProcess(false);

		if (SkipButton != null)
		{
			SkipButton.Pressed += Skip;
		}
		if (EndScreen != null)
		{
			EndScreen.Dismissed += OnEndScreenDismissed;
			EndScreen.Visible = false;
		}

		GameSession session = GameSession.Instance;
		_sessionKind = session?.PendingCutscene ?? GameSession.PendingCutsceneKind.None;
		if (_sessionKind == GameSession.PendingCutsceneKind.Opening && OpeningSequence != null)
		{
			Start(OpeningSequence, session.ActiveCharacterClass ?? FallbackCatalog?.DefaultClass);
		}
		else if (_sessionKind == GameSession.PendingCutsceneKind.ClosingDawn && ClosingDawnSequence != null)
		{
			Start(ClosingDawnSequence, session.ActiveCharacterClass ?? FallbackCatalog?.DefaultClass, session.VictoryInventory);
		}
	}

	/// <summary>Starts playing <paramref name="sequence"/> with <paramref name="characterClass"/> and optional <paramref name="inventory"/>.</summary>
	public void Start(CutsceneSequence sequence, CharacterClass characterClass, Inventory inventory = null)
	{
		characterClass ??= FallbackCatalog?.DefaultClass;
		if (sequence == null || sequence.Beats == null || sequence.Beats.Length == 0 || Stage == null)
		{
			GD.PushError($"{Name}: cannot start cutscene without a Stage and non-empty CutsceneSequence.");
			return;
		}

		_activeClass = characterClass;
		ActiveSequence = sequence;
		CurrentBeatIndex = -1;
		IsPlaying = true;
		SetProcess(true);

		if (TopBar != null) TopBar.Visible = true;
		if (CaptionPanel != null) CaptionPanel.Visible = true;
		if (SkipButton != null) SkipButton.Visible = true;

		Stage.Configure(characterClass, inventory, sequence.IsDawnMood, sequence.HideWeapons, sequence.Beats[0]);

		FadeCurtain(startAlpha: 1f, duration: 0.45f);

		AdvanceBeat();
	}

	/// <summary>Skips the active cutscene immediately.</summary>
	public void Skip()
	{
		if (!IsPlaying)
		{
			return;
		}

		Complete();
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (IsPlaying && EndScreen?.Visible != true && @event.IsActionReleased(CancelAction))
		{
			GetViewport().SetInputAsHandled();
			Skip();
		}
	}

	public override void _Process(double delta)
	{
		if (!IsPlaying)
		{
			return;
		}

		_beatRemaining -= delta;
		if (_beatRemaining <= 0d)
		{
			AdvanceBeat();
		}
	}

	private void AdvanceBeat()
	{
		CurrentBeatIndex++;
		if (ActiveSequence == null || CurrentBeatIndex >= ActiveSequence.Beats.Length)
		{
			Complete();
			return;
		}

		CutsceneBeat beat = ActiveSequence.Beats[CurrentBeatIndex];
		if (beat == null)
		{
			AdvanceBeat();
			return;
		}

		_beatRemaining = Mathf.Max(0.05f, beat.Duration);
		if (CaptionLabel != null)
		{
			CaptionLabel.Text = beat.ResolveCaption(_activeClass?.Id);
		}
		if (VoicePlayer != null)
		{
			VoicePlayer.Stop();
			if (beat.VoiceClip != null)
			{
				VoicePlayer.Stream = beat.VoiceClip;
				VoicePlayer.Play();
			}
		}
		bool switchingRoom = CurrentBeatIndex > 0 && Stage.WillSwitchRoom(beat);
		Stage.ApplyBeat(beat, immediate: CurrentBeatIndex == 0 || switchingRoom);
		if (switchingRoom)
		{
			FadeCurtain(startAlpha: 0.85f, duration: 0.24f);
		}
	}

	private void FadeCurtain(float startAlpha, float duration)
	{
		if (Curtain == null)
		{
			return;
		}

		_curtainTween?.Kill();
		Color startColor = Curtain.Color;
		startColor.A = startAlpha;
		Curtain.Color = startColor;
		Curtain.Visible = true;
		_curtainTween = CreateTween();
		_curtainTween.TweenProperty(Curtain, "color:a", 0f, duration);
		_curtainTween.TweenCallback(Callable.From(() =>
		{
			if (GodotObject.IsInstanceValid(Curtain)) Curtain.Visible = false;
		}));
	}

	private void Complete()
	{
		IsPlaying = false;
		SetProcess(false);
		VoicePlayer?.Stop();
		Stage?.StopEffects();
		if (TopBar != null) TopBar.Visible = false;
		if (CaptionPanel != null) CaptionPanel.Visible = false;
		if (SkipButton != null) SkipButton.Visible = false;

		EmitSignalFinished();

		if (_sessionKind == GameSession.PendingCutsceneKind.Opening)
		{
			GameSession.Instance?.FinishOpeningCutscene();
		}
		else if (_sessionKind == GameSession.PendingCutsceneKind.ClosingDawn && EndScreen != null
			&& GameSession.Instance?.EndedRun is { } run)
		{
			EndScreen.Open(run, _activeClass?.DisplayName);
		}
	}

	private void OnEndScreenDismissed()
	{
		if (_sessionKind == GameSession.PendingCutsceneKind.ClosingDawn)
		{
			GameSession.Instance?.ReturnToMenu();
		}
	}
}
