using Godot;

/// <summary>
/// What an attack's own landed blow looks and sounds like, in place of the light flash and the surface sound of an ordinary
/// one: a whole body crashing into the target, or teeth sinking in. Presentation only; the attack's effects do the throwing.
/// </summary>
[Tool, GlobalClass]
public partial class LandedBlow : Resource
{
	/// <summary>Sounds instead of the target's <see cref="ImpactSurfaceProfile"/>; null leaves that one.</summary>
	[Export] public SoundCueProfile Cue { get; set; }
	/// <summary>Shown at the contact instead of the target's hit flash; null leaves that one.</summary>
	[Export] public PackedScene Burst { get; set; }
	/// <summary>Dust and camera shake at the target's feet. Leave its own cue empty: <see cref="Cue"/> is the sound.</summary>
	[Export] public GroundImpact Ground { get; set; }
	[Export(PropertyHint.Range, "0.1,6,0.05,suffix:m")] public float GroundRadius { get; set; } = 2.2f;
	/// <summary>How hard the blow visibly knocks the target off its feet; zero leaves it standing (<see cref="CombatVisualMotionComponent.Jolt"/>).</summary>
	[Export(PropertyHint.Range, "0,3,0.05")] public float Jolt { get; set; }
}
