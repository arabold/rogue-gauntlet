using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Admits sound broadcasts, enforces shared voice limits, and owns voices beyond source lifetimes.
/// </summary>
[GlobalClass]
public partial class AudioController : Node
{
	private const string EffectsBus = "Effects";
	private const string UiBus = "UI";

	[Export] public PackedScene WorldSoundScene { get; set; }
	[Export] public Node3D WorldVoicesRoot { get; set; }
	[Export] public Node UiVoicesRoot { get; set; }
	[Export(PropertyHint.Range, "1,64,1")] public int MaxWorldVoices { get; set; } = 24;
	[Export(PropertyHint.Range, "1,16,1")] public int MaxUiVoices { get; set; } = 4;
	/// <summary>Two voices, so a soundtrack that jumps along with its story fades out where it was.</summary>
	[Export] public AudioStreamPlayer StoryVoiceA { get; set; }
	[Export] public AudioStreamPlayer StoryVoiceB { get; set; }
	[Export(PropertyHint.Range, "0.05,4,0.05,suffix:s")] public float StoryFadeSeconds { get; set; } = 0.8f;
	/// <summary>How far the soundtrack may be off its pictures before it jumps back to them.</summary>
	[Export(PropertyHint.Range, "0.05,1,0.05,suffix:s")] public float StoryDriftSeconds { get; set; } = 0.25f;

	private readonly List<WorldVoice> _worldVoices = [];
	private readonly Stack<WorldSound> _idleWorldVoices = [];
	/// <summary>Every UI voice, the one that started longest ago first.</summary>
	private readonly List<AudioStreamPlayer> _uiVoices = [];
	private readonly HashSet<ulong> _validCues = [];
	private readonly Dictionary<SoundKey, double> _lastPlayedAt = [];
	/// <summary>When each cue with a shared wait last played, whatever its source.</summary>
	private readonly Dictionary<ulong, double> _lastPlayedByCue = [];
	private readonly Dictionary<ulong, int> _lastVariantByCue = [];
	private readonly RandomNumberGenerator _random = new();
	/// <summary>The running scene, whose world sounds end with it.</summary>
	private Node _scene;
	private AudioStreamPlayer _storyVoice;
	/// <summary>One fade per voice, so a second jump within a fade lets the first voice finish its own.</summary>
	private readonly Dictionary<AudioStreamPlayer, Tween> _storyFades = [];
	private long _voiceSequence;
	private bool _warnedMissingListener;
	private bool _hasEffectsBus;
	private bool _hasUiBus;

	public int ActiveWorldVoiceCount => _worldVoices.Count;
	/// <summary>The soundtrack of the running story, without one still fading out.</summary>
	public AudioStream StorySound => _storyVoice?.Playing == true ? _storyVoice.Stream : null;
	public int ActiveUiVoiceCount => _uiVoices.Count(voice => GodotObject.IsInstanceValid(voice) && voice.Playing);

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;
		MaxWorldVoices = Mathf.Clamp(MaxWorldVoices, 1, 128);
		MaxUiVoices = Mathf.Clamp(MaxUiVoices, 1, 16);
		_random.Randomize();
		AudioPreferences.LoadAndApply();
		CreateUiVoiceSlots();
		_hasEffectsBus = HasBus(EffectsBus);
		_hasUiBus = HasBus(UiBus);

		SignalBus signalBus = SignalBus.Instance;
		if (signalBus == null)
		{
			GD.PushError("AudioController requires the SignalBus autoload.");
			return;
		}

