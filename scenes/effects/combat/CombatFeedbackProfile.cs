using Godot;

/// <summary>
/// Immutable source-side presentation values captured when an attack is prepared; the flash color comes from the theme
/// (<see cref="GamePalette.HitFlash"/>), not the profile.
/// </summary>
[Tool, GlobalClass]
public partial class CombatFeedbackProfile : Resource
{
	[Export(PropertyHint.Range, "0,3,0.01")] public float Strength { get; set; } = 1;
	[Export(PropertyHint.Range, "0,1,0.01")] public float FlashAmount { get; set; } = 0.55f;
	[Export(PropertyHint.Range, "0.01,1,0.01")] public float FlashDuration { get; set; } = 0.12f;
	[Export(PropertyHint.Range, "0,2,0.01")] public float CameraImpulse { get; set; } = 0.16f;
	[Export(PropertyHint.Range, "0,0.3,0.005")] public float RecoilDistance { get; set; } = 0.26f;
	/// <summary>Seconds a recoiling body takes to come back to where it stands.</summary>
	[Export(PropertyHint.Range, "0.01,1,0.01")] public float RecoilDuration { get; set; } = 0.26f;
	/// <summary>Seconds the struck body freezes and shudders on contact before it recoils, matching the attacker's hit stop.</summary>
	[Export(PropertyHint.Range, "0,0.25,0.01")] public float HoldDuration { get; set; } = 0.06f;
	/// <summary>How far a blow of ordinary weight throws the body it kills.</summary>
	[Export(PropertyHint.Range, "0,2,0.01")] public float DeathThrow { get; set; } = 0.55f;
	/// <summary>How far the camera jumps along the blow before it swings back.</summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float CameraKick { get; set; } = 0.14f;
	[Export(PropertyHint.Range, "0,0.5,0.01")] public float LungeDistance { get; set; } = 0.2f;
	[Export(PropertyHint.Range, "0.01,0.5,0.01")] public float MotionDuration { get; set; } = 0.1f;
	[Export(PropertyHint.Range, "0,2,0.01")] public float BlockedScale { get; set; } = 0.45f;
	/// <summary>A blow a magic ward swallows whole.</summary>
	[Export(PropertyHint.Range, "0,2,0.01")] public float AbsorbedScale { get; set; } = 0.4f;
	[Export(PropertyHint.Range, "0,2,0.01")] public float ParriedScale { get; set; } = 0.65f;
	[Export(PropertyHint.Range, "0,2,0.01")] public float GuardBrokenScale { get; set; } = 1.25f;
	[Export(PropertyHint.Range, "0,2,0.01")] public float EmphasisScale { get; set; } = 1.2f;

	public bool IsValid => float.IsFinite(Strength) && Strength >= 0 && float.IsFinite(FlashAmount) && FlashAmount >= 0
		&& float.IsFinite(FlashDuration) && FlashDuration > 0 && float.IsFinite(CameraImpulse) && CameraImpulse >= 0
		&& float.IsFinite(RecoilDistance) && RecoilDistance >= 0 && float.IsFinite(LungeDistance) && LungeDistance >= 0
		&& float.IsFinite(RecoilDuration) && RecoilDuration > 0 && float.IsFinite(HoldDuration) && HoldDuration >= 0
		&& float.IsFinite(DeathThrow) && DeathThrow >= 0 && float.IsFinite(CameraKick) && CameraKick >= 0
		&& float.IsFinite(AbsorbedScale) && AbsorbedScale >= 0
		&& float.IsFinite(MotionDuration) && MotionDuration > 0 && float.IsFinite(BlockedScale) && BlockedScale >= 0
		&& float.IsFinite(ParriedScale) && ParriedScale >= 0 && float.IsFinite(GuardBrokenScale) && GuardBrokenScale >= 0
		&& float.IsFinite(EmphasisScale) && EmphasisScale >= 0;

	public CombatFeedbackSettings Capture() => IsValid
		? new(true, Strength, FlashAmount, FlashDuration, CameraImpulse, RecoilDistance, RecoilDuration, HoldDuration, DeathThrow, CameraKick, LungeDistance,
			MotionDuration, BlockedScale, AbsorbedScale, ParriedScale, GuardBrokenScale, EmphasisScale)
		: default;
}

/// <summary>Value snapshot; runtime consumers never read mutable shared profile resources.</summary>
public readonly record struct CombatFeedbackSettings(bool Enabled, float Strength, float FlashAmount,
	float FlashDuration, float CameraImpulse, float RecoilDistance, float RecoilDuration, float HoldDuration,
	float DeathThrow, float CameraKick, float LungeDistance,
	float MotionDuration, float BlockedScale, float AbsorbedScale, float ParriedScale, float GuardBrokenScale, float EmphasisScale)
{
	public float ScaleFor(DamageOutcome outcome, DamageEmphasis emphasis)
	{
		float scale = outcome switch
		{
			DamageOutcome.Damaged => 1,
			DamageOutcome.Blocked => BlockedScale,
			DamageOutcome.Absorbed => AbsorbedScale,
			DamageOutcome.Parried => ParriedScale,
			DamageOutcome.GuardBroken => GuardBrokenScale,
			_ => 0
		};
		return scale * (emphasis == DamageEmphasis.None ? 1 : EmphasisScale);
	}
}