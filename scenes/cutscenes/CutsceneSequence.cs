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
	/// <summary>
	/// Everything the story sounds like besides music and voice: one Story cue as long as all beats together, so a sound can
	/// begin before its picture and carry on into the next.
	/// </summary>
	[Export] public SoundCueProfile Soundtrack { get; set; }
	[Export] public bool UseDescentGateStage { get; set; }
	[Export] public CutsceneBeat[] Beats { get; set; } = [];
}