		this.SubscribeUntilExit(
			signalBus,
			bus => bus.WorldSoundEmitted += OnWorldSoundEmitted,
			bus => bus.WorldSoundEmitted -= OnWorldSoundEmitted);
		this.SubscribeUntilExit(
			signalBus,
			bus => bus.UiSoundEmitted += OnUiSoundEmitted,
			bus => bus.UiSoundEmitted -= OnUiSoundEmitted);
		this.SubscribeUntilExit(signalBus, bus => bus.GamePaused += OnGamePaused, bus => bus.GamePaused -= OnGamePaused);
		this.SubscribeUntilExit(
			signalBus,
			bus => bus.StorySoundEmitted += OnStorySoundEmitted,
			bus => bus.StorySoundEmitted -= OnStorySoundEmitted);
		this.SubscribeUntilExit(
			signalBus,
			_ => SignalBus.CombatContactResolved += OnCombatContactResolved,
			_ => SignalBus.CombatContactResolved -= OnCombatContactResolved);
	}

	public override void _ExitTree()
	{
		TrackScene(null);
		StopWorldSounds();
		base._ExitTree();
	}

	/// <summary>Returns a concise counter line for the audio workbench.</summary>
	public string GetVoiceSummary()
	{
		return $"World {_worldVoices.Count}/{MaxWorldVoices} · UI {ActiveUiVoiceCount}/{MaxUiVoices}";
	}

	/// <summary>Silences the world, as its scene ends.</summary>
	public void StopWorldSounds()
	{
		foreach (WorldVoice voice in _worldVoices.ToArray()) ReleaseWorldVoice(voice.Player);
		_lastPlayedAt.Clear();
		_lastPlayedByCue.Clear();
	}

	private void CreateUiVoiceSlots()
	{
		if (UiVoicesRoot == null)
		{
			GD.PushError("AudioController requires an explicitly wired UiVoicesRoot.");
			return;
		}

		for (int i = 0; i < MaxUiVoices; i++)
		{
			AudioStreamPlayer player = new()
			{
				Name = $"UiVoice{i + 1}",
				Bus = UiBus,
				ProcessMode = ProcessModeEnum.Always
			};
			UiVoicesRoot.AddChild(player);
			_uiVoices.Add(player);
		}
	}

	private void OnWorldSoundEmitted(SoundCueProfile cue, Node source, Vector3 position, float volume)
	{
		if (!_hasEffectsBus || !IsFromRunningScene(cue, source)) return;

		AudioListener3D listener = GetViewport().GetAudioListener3D();
		if (listener == null || !GodotObject.IsInstanceValid(listener))
		{
			if (!_warnedMissingListener)
			{
				GD.PushWarning("World audio is disabled until the current viewport has an AudioListener3D.");
				_warnedMissingListener = true;
			}
			return;
		}

		// Most requests of a crowded floor come from out of earshot, so the distance is asked first.
		float distance = listener.GlobalPosition.DistanceTo(position);
		if (distance > cue.MaxDistance || !IsValid(cue, SoundCueCategory.World) || !CanPlayNow(cue, source)) return;

		if (WorldSoundScene == null || WorldVoicesRoot == null)
		{
			GD.PushError("AudioController requires WorldSoundScene and WorldVoicesRoot to be wired.");
			return;
		}

		if (!TryAdmitWorldVoice(cue, source, distance)) return;

		TrackScene(GetTree().CurrentScene);
		RecordPlayed(cue, source);
		AudioStream stream = SelectVariant(cue);
		float pitch = _random.RandfRange(cue.PitchMinimum, cue.PitchMaximum);
		if (cue.CrowdDropDb > 0f)
			volume *= Mathf.DbToLinear(-cue.CrowdDropDb * _worldVoices.Count(other => other.Cue == cue));
		WorldSound voice = TakeWorldVoice();
		_worldVoices.Add(new(voice, cue, source, distance, ++_voiceSequence));
		// A pause holds what was already sounding. What is asked for during one belongs to what runs on through it: a menu
		// that equips an item, or a cutscene.
		if (GetTree().Paused) voice.ProcessMode = ProcessModeEnum.Always;
		voice.PlayCue(stream, cue, position, pitch, volume, ReleaseWorldVoice);
	}

	/// <summary>
	/// A pause holds the sounds of what it stops, but a cutscene keeps some things running, and those ring out. It says
	/// which only after it has paused the game, hence the wait.
	/// </summary>
	private void OnGamePaused(bool paused)
	{
		if (paused) Callable.From(KeepRunningSourcesAudible).CallDeferred();
	}

	private void KeepRunningSourcesAudible()
	{
		if (!GetTree().Paused) return;
		foreach (WorldVoice voice in _worldVoices)
			if (GodotObject.IsInstanceValid(voice.Source) && voice.Source.IsInsideTree() && voice.Source.CanProcess())
				voice.Player.ProcessMode = ProcessModeEnum.Always;
	}

	private void OnUiSoundEmitted(SoundCueProfile cue, Node source)
	{
		if (!_hasUiBus || _uiVoices.Count == 0 || !IsFromRunningScene(cue, source)
			|| !IsValid(cue, SoundCueCategory.Ui) || !CanPlayNow(cue, source)) return;

		int index = Mathf.Max(_uiVoices.FindIndex(voice => !voice.Playing), 0);
		AudioStreamPlayer player = _uiVoices[index];
		_uiVoices.RemoveAt(index);
		_uiVoices.Add(player);
		player.Stop();
		player.Stream = SelectVariant(cue);
		player.VolumeDb = cue.GainDb;
		player.PitchScale = _random.RandfRange(cue.PitchMinimum, cue.PitchMaximum);
		player.Play();
		RecordPlayed(cue, source);
	}

	private void OnStorySoundEmitted(SoundCueProfile cue, Node source, float position)
	{
		AudioStreamPlayer previous = _storyVoice;
		if (cue != null && previous?.Playing == true && cue.Variants?.Contains(previous.Stream) == true
			&& Mathf.Abs(previous.GetPlaybackPosition() - position) < StoryDriftSeconds) return;

		_storyVoice = null;
		if (previous?.Playing == true) FadeOutStory(previous);
		if (cue == null || !_hasEffectsBus || !IsFromRunningScene(cue, source) || !IsValid(cue, SoundCueCategory.Story)) return;

		AudioStreamPlayer next = previous == StoryVoiceA ? StoryVoiceB : StoryVoiceA;
		if (next == null)
		{
			GD.PushError("AudioController requires two explicitly wired story voices.");
			return;
		}
		if (_storyFades.Remove(next, out Tween fade)) fade.Kill();
		next.Stop();
		// Held by a pause together with its pictures and narrator, so they are still in step afterwards.
		next.ProcessMode = ProcessModeEnum.Pausable;
		next.Stream = SelectVariant(cue);
		next.VolumeDb = cue.GainDb;
		next.PitchScale = _random.RandfRange(cue.PitchMinimum, cue.PitchMaximum);
		next.Play(position);
		_storyVoice = next;
	}

	/// <summary>Fades out a voice whose story has moved on, also while the next scene loads with the game paused.</summary>
	private void FadeOutStory(AudioStreamPlayer voice)
	{
		if (_storyFades.Remove(voice, out Tween running)) running.Kill();
		voice.ProcessMode = ProcessModeEnum.Always;
		Tween fade = CreateTween();
		fade.TweenProperty(voice, "volume_db", -60f, StoryFadeSeconds).SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Quad);
		fade.TweenCallback(Callable.From(voice.Stop));
		_storyFades[voice] = fade;
	}

	/// <summary>Plays one target-authored cue for a completed damaging or defended contact.</summary>
	private void OnCombatContactResolved(in CombatContactFeedback feedback)
	{
		if (feedback.Target == null || !GodotObject.IsInstanceValid(feedback.Target) || !feedback.Target.IsInsideTree())
		{
			return;
		}

		ImpactSurfaceProfile surface = feedback.Target.ImpactSurface;
		if (surface == null)
		{
			return;
		}

		SelectContactCue(in feedback, surface)?.EmitAt(feedback.Target, feedback.Position);
	}

	private static SoundCueProfile SelectContactCue(in CombatContactFeedback feedback, ImpactSurfaceProfile surface) =>
		feedback.Outcome switch
		{
			DamageOutcome.Damaged => SelectDamageCue(feedback.Context, surface),
			DamageOutcome.Blocked => surface.GuardSound,
			DamageOutcome.Parried => surface.ParrySound,
			DamageOutcome.GuardBroken => surface.GuardBreakSound,
			_ => null
		};

	/// <summary>
	/// The target's material sounds only when something solid strikes it. A burn's ticks and lingering fields are silent, and
	/// a spell is heard through its own impact, so magic never clangs on armor.
	/// </summary>
	private static SoundCueProfile SelectDamageCue(in DamageContext contact, ImpactSurfaceProfile surface)
	{
		if (contact.IsTick) return null;
		if (contact.LandedBlow?.Cue != null) return contact.LandedBlow.Cue;
		return contact.IsSolidStrike ? surface.DamageSound : null;
	}

	/// <summary>Only what stands in the running scene is heard.</summary>
	private bool IsFromRunningScene(SoundCueProfile cue, Node source) =>
		cue != null && GodotObject.IsInstanceValid(source) && source.IsInsideTree()
		&& GetTree().CurrentScene is { } scene && (source == scene || scene.IsAncestorOf(source));

	/// <summary>Checks a cue the first time it is heard; authored cues do not change while the game runs.</summary>
	private bool IsValid(SoundCueProfile cue, SoundCueCategory category)
	{
		if (cue.Category != category)
		{
			GD.PushWarning($"Skipping sound cue '{cue.ResourcePath}' routed through the wrong presentation category.");
			return false;
		}

		if (_validCues.Contains(cue.GetInstanceId())) return true;
		if (!cue.Validate(out string error))
		{
			GD.PushWarning($"Skipping invalid sound cue '{cue.ResourcePath}': {error}");
			return false;
		}
		_validCues.Add(cue.GetInstanceId());
		return true;
	}

	private static bool HasBus(string busName)
	{
		if (AudioServer.GetBusIndex(busName) >= 0) return true;
		GD.PushError($"Audio bus '{busName}' is missing. Cues will be skipped instead of routed to Master.");
		return false;
	}

	private bool CanPlayNow(SoundCueProfile cue, Node source)
	{
		if (cue.Chance < 1f && _random.Randf() >= cue.Chance) return false;
		double now = FrameClock.Seconds;
		if (cue.MinIntervalGlobalSeconds > 0f && _lastPlayedByCue.TryGetValue(cue.GetInstanceId(), out double lastOfAny)
			&& now - lastOfAny < cue.MinIntervalGlobalSeconds) return false;
		if (cue.MinIntervalSeconds <= 0f)
		{
			return true;
		}

		SoundKey key = new(cue.GetInstanceId(), source.GetInstanceId());
		if (_lastPlayedAt.TryGetValue(key, out double lastPlayed) && now - lastPlayed < cue.MinIntervalSeconds)
		{
			return false;
		}
		return true;
	}

	private void RecordPlayed(SoundCueProfile cue, Node source)
	{
		if (cue.MinIntervalGlobalSeconds > 0f) _lastPlayedByCue[cue.GetInstanceId()] = FrameClock.Seconds;
		if (cue.MinIntervalSeconds > 0f)
		{
			_lastPlayedAt[new SoundKey(cue.GetInstanceId(), source.GetInstanceId())] = FrameClock.Seconds;
		}

		if (_lastPlayedAt.Count > 512)
		{
			double cutoff = FrameClock.Seconds - 10.0;
			foreach (SoundKey key in _lastPlayedAt.Where(pair => pair.Value < cutoff).Select(pair => pair.Key).ToArray())
			{
				_lastPlayedAt.Remove(key);
			}
		}
	}

	private bool TryAdmitWorldVoice(SoundCueProfile cue, Node source, float distance)
	{
		ulong cueId = cue.GetInstanceId();
		int sourceCount = 0;
		int cueCount = 0;
		foreach (WorldVoice voice in _worldVoices)
		{
			if (voice.Cue.GetInstanceId() != cueId) continue;
			cueCount++;
			if (voice.Source == source) sourceCount++;
		}

		bool sourceLimited = sourceCount >= cue.MaxVoicesPerSource;
		bool cueLimited = cueCount >= cue.MaxVoicesGlobal;
		bool worldLimited = _worldVoices.Count >= MaxWorldVoices;
		if (!sourceLimited && !cueLimited && !worldLimited)
		{
			return true;
		}

		WorldVoice victim = null;
		for (int i = 0; i < _worldVoices.Count; i++)
		{
			WorldVoice voice = _worldVoices[i];
			bool isCandidate = sourceLimited
				? voice.Cue.GetInstanceId() == cueId && voice.Source == source
				: cueLimited ? voice.Cue.GetInstanceId() == cueId : true;
			if (!isCandidate || !(cue.Priority > voice.Cue.Priority
				|| (cue.Priority == voice.Cue.Priority && distance < voice.Distance))) continue;

			if (victim == null
				|| voice.Cue.Priority < victim.Cue.Priority
				|| (voice.Cue.Priority == victim.Cue.Priority && voice.Distance > victim.Distance)
				|| (voice.Cue.Priority == victim.Cue.Priority && voice.Distance == victim.Distance
					&& voice.Sequence < victim.Sequence))
			{
				victim = voice;
			}
		}

		if (victim == null)
		{
			return false;
		}

		ReleaseWorldVoice(victim.Player);
		return true;
	}

	private AudioStream SelectVariant(SoundCueProfile cue)
	{
		ulong cueId = cue.GetInstanceId();
		int count = cue.Variants.Length;
		int selected = _random.RandiRange(0, count - 1);
		if (count > 1 && _lastVariantByCue.TryGetValue(cueId, out int last) && selected == last)
		{
			selected = (selected + 1) % count;
		}
		_lastVariantByCue[cueId] = selected;
		return cue.Variants[selected];
	}

	/// <summary>Follows the running scene, to stop its sounds before its nodes are freed.</summary>
	private void TrackScene(Node scene)
	{
		if (_scene == scene) return;
		if (GodotObject.IsInstanceValid(_scene)) _scene.TreeExiting -= OnSceneExiting;
		_scene = scene;
		if (scene != null) scene.TreeExiting += OnSceneExiting;
	}

	private void OnSceneExiting()
	{
		TrackScene(null);
		StopWorldSounds();
	}

	/// <summary>A finished voice to use again, or a new one: there are never more than <see cref="MaxWorldVoices"/>.</summary>
	private WorldSound TakeWorldVoice()
	{
		if (_idleWorldVoices.TryPop(out WorldSound voice)) return voice;
		voice = WorldSoundScene.Instantiate<WorldSound>();
		WorldVoicesRoot.AddChild(voice);
		return voice;
	}

	private void ReleaseWorldVoice(WorldSound voice)
	{
		int index = _worldVoices.FindIndex(record => record.Player == voice);
		if (index < 0) return;
		_worldVoices.RemoveAt(index);
		voice.Reset();
		_idleWorldVoices.Push(voice);
	}

	private readonly record struct SoundKey(ulong CueId, ulong SourceId);

	private sealed record WorldVoice(
		WorldSound Player,
		SoundCueProfile Cue,
		Node Source,
		float Distance,
		long Sequence);
}
