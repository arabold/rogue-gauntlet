using Godot;

/// <summary>
/// Immutable playback values captured when an attack is accepted; see <see cref="AttackAnimationBinding"/>.
/// <paramref name="KeyStep"/> is the release clip's key spacing in seconds.
/// </summary>
public sealed record AttackPlayback(StringName Style, StringName Clip, double ClipLength, float ContactStart, float ContactEnd,
	StringName WindUpClip = null, double WindUpClipLength = 0, float RefireStart = 0, double KeyStep = 1 / 30.0)
{
	/// <summary>Optional floor impact at the instant the animated hands or feet meet the floor.</summary>
	public GroundImpact Ground { get; init; }
	public float GroundContact { get; init; }
	public float GroundOffset { get; init; }
	public float GroundRadius { get; init; }

	/// <summary>The clip shown at <paramref name="progress"/> of the execution and its time: the wind-up clip, when there is one, until contact.</summary>
	public (StringName Clip, double Seconds) ClipTime(double progress)
	{
		progress = System.Math.Clamp(progress, 0, 1);
		if (WindUpClipLength <= 0) return (Clip, progress * ClipLength);
		return progress < ContactStart
			? (WindUpClip, progress / ContactStart * WindUpClipLength)
			: (Clip, (progress - ContactStart) / System.Math.Max(.0001, 1 - ContactStart) * ClipLength);
	}

	/// <summary>How many key spacings of the release clip lie between two progresses of its execution.</summary>
	public double KeysBetween(double from, double to) => System.Math.Abs(ClipTime(to).Seconds - ClipTime(from).Seconds) / KeyStep;
}

/// <summary>
/// A spell an attack casts once at its contact time, instead of melee contact or projectiles; the
/// <paramref name="Caster"/> that prepared it releases it (<see cref="SpellCaster.Release"/>). <paramref name="Revalidate"/>
/// lets the source re-check its target at release (still alive, in range, visible, worth it); null casts whenever the
/// spell itself allows.
/// </summary>
public sealed record SpellRelease(SpellCaster Caster, SpellDefinition Definition, ICombatSpell Spell, SpellCastContext Context,
	System.Func<SpellCastContext, bool> Revalidate = null);

/// <summary>
/// One actor-owned execution snapshot; never writes timing back into authored Resources. A player combo step
/// records its index and damage scale; other attacks keep -1 and 1. A spell cast carries its <see cref="SpellRelease"/>.
/// <paramref name="MeansId"/> and <paramref name="MeansInstanceId"/> name the weapon or class move behind it for its
/// <see cref="DamageCredit"/>; a monster's blow has neither.
/// </summary>
public sealed record PreparedAttack(AttackDefinition Definition, AttackPlayback Playback, double Duration,
	int ComboStep = -1, float DamageScale = 1, SpellRelease Spell = null, CombatFeedbackSettings? Feedback = null,
	Effect[] Effects = null, string MeansId = "", string MeansInstanceId = "");