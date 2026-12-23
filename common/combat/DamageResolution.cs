/// <summary>
/// Observable contact resolution, distinct from whether the attack geometrically connected. <see cref="Affected"/> is a
/// harmless contact (a spider's web) that landed its effects.
/// </summary>
public enum DamageOutcome { Damaged, Absorbed, Invulnerable, Filtered, Dodged, Parried, Blocked, GuardBroken, Affected }
/// <summary><paramref name="HitStopScale"/> lets the defender's vulnerability emphasize rear and sneak hits in the attacker's hit-stop.</summary>
public readonly record struct DamageResolution(DamageOutcome Outcome, float Amount, float HitStopScale = 1);

/// <summary>
/// What made a damaging contact land harder or softer, for presentation such as floating damage numbers: the Vulnerable
/// bonus (<see cref="Vulnerable"/>: a hit from behind, on an unaware defender, or on one Vulnerable by its own state), or
/// an element the defender is weak to (<see cref="Weak"/>) or resists (<see cref="Resisted"/>; <see cref="ResistanceRules"/>).
/// </summary>
[System.Flags]
public enum DamageEmphasis { None = 0, Critical = 1, Vulnerable = 2, Weak = 4, Resisted = 8 }

/// <summary>
/// How an unprotected damaging contact affected its defender. A flinch keeps the current action; an
/// interruption cancels it (actors without poise); a stagger is a poise break owned by the action gate.
/// </summary>
public enum HitReaction { Flinch, Interrupted, Staggered }