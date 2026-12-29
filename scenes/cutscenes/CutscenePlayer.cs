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
	[Export] public AudioStreamPlayer MusicPlayer { get; set; }
	[Export] public AudioStreamPlayer SfxPlayer { get; set; }
	[Export] public Button SkipButton { get; set; }
	[Export] public ColorRect Curtain { get; set; }
	[Export] public DeathScreen EndScreen { get; set; }

	private static readonly StringName AcceptAction = "ui_accept";
	private static readonly StringName CancelAction = "ui_cancel";

	public CutsceneSequence ActiveSequence { get; private set; }
	public int CurrentBeatIndex { get; private set; } = -1;
	public bool IsPlaying { get; private set; }
	public bool IsVoicePending => _pendingVoiceStream != null;
	public bool IsMusicDucked => _musicDuckFactor > 0.25f;

	private CharacterClass _activeClass;
	private double _beatRemaining;
	private AudioStream _pendingVoiceStream;
	private double _voiceDelayRemaining;
	private float _musicFadeIn;
	private float _musicDuckFactor;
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
		_wasSlideBeat = false;
		_musicFadeIn = 0f;
		_musicDuckFactor = 0f;
		IsPlaying = true;
		SetProcess(true);
		SignalBus.EmitStorySequenceStarted(sequence);

		SfxPlayer?.Stop();
		if (MusicPlayer != null)
		{
			MusicPlayer.Stop();
			if (sequence.MusicTrack != null)
			{
				MusicPlayer.Stream = sequence.MusicTrack;
				MusicPlayer.VolumeDb = -40f;
				MusicPlayer.Play();
			}
		}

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

		UpdateMusicMix((float)delta);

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

		if (SfxPlayer != null)
		{
			SfxPlayer.Stop();
			if (beat.SoundTrack != null)
			{
				SfxPlayer.Stream = beat.SoundTrack;
				SfxPlayer.VolumeDb = beat.SoundGainDb;
				SfxPlayer.Play();
			}
		}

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

	private void UpdateMusicMix(float dt)
	{
		if (MusicPlayer == null || !MusicPlayer.Playing || ActiveSequence == null)
		{
			return;
		}

		_musicFadeIn = Mathf.Min(1f, _musicFadeIn + dt / 1.4f);
		if (VoicePlayer?.Playing == true)
		{
			_musicDuckFactor = Mathf.Min(1f, _musicDuckFactor + dt / 0.12f);
		}
		else
		{
			_musicDuckFactor = Mathf.Max(0f, _musicDuckFactor - dt / 0.85f);
		}

		bool isFinalBeat = ActiveSequence.Beats != null && CurrentBeatIndex == ActiveSequence.Beats.Length - 1;
		float tailFade = isFinalBeat ? Mathf.Clamp((float)_beatRemaining / 1.4f, 0f, 1f) : 1f;
		float targetDb = ActiveSequence.MusicGainDb + ActiveSequence.MusicDuckDb * _musicDuckFactor;
		MusicPlayer.VolumeDb = Mathf.Lerp(-40f, targetDb, _musicFadeIn * tailFade);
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
		MusicPlayer?.Stop();
		SfxPlayer?.Stop();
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