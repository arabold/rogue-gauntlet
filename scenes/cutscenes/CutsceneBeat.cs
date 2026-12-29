using Godot;
using Godot.Collections;

/// <summary>
/// One authored beat in a <see cref="CutsceneSequence"/>: duration, narrator caption (with optional per-class kickers
/// and voiceover clip), moving perspective cinematography (dolly/crane, orbit, pan, FOV zoom, DOF bokeh), and
/// deadpan hero stage cues.
/// </summary>
[Tool]
[GlobalClass]
public partial class CutsceneBeat : Resource
{
	[Export(PropertyHint.Range, "0.5,20,0.1,suffix:s")] public float Duration { get; set; } = 4.0f;
	[Export(PropertyHint.MultilineText)] public string Caption { get; set; } = "";
	[Export] public Dictionary<string, string> ClassCaptions { get; set; } = [];
	[Export] public CutsceneVoiceTrack VoiceTrack { get; set; }
	[Export] public Dictionary<string, CutsceneVoiceTrack> ClassVoiceTracks { get; set; } = [];
	/// <summary>What the scene itself sounds like, a Story cue under the narration. Unset leaves the beat to music and voice.</summary>
	[Export] public SoundCueProfile SoundCue { get; set; }

	[ExportGroup("Storybook Slide")]
	[Export] public StorybookSlideProfile Slide { get; set; }

	public bool IsSlide => Slide?.Plate != null;

	[ExportGroup("Camera")]
	[Export] public bool CutToStart { get; set; } = true;
	[Export] public Vector3 StartOffset { get; set; } = new(3.5f, 3.2f, 5.5f);
	[Export] public Vector3 EndOffset { get; set; } = new(2.5f, 2.4f, 4.2f);
	[Export(PropertyHint.Range, "-180,180,1,suffix:°")] public float OrbitDegrees { get; set; }
	[Export] public Vector3 StartLookAtOffset { get; set; } = Vector3.Up * 1.0f;
	[Export] public Vector3 EndLookAtOffset { get; set; } = Vector3.Up * 1.0f;
	[Export(PropertyHint.Range, "15,90,1,suffix:°")] public float StartFov { get; set; } = 44f;
	[Export(PropertyHint.Range, "15,90,1,suffix:°")] public float EndFov { get; set; } = 38f;
	[Export(PropertyHint.Range, "0,15,0.1,suffix:s")] public float CameraTweenSeconds { get; set; } = 4.0f;
	[Export(PropertyHint.Range, "0,1,0.01")] public float DofBlurAmount { get; set; } = 0.16f;
	[Export(PropertyHint.Range, "1,25,0.5,suffix:m")] public float DofFarTransition { get; set; } = 6.0f;

	[ExportGroup("Stage")]
	[Export] public RoomType StageRoomType { get; set; }
	[Export] public WorldTag StageLook { get; set; }
	[Export] public ulong StageSeed { get; set; }
	[Export] public bool HideHero { get; set; }
	[Export] public bool EnterDarkness { get; set; }
	[Export] public bool PlayHealingWisps { get; set; }
	[Export] public bool PlayLightFlood { get; set; }
	[Export] public bool PlayFallingRocks { get; set; }

	[ExportGroup("Hero")]
	[Export] public bool HasHeroSnap { get; set; }
	[Export] public Vector3 SnapHeroOffset { get; set; } = Vector3.Zero;
	[Export(PropertyHint.Range, "-180,180,1,suffix:°")] public float SnapHeroYawDegrees { get; set; }
	[Export] public bool HeroStandoffPose { get; set; }
	[Export] public bool SuppressHeroLight { get; set; }
	[Export] public StringName HeroClip { get; set; } = "";
	[Export] public StringName HeroArrivalClip { get; set; } = "";
	[Export] public bool LoopHeroClip { get; set; }
	[Export] public Vector3 HeroMoveOffset { get; set; } = Vector3.Zero;
	[Export(PropertyHint.Range, "0,10,0.1,suffix:s")] public float HeroMoveSeconds { get; set; }
	[Export] public bool ClimbStairs { get; set; }
	[Export(PropertyHint.Range, "-180,180,1,suffix:°")] public float HeroTurnDeltaDegrees { get; set; }
	[Export(PropertyHint.Range, "0,1,0.05")] public float HeroEyeSquint { get; set; }
	[Export(PropertyHint.Range, "0,1,0.05")] public float HeroEyeLookDown { get; set; }
	[Export] public bool HeroEyeBlink { get; set; }
	[Export(PropertyHint.Range, "0,10,0.05,suffix:s")] public float HeroEyeCueDelay { get; set; }
	[Export] public bool TriggerTremor { get; set; }

	/// <summary>Returns the class-specific caption if authored for <paramref name="classId"/>, else <see cref="Caption"/>.</summary>
	public string ResolveCaption(string classId) =>
		!string.IsNullOrEmpty(classId) && ClassCaptions.TryGetValue(classId, out string line) && !string.IsNullOrEmpty(line)
			? line
			: Caption;

	/// <summary>Returns the class-specific voiceover track if authored for <paramref name="classId"/>, else <see cref="VoiceTrack"/>.</summary>
	public CutsceneVoiceTrack ResolveVoiceTrack(string classId) =>
		!string.IsNullOrEmpty(classId) && ClassVoiceTracks.TryGetValue(classId, out CutsceneVoiceTrack track) && track != null
			? track
			: VoiceTrack;
}