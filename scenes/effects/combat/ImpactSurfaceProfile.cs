using Godot;

/// <summary>Authored particle and burst choices for damage, guard contact and parry contact.</summary>
[Tool, GlobalClass]
public partial class ImpactSurfaceProfile : Resource
{
	[Export] public SoundCueProfile DamageSound { get; set; }
	[Export] public SoundCueProfile GuardSound { get; set; }
	[Export] public SoundCueProfile ParrySound { get; set; }
	[Export] public SoundCueProfile GuardBreakSound { get; set; }
	[Export] public Godot.Collections.Dictionary<DamageElement, SoundCueProfile> ElementDamageSounds { get; set; } = [];

	[Export] public PackedScene DamageParticles { get; set; }
	[Export] public PackedScene GuardParticles { get; set; }
	[Export] public PackedScene ParryParticles { get; set; }
	[Export] public PackedScene HitFlashEffect { get; set; }
	[Export] public PackedScene GuardFlashEffect { get; set; }
	[Export] public PackedScene ParryFlashEffect { get; set; }
}