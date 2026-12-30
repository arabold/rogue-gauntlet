using Godot;

/// <summary>Keeps title, story, exploration and boss music alive across scene changes and crossfades between two decks.</summary>
[GlobalClass]
public partial class MusicController : Node
{
	private const string MusicBus = "Music";
	private const float SilentVolumeDb = -60f;

	[Export] public AudioStreamPlayer DeckA { get; set; }
	[Export] public AudioStreamPlayer DeckB { get; set; }
	/// <summary>The title screen's theme; unset, the title plays the exploration loop.</summary>
	[Export] public MusicProfile MenuMusic { get; set; }
	[Export] public MusicProfile ExplorationMusic { get; set; }
	[Export] public MusicProfile BossMusic { get; set; }
	[Export(PropertyHint.Range, "0.1,8,0.1")] public float TransitionSeconds { get; set; } = 1.5f;

	private AudioStreamPlayer _targetDeck;
	private MusicProfile _currentProfile;
	private Tween _transition;
	private bool _warnedMissingBus;
	private Level _level;

	/// <summary>The target context, exposed for the audio workbench.</summary>
	public string CurrentContext { get; private set; } = "Silent";
	/// <summary>The profile the decks are playing or fading to, null when silent.</summary>
	public MusicProfile CurrentMusic => _currentProfile;

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;
		if (DeckA == null || DeckB == null)
		{
			GD.PushError("MusicController requires two explicitly wired music decks.");
			return;
		}

		ConfigureDeck(DeckA);
		ConfigureDeck(DeckB);
		if (AudioServer.GetBusIndex(MusicBus) < 0)
		{
			GD.PushError("MusicController requires the Music audio bus.");
			_warnedMissingBus = true;
			return;
		}

