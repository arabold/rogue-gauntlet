using Godot;

/// <summary>
/// Voiceover clip and optional per-word / per-sentence timestamps aligned to the beat's caption text. Used by
/// <see cref="CutscenePlayer"/> and <see cref="CutsceneCaptionBand"/> across both storybook slides and 3D scenes.
/// </summary>
[Tool]
[GlobalClass]
public partial class CutsceneVoiceTrack : Resource
{
	[Export] public AudioStream Clip { get; set; }
	[Export] public float[] WordStartTimes { get; set; } = [];
	[Export] public float[] WordEndTimes { get; set; } = [];
	[Export] public float[] SentenceEndTimes { get; set; } = [];
}