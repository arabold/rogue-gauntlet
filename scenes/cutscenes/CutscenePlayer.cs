using Godot;

/// <summary>
/// Plays a <see cref="CutsceneSequence"/> across 2D storybook chronicle slides and the live 3D
/// <see cref="CutsceneStage"/> using simulated delta time, unified word-by-word <see cref="CutsceneCaptionBand"/>
/// captions, voiceover tracks, and one-button skip.
/// </summary>
public partial class CutscenePlayer : Control
{
	[Signal] public delegate void FinishedEventHandler();

	[Export] public CutsceneStage Stage { get; set; }
	[Export] public StorybookSlideStage SlideStage { get; set; }
	[Export] public CutsceneCaptionBand CaptionBand { get; set; }
	[Export] public CutsceneSequence OpeningSequence { get; set; }
	[Export] public CutsceneSequence ClosingDawnSequence { get; set; }
	[Export] public CharacterCatalog FallbackCatalog { get; set; }
	[Export] public AudioStreamPlayer VoicePlayer { get; set; }
	[Export] public Button SkipButton { get; set; }
	[Export] public ColorRect Curtain { get; set; }
	[Export] public DeathScreen EndScreen { get; set; }

	private static readonly StringName AcceptAction = "ui_accept";
	private static readonly StringName CancelAction = "ui_cancel";

	public CutsceneSequence ActiveSequence { get; private set; }
	public int CurrentBeatIndex { get; private set; } = -1;
	public bool IsPlaying { get; private set; }
	public bool IsVoicePending => _pendingVoiceStream != null;

	private CharacterClass _activeClass;
	private double _beatRemaining;
	/// <summary>When each beat begins, on the clock the soundtrack and the shakes follow.</summary>
	private float[] _beatStarts = [];
	private AudioStream _pendingVoiceStream;
	private double _voiceDelayRemaining;
	private Tween _curtainTween;
	private bool _wasSlideBeat;
	private bool _restoreQuitOnBack;
	private GameSession.PendingCutsceneKind _sessionKind;

	public override void _EnterTree()
	{
		_restoreQuitOnBack = GetTree().QuitOnGoBack;
		GetTree().QuitOnGoBack = false;
	}

	public override void _ExitTree() => GetTree().QuitOnGoBack = _restoreQuitOnBack;

	/// <summary>Handles Android's system Back gesture by skipping an active cutscene or closing the Victory Record.</summary>
	public override void _Notification(int what)
	{
		if (what != NotificationWMGoBackRequest || !IsNodeReady() || LoadingScreen.Instance?.IsBlockingInput == true)
		{
			return;
		}
		if (IsPlaying && EndScreen?.Visible != true)
		{
			Skip();
		}
		else if (EndScreen?.Visible == true)
		{
			OnEndScreenDismissed();
		}
	}

	public override void _Ready()
	{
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
		_beatStarts = BeatStarts(sequence);
		_wasSlideBeat = false;
		IsPlaying = true;
		SetProcess(true);
		SignalBus.EmitStorySequenceStarted(sequence);

		SlideStage?.HideStage(immediate: true);
		CaptionBand?.HideBand(immediate: true);
		if (SkipButton != null) SkipButton.Visible = true;

		bool startsWithSlide = sequence.Beats[0]?.IsSlide == true;
		Stage.Configure(characterClass, inventory, sequence.IsDawnMood, sequence.HideWeapons, FirstStageBeat(sequence), sequence.UseDescentGateStage);
		if (startsWithSlide)
		{
			Stage.StopEffects();
		}

		if (LoadingScreen.Instance?.IsCovering == true && LoadingScreen.Instance.BlackCurtain?.Visible == true)
		{
			LoadingScreen.Instance.RevealBlack(fadeSeconds: 1.8f, holdSeconds: 0.35f);
			if (Curtain != null) Curtain.Visible = false;
		}
		else
		{
			float fadeDuration = !sequence.IsDawnMood && startsWithSlide ? 1.6f : 0.45f;
			FadeCurtain(startAlpha: 1f, duration: fadeDuration);
		}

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
		if (!IsPlaying || EndScreen?.Visible == true)
		{
			return;
		}

		if (@event.IsActionReleased(CancelAction))
		{
			GetViewport().SetInputAsHandled();
			Skip();
		}
		else if (SlideStage?.IsShowing == true && @event.IsActionReleased(AcceptAction))
		{
			GetViewport().SetInputAsHandled();
			AdvanceBeat();
		}
	}

