using Godot;

/// <summary>
/// What an actor shows for one buff look: a strong burst as the buff takes hold, then a quieter effect while it lasts,
/// so an empowered actor stays recognizable. Either may stay empty.
/// </summary>
[Tool]
[GlobalClass]
public partial class BuffAppearance : Resource
{
	[Export] public StatusCondition Condition { get; set; }
	/// <summary>The burst effect played once when the look starts; a refresh never replays it.</summary>
	[Export] public WorldEffectDefinition Activation { get; set; }
	/// <summary>The sustained effect held while the look lasts.</summary>
	[Export] public WorldEffectDefinition Sustained { get; set; }
	/// <summary>Seconds between repeats of the burst while the look lasts, for a buff that works in pulses; zero plays it once.</summary>
	[Export(PropertyHint.Range, "0,10,0.05,suffix:s")] public float PulseSeconds { get; set; }
}
