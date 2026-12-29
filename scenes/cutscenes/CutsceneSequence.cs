using Godot;

/// <summary>
/// Data-driven sequence of <see cref="CutsceneBeat"/>s played on <see cref="CutscenePlayer"/>.
/// </summary>
[Tool]
[GlobalClass]
public partial class CutsceneSequence : Resource
{
	[Export] public string Id { get; set; } = "";
	[Export] public bool IsDawnMood { get; set; }
	[Export] public bool HideWeapons { get; set; }
	/// <summary>Plays from the first beat and stays under whatever follows; unset fades the music to silence.</summary>
	[Export] public MusicProfile Music { get; set; }
	[Export] public bool UseDescentGateStage { get; set; }
	[Export] public AudioStream MusicTrack { get; set; }
	[Export(PropertyHint.Range, "-48,6,0.5")] public float MusicGainDb { get; set; } = -10f;
	[Export(PropertyHint.Range, "-24,0,0.5")] public float MusicDuckDb { get; set; } = -7f;
	[Export] public CutsceneBeat[] Beats { get; set; } = [];
}
