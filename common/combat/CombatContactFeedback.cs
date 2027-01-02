using Godot;

/// <summary>
/// One immutable observation of a completed damage-resolution path. <paramref name="Damage"/> is what the blow was worth,
/// overkill included; <paramref name="HealthLost"/> is what it really took from the target. <paramref name="ArmorShare"/> is the
/// fraction of it armor stopped, and <paramref name="Position"/> the point on the target's side where it landed.
/// <paramref name="AppliedEffects"/> has a bit set for each of the contact's entries that took hold (<see cref="Applied"/>).
/// </summary>
public readonly record struct CombatContactFeedback(DamageContext Context, HurtBoxComponent Target,
	DamageOutcome Outcome, float Damage, float HealthLost, DamageEmphasis Emphasis, HitReaction? Reaction,
	bool ReactionSuppressed, bool Lethal, float ArmorShare, Vector3 Position, Vector3 IncomingDirection,
	CombatFeedbackSettings Settings, ulong AppliedEffects = 0)
{
	/// <summary>Whether <paramref name="effect"/> rode this contact and took hold of the target.</summary>
	public bool Applied(Effect effect)
	{
		int index = System.Array.IndexOf(Context.Payload.Effects ?? [], effect);
		return index >= 0 && (AppliedEffects & 1UL << index) != 0;
	}

	private const float LightestWeight = .75f, HeaviestWeight = 1.7f, KillingWeight = 1.5f;
	/// <summary>The share of the target's full health that makes a blow as heavy as it gets.</summary>
	private const float HeavyHealthShare = .35f;
	private const float LightestForce = .1f;
	/// <summary>The damage of a strong late-game blow, which throws everything a burst has.</summary>
	private const float FullForceDamage = 200;

	/// <summary>
	/// How hard the blow looks and feels, around 1: a graze on a boss is light, one that takes a third of the target's
	/// health or kills it is heavy. Scales the shake, recoil and particles.
	/// </summary>
	public float Weight
	{
		get
		{
			if (Outcome != DamageOutcome.Damaged || Context.IsTick) return 1;
			float health = Target?.HealthComponent?.MaxHealth ?? 0;
			if (!(health > 0)) return 1;
			float weight = Mathf.Lerp(LightestWeight, HeaviestWeight, Mathf.Sqrt(Mathf.Clamp(Damage / health / HeavyHealthShare, 0, 1)));
			return Lethal ? Mathf.Max(weight, KillingWeight) : weight;
		}
	}

	/// <summary>
	/// How much a blow of <paramref name="damage"/> throws out, up to 1, whatever it strikes: a first wand's missile kills a rat
	/// in a small burst, a late spell in a full one. Scales, on top of <see cref="Weight"/>, what
	/// bursts from the body and the splat it leaves, never the shake, the recoil or the cut's flash.
	/// </summary>
	public static float Force(float damage) => Mathf.Lerp(LightestForce, 1, Mathf.Sqrt(Mathf.Clamp(damage / FullForceDamage, 0, 1)));

	/// <summary>Status ticks and lingering fields keep their local feedback without shaking the camera.</summary>
	public float CameraImpulse => Context.IsTick ? 0 : Settings.CameraImpulse * Weight;
}

public delegate void CombatContactFeedbackHandler(in CombatContactFeedback feedback);