		SignalBus signalBus = SignalBus.Instance;
		if (signalBus == null)
		{
			GD.PushError("MusicController requires the SignalBus autoload.");
			return;
		}
		this.SubscribeUntilExit(signalBus,
			bus =>
			{
				bus.MainMenuEntered += OnMainMenuEntered;
				bus.LevelLoaded += OnLevelLoaded;
				bus.BossEncounterChanged += OnBossEncounterChanged;
				bus.PlayerDeath += OnRunEnded;
				bus.RunVictory += OnRunEnded;
				bus.StorySequenceStarted += OnStorySequenceStarted;
			},
			bus =>
			{
				bus.MainMenuEntered -= OnMainMenuEntered;
				bus.LevelLoaded -= OnLevelLoaded;
				bus.BossEncounterChanged -= OnBossEncounterChanged;
				bus.PlayerDeath -= OnRunEnded;
				bus.RunVictory -= OnRunEnded;
				bus.StorySequenceStarted -= OnStorySequenceStarted;
			});
	}

	/// <summary>Plays the title theme.</summary>
	public void PlayMenu()
	{
		if (MenuMusic == null) PlayExploration();
		else TransitionTo(MenuMusic, "Menu");
	}

	/// <summary>Plays the exploration loop without restarting it across floor changes.</summary>
	public void PlayExploration() => TransitionTo(ExplorationMusic, "Exploration");

	/// <summary>Plays the pressure context for a live boss encounter.</summary>
	public void PlayBoss(MusicProfile theme = null)
	{
		if (theme != null && !theme.Validate(out string error))
		{
			GD.PushWarning($"Skipping invalid gatekeeper theme '{theme.ResourcePath}': {error}");
			theme = null;
		}
		if ((theme ?? BossMusic) is { } profile) TransitionTo(profile, "Boss");
	}

	/// <summary>Fades both decks to silence, for the workbench and the end of a run.</summary>
	public void StopMusic() => TransitionTo(null, "Silent");

	private void OnLevelLoaded(Level level)
	{
		_level = level;
		PlayExploration();
	}

	private void OnMainMenuEntered()
	{
		_level = null;
		PlayMenu();
	}

	private void OnBossEncounterChanged(Level level, bool active, MusicProfile theme)
	{
		if (level != _level || !IsInstanceValid(level)) return;
		if (active) PlayBoss(theme);
		else PlayExploration();
	}

	/// <summary>Death and victory both go quiet, and the floor left behind can no longer change the music.</summary>
	private void OnRunEnded(Player player)
	{
		_level = null;
		StopMusic();
	}

	/// <summary>The opening hands over to the first level that loads, the closing holds until the menu.</summary>
	private void OnStorySequenceStarted(CutsceneSequence sequence)
	{
		_level = null;
		TransitionTo(sequence?.Music, "Story");
	}

	private void TransitionTo(MusicProfile profile, string context)
	{
		if (DeckA == null || DeckB == null || _warnedMissingBus) return;
		if (profile != null && !profile.Validate(out string error))
		{
			GD.PushWarning($"Skipping invalid music profile '{profile.ResourcePath}': {error}");
			return;
		}
		CurrentContext = profile == null ? "Silent" : context;
		if (profile == _currentProfile && (_targetDeck?.Playing == true || profile == null)) return;

		_transition?.Kill();
		_transition = null;
		if (profile == null)
		{
			_currentProfile = null;
			_targetDeck = null;
			FadeTo(null);
			return;
		}

		AudioStreamPlayer incoming = FindPlayingDeck(profile.Stream) ?? ChooseIncomingDeck();
		if (incoming.Stream != profile.Stream)
		{
			incoming.Stop();
			incoming.Stream = profile.Stream;
		}
		if (!incoming.Playing)
		{
			incoming.VolumeDb = SilentVolumeDb;
			incoming.Play();
		}

		_currentProfile = profile;
		_targetDeck = incoming;
		FadeTo(incoming, profile.GainDb);
	}

	/// <summary>Brings one deck up and fades the other out, or both when <paramref name="incoming"/> is null.</summary>
	private void FadeTo(AudioStreamPlayer incoming, float gainDb = 0)
	{
		var transition = CreateTween();
		transition.SetParallel(true);
		if (incoming != null)
			transition.TweenProperty(incoming, "volume_db", gainDb, TransitionSeconds)
				.SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
		TweenPropertyToSilence(transition, DeckA, incoming);
		TweenPropertyToSilence(transition, DeckB, incoming);
		transition.Finished += () =>
		{
			StopIfNotTarget(DeckA, incoming);
			StopIfNotTarget(DeckB, incoming);
		};
		_transition = transition;
	}

	private void TweenPropertyToSilence(Tween transition, AudioStreamPlayer deck, AudioStreamPlayer target)
	{
		if (deck == target || !deck.Playing) return;
		transition.TweenProperty(deck, "volume_db", SilentVolumeDb, TransitionSeconds)
			.SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
	}

	private AudioStreamPlayer FindPlayingDeck(AudioStream stream)
	{
		if (DeckA.Playing && DeckA.Stream == stream) return DeckA;
		if (DeckB.Playing && DeckB.Stream == stream) return DeckB;
		return null;
	}

	private AudioStreamPlayer ChooseIncomingDeck()
	{
		if (_targetDeck == DeckA) return DeckB;
		if (_targetDeck == DeckB) return DeckA;
		if (!DeckA.Playing) return DeckA;
		if (!DeckB.Playing) return DeckB;
		return DeckA.VolumeDb <= DeckB.VolumeDb ? DeckA : DeckB;
	}

	private void StopIfNotTarget(AudioStreamPlayer deck, AudioStreamPlayer target)
	{
		if (deck != target) deck.Stop();
	}

	private void ConfigureDeck(AudioStreamPlayer deck)
	{
		deck.Bus = MusicBus;
		deck.VolumeDb = SilentVolumeDb;
		deck.ProcessMode = ProcessModeEnum.Always;
	}
}
