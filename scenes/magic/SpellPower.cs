using Godot;

/// <summary>
/// What one cast is worth, captured when the cast is accepted: the spell level (the casting weapon's tier) and the
/// caster's weapon hit. Spell definitions author damage as scales of <see cref="Hit"/>, so the weapon's damage, quality,
/// affixes and crit raise the spell as they raise its missiles. Later stat or equipment changes never alter a released
/// spell.
/// </summary>
public readonly record struct SpellPower(int Level, AttackStats Hit, bool ApplyDamageScale = true)
{
	/// <summary>Damage for one contact: scales weapon hits by the spell's multiplier, while authored monster spell hits stand as-is.</summary>
	public AttackStats ResolveDamage(float scale) => ApplyDamageScale ? Hit.Scaled(scale) : Hit;
}

/// <summary>
/// One accepted spell's actor, intent, explicit target and already captured power, and the attack execution that
/// releases it, if any; the spell's contacts name that execution as their <see cref="DamageContext.Parent"/>.
/// </summary>
public readonly record struct SpellCastContext(Node3D Caster, Node3D Target, SpellTargetIntent Intent, SpellPower Power,
	AttackIdentity Parent = default);

/// <summary>Target relationship requested by the cast source; each effect still validates its own legal recipients.</summary>
public enum SpellTargetIntent { Hostile, Self, Ally }

/// <summary>The level cap every spell definition shares (a tier-5 weapon casts level 5) and its tooltip wording.</summary>
public static class SpellLevels
{
	public const int Max = 5;

	/// <summary>A damage range as tooltip text, "6–14 damage", or "9 damage" when both ends round alike.</summary>
	public static string Damage(AttackStats hit)
	{
		int min = Points(hit.MinDamage), max = Points(hit.MaxDamage);
		return min == max ? $"{min} damage" : $"{min}–{max} damage";
	}

	/// <summary>Whole points as damage numbers show them: never 0 for an amount that does damage.</summary>
	public static int Points(float amount) => Mathf.Max(1, Mathf.RoundToInt(amount));

	/// <summary>The tooltip line of a mark: <see cref="ActorState.Vulnerable"/> for <paramref name="seconds"/>.</summary>
	public static string Marks(float seconds, string verb = "Marks") =>
		$"{verb} for {seconds:0.#} s: every hit lands {StateEffect.VulnerableDamageScale - 1:P0} harder";

	/// <summary>The tooltip line of a contact that staggers (<see cref="StaggerEffect"/>).</summary>
	public static string Staggers(float poise) => $"Staggers: wears {Points(poise)} poise a hit";

	/// <summary>The tooltip line of a contact that pushes, or pulls for a negative distance (<see cref="PushEffect"/>).</summary>
	public static string Pushes(float metres) => metres < 0 ? $"Pulls in {-metres:0.#} m" : $"Pushes back {metres:0.#} m";

	/// <summary>Is <paramref name="seconds"/> a valid exposure: none (0) or a finite positive duration.</summary>
	public static bool IsValidExposure(float seconds) => float.IsFinite(seconds) && seconds >= 0;

	/// <summary>The entries' dose at <paramref name="level"/>; 0, each entry's own amount, when no doses are authored.</summary>
	public static float DoseAt(float[] dosesByLevel, int level) => dosesByLevel is { Length: > 0 } ? dosesByLevel[level - 1] : 0;

	/// <summary>Checks the dose at level index <paramref name="index"/> when doses are authored: a finite one.</summary>
	public static bool IsValidDose(float[] dosesByLevel, int index) =>
		dosesByLevel is not { Length: > 0 } || index < dosesByLevel.Length && float.IsFinite(dosesByLevel[index]);

	/// <summary>Waves released per cast at <paramref name="level"/>; empty defaults to a single wave.</summary>
	public static int WavesAt(int[] wavesByLevel, int level) => wavesByLevel is { Length: > 0 } ? wavesByLevel[level - 1] : 1;

	/// <summary>Checks per-level wave configuration for index <paramref name="index"/> when wave scaling is authored.</summary>
	public static bool IsValidWaves(int[] wavesByLevel, float waveInterval, int index) =>
		wavesByLevel is not { Length: > 0 } || index < wavesByLevel.Length && wavesByLevel[index] >= 1 && float.IsFinite(waveInterval) && waveInterval > 0;
}
