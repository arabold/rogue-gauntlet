using Godot;

/// <summary>One immutable observation of a completed damage-resolution path.</summary>
public readonly record struct CombatContactFeedback(DamageContext Context, HurtBoxComponent Target,
	DamageOutcome Outcome, float Damage, DamageEmphasis Emphasis, HitReaction? Reaction,
	bool ReactionSuppressed, bool Lethal, Vector3 Position, Vector3 IncomingDirection,
	CombatFeedbackSettings Settings)
{
	/// <summary>Status ticks and lingering fields keep their local feedback without shaking the camera.</summary>
	public float CameraImpulse => Context.IsLingering || Context.DeliveryKind == DamageDeliveryKind.Status
		? 0 : Settings.CameraImpulse;
}

public delegate void CombatContactFeedbackHandler(in CombatContactFeedback feedback);
