using Godot;

/// <summary>
/// One immutable observation of a completed damage-resolution path. <paramref name="Damage"/> is what the blow was worth,
/// overkill included; <paramref name="HealthLost"/> is what it really took from the target.
/// </summary>
public readonly record struct CombatContactFeedback(DamageContext Context, HurtBoxComponent Target,
	DamageOutcome Outcome, float Damage, float HealthLost, DamageEmphasis Emphasis, HitReaction? Reaction,
	bool ReactionSuppressed, bool Lethal, Vector3 Position, Vector3 IncomingDirection,
	CombatFeedbackSettings Settings)
{
	/// <summary>Status ticks and lingering fields keep their local feedback without shaking the camera.</summary>
	public float CameraImpulse => Context.IsLingering || Context.DeliveryKind == DamageDeliveryKind.Status
		? 0 : Settings.CameraImpulse;
}

public delegate void CombatContactFeedbackHandler(in CombatContactFeedback feedback);