	public override void _Process(double delta)
	{
		if (!IsPlaying)
		{
			return;
		}

		if (_pendingVoiceStream != null)
		{
			_voiceDelayRemaining -= delta;
			if (_voiceDelayRemaining <= 0d)
			{
				if (VoicePlayer != null)
				{
					VoicePlayer.Stream = _pendingVoiceStream;
					VoicePlayer.Play();
				}
				_pendingVoiceStream = null;
				_voiceDelayRemaining = 0d;
			}
		}

		_beatRemaining -= delta;
		if (_beatRemaining <= 0d)
		{
			// What the beat ran over comes off the next, or the picture would fall behind the soundtrack.
			double overrun = _beatRemaining;
			AdvanceBeat();
			_beatRemaining += overrun;
		}
		if (IsPlaying && SlideStage != null) SlideStage.ShakeOffset = ShakeAt(StoryTime);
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

		_beatRemaining = Seconds(beat);
		string caption = beat.ResolveCaption(_activeClass?.Id);
		CutsceneVoiceTrack voiceTrack = beat.ResolveVoiceTrack(_activeClass?.Id);
		_pendingVoiceStream = null;
		_voiceDelayRemaining = 0d;
		float voiceDelay = beat.IsSlide ? Mathf.Max(0f, beat.Slide?.TextDelaySeconds ?? 0f) : 0f;
		if (VoicePlayer != null)
		{
			VoicePlayer.Stop();
			if (voiceTrack?.Clip != null)
			{
				if (voiceDelay <= 0.001f)
				{
					VoicePlayer.Stream = voiceTrack.Clip;
					VoicePlayer.Play();
				}
				else
				{
					_pendingVoiceStream = voiceTrack.Clip;
					_voiceDelayRemaining = voiceDelay;
				}
			}
		}

		float captionDelay = voiceTrack?.Clip != null ? voiceDelay : (beat.Slide?.TextDelaySeconds ?? 0.25f);
		CaptionBand?.ShowCaption(caption, beat.Duration, voiceTrack, beat.Slide?.Heading ?? "", captionDelay);

		// The soundtrack runs on through a beat that ends on time and jumps along when the player moves on early.
		SignalBus.EmitStorySoundEmitted(ActiveSequence.Soundtrack, this, _beatStarts[CurrentBeatIndex]);

		if (beat.IsSlide)
		{
			bool leavingStage = CurrentBeatIndex > 0 && !_wasSlideBeat;
			SlideStage?.ShowSlide(beat.Slide, beat.Duration, crossfadeFromPrevious: _wasSlideBeat, fadeInOverStage: leavingStage);
			_wasSlideBeat = true;
			return;
		}

		bool leavingSlides = _wasSlideBeat;
		bool switchingRoom = CurrentBeatIndex > 0 && !leavingSlides && Stage.WillSwitchRoom(beat);
		Stage.ApplyBeat(beat, immediate: CurrentBeatIndex == 0 || leavingSlides || switchingRoom);
		if (leavingSlides)
		{
			SlideStage?.FadeOutToStage(1.15f);
		}
		else if (switchingRoom)
		{
			FadeCurtain(startAlpha: 0.85f, duration: 0.24f);
		}
		_wasSlideBeat = false;
	}

	/// <summary>Seconds since the first beat began, had none been cut short.</summary>
	private float StoryTime => _beatStarts[CurrentBeatIndex] + Seconds(ActiveSequence.Beats[CurrentBeatIndex]) - (float)_beatRemaining;

	private static float Seconds(CutsceneBeat beat) => beat == null ? 0f : Mathf.Max(0.05f, beat.Duration);

	private static float[] BeatStarts(CutsceneSequence sequence)
	{
		var starts = new float[sequence.Beats.Length];
		for (int i = 1; i < starts.Length; i++) starts[i] = starts[i - 1] + Seconds(sequence.Beats[i - 1]);
		return starts;
	}

	/// <summary>Every shake running at <paramref name="time"/>, those of the coming beats included.</summary>
	private Vector2 ShakeAt(float time)
	{
		Vector2 offset = Vector2.Zero;
		for (int i = 0; i < _beatStarts.Length; i++)
			foreach (CutsceneShake shake in ActiveSequence.Beats[i]?.Shakes ?? [])
				if (shake != null) offset += shake.OffsetAt(time - _beatStarts[i] - shake.At);
		return offset;
	}

	private static CutsceneBeat FirstStageBeat(CutsceneSequence sequence)
	{
		if (sequence?.Beats == null)
		{
			return null;
		}
		foreach (CutsceneBeat beat in sequence.Beats)
		{
			if (beat != null && !beat.IsSlide)
			{
				return beat;
			}
		}
		return null;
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
		_wasSlideBeat = false;
		_pendingVoiceStream = null;
		_voiceDelayRemaining = 0d;
		if (LoadingScreen.Instance?.BlackCurtain?.Visible == true)
		{
			LoadingScreen.Instance.Dismiss();
		}
		VoicePlayer?.Stop();
		SignalBus.EmitStorySoundEmitted(null, this);
		Stage?.StopEffects();
		SlideStage?.HideStage(immediate: true);
		CaptionBand?.HideBand(immediate: true);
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