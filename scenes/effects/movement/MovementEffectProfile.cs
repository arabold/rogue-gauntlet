using Godot;

/// <summary>Actor-size and cadence settings for movement dust and the smear behind dodges and rushes.</summary>
[GlobalClass]
public partial class MovementEffectProfile : Resource
{
	[Export(PropertyHint.Range, "0.1,3,0.05")] public float SizeScale { get; set; } = 1f;
	[Export(PropertyHint.Range, "0,20,0.1")] public float RunEnterSpeed { get; set; } = 4f;
	[Export(PropertyHint.Range, "0,20,0.1")] public float RunExitSpeed { get; set; } = 3.5f;
	[Export(PropertyHint.Range, "0.1,5,0.05")] public float StepDistance { get; set; } = 1.2f;
	[Export(PropertyHint.Range, "0,20,0.1")] public float StopMinimumSpeed { get; set; } = 3.5f;
	[Export(PropertyHint.Range, "0,1,0.01")] public float StopCooldown { get; set; } = 0.15f;
	/// <summary>A puff's diameter in metres, already sized for the actor (not scaled by <see cref="SizeScale"/>); the dust material varies and grows it.</summary>
	[Export(PropertyHint.Range, "0.05,2,0.05")] public float PuffDiameter { get; set; } = 0.3f;
	[Export(PropertyHint.Range, "0.05,2,0.05")] public float DustLifetime { get; set; } = 0.4f;
	/// <summary>The puffs' color as picked; their alpha also fades out over each puff's life.</summary>
	[Export] public Color DustColor { get; set; } = new(0.8f, 0.76f, 0.68f, 0.7f);
	[Export(PropertyHint.Range, "0,16,1")] public int RunPuffCount { get; set; } = 2;
	[Export(PropertyHint.Range, "0,24,1")] public int StopPuffCount { get; set; } = 5;
	[Export(PropertyHint.Range, "0,24,1")] public int DashPuffCount { get; set; } = 7;
	[Export(PropertyHint.Range, "1,128,1")] public int ParticleCapacity { get; set; } = 64;
	/// <summary>How tall the smear stands at a <see cref="SizeScale"/> of 1: about the body's height.</summary>
	[Export(PropertyHint.Range, "0.1,4,0.05")] public float StreakWidth { get; set; } = 1.5f;
	/// <summary>How high the smear's middle rides above the actor's feet at a <see cref="SizeScale"/> of 1.</summary>
	[Export(PropertyHint.Range, "0,4,0.05")] public float StreakHeight { get; set; } = 0.9f;
	/// <summary>How much of the recent path the smear shows, in seconds; it retires that long after the actor stops.</summary>
	[Export(PropertyHint.Range, "0.05,1,0.01")] public float StreakLifetime { get; set; } = 0.12f;
}
