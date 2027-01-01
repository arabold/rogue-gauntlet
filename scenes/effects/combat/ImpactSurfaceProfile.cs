using Godot;

/// <summary>What a body is made of: the sounds, particles and bursts of a blow that hurts it, or that its guard or parry meets.</summary>
[Tool, GlobalClass]
public partial class ImpactSurfaceProfile : Resource
{
	[Export] public SoundCueProfile DamageSound { get; set; }
	[Export] public SoundCueProfile GuardSound { get; set; }
	[Export] public SoundCueProfile ParrySound { get; set; }
	[Export] public SoundCueProfile GuardBreakSound { get; set; }

	/// <summary>
	/// What a solid blow (<see cref="DamageContext.IsSolidStrike"/>) knocks out of the body: blood, goo, chips, sparks. Null
	/// for a body with nothing to spill, such as a ghost.
	/// </summary>
	[Export] public PackedScene DamageParticles { get; set; }
	/// <summary>Optional <see cref="FloorSplat"/> the drops leave behind the body; for wet materials.</summary>
	[Export] public PackedScene FloorSplat { get; set; }
	/// <summary>Optional sparks for the share of a blow that worn armor stops, while the rest draws <see cref="DamageParticles"/>.</summary>
	[Export] public PackedScene ArmorParticles { get; set; }
	[Export] public PackedScene GuardParticles { get; set; }
	[Export] public PackedScene ParryParticles { get; set; }
	/// <summary>Optional flash along the path of a blade that cuts the body.</summary>
	[Export] public PackedScene CutEffect { get; set; }
	[Export] public PackedScene HitFlashEffect { get; set; }
	[Export] public PackedScene GuardFlashEffect { get; set; }
	[Export] public PackedScene ParryFlashEffect { get; set; }
}