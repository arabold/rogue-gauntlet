using Godot;

public enum WorldEffectLifetime { Burst, Sustained }
public enum WorldEffectAnchor { Origin, Body, Ground, Overhead }
public enum WorldEffectRetrigger { Restart, Overlap, IgnoreWhileActive }
public enum WorldEffectResult { Started, Unchanged, Suppressed, Rejected }

/// <summary>Shared immutable presentation selection; the scene owns its authored look and timing.</summary>
[Tool]
[GlobalClass]
public partial class WorldEffectDefinition : Resource
{
	[Export] public StringName Id { get; set; } = "";
	[Export] public PackedScene Scene { get; set; }
	/// <summary>Plays where the effect starts, once: a burst's own sound, or a sustained effect taking hold.</summary>
	[Export] public SoundCueProfile StartCue { get; set; }
	/// <summary>Plays once when a sustained effect lets go, such as ice breaking apart; not when it is cut off.</summary>
	[Export] public SoundCueProfile EndCue { get; set; }
	/// <summary>
	/// The effect lets go of a dying actor the ordinary way instead of vanishing with the first blow that kills it: a
	/// frozen enemy's crystals still break apart. Its skin on the actor ends at once either way.
	/// </summary>
	[Export] public bool LetsGoOnDeath { get; set; }
	[Export] public WorldEffectLifetime Lifetime { get; set; }
	[Export] public WorldEffectAnchor Anchor { get; set; }
	[Export] public WorldEffectRetrigger Retrigger { get; set; }
	[Export(PropertyHint.Range, "1,8,1")] public int MaxConcurrent { get; set; } = 2;
	[Export] public bool SuppressWhileInvisible { get; set; } = true;
	/// <summary>
	/// Optional second burst started with this one at the same place in the world. It stays there when the actor moves on
	/// and may outlive this one: the rift or mist a teleport leaves behind.
	/// </summary>
	[Export] public WorldEffectDefinition Wake { get; set; }
}