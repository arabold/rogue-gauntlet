using System.Collections.Generic;
using Godot;

/// <summary>
/// What one application of an effect carries besides the entry: its <paramref name="Dose"/> (0 keeps the entry's own
/// amount; a spell sets it by level), the <paramref name="Hit"/> that set it before armor (a burn deals its share of it),
/// who set it (<paramref name="Origin"/>, <paramref name="Faction"/>), whom its ticks strike as, and the gameplay stream its
/// chance rolls on (<paramref name="Random"/>; without one the target's own stream rolls).
/// </summary>
public readonly record struct EffectContext(float Dose = 0, float Hit = 0, Node Origin = null,
	DamageSourceFlags Faction = DamageSourceFlags.None, RandomNumberGenerator Random = null);

/// <summary>
/// One entry of the game's one effect list: anything that acts on an actor, from a hit, a spell, a trap, a potion, food
/// or a scroll, does it through one of these, each with an amount and a <see cref="Chance"/>. The instant ones act once
/// (<see cref="HealthEffect"/>, <see cref="PushEffect"/>, <see cref="StaggerEffect"/>, <see cref="CureEffect"/>); a
/// <see cref="LastingEffect"/> starts an activation on the target's <see cref="BuffController"/>. Entries are authored
/// inline where they are used; only their looks (<see cref="StatusCondition"/>) are shared files.
/// </summary>
[Tool]
[GlobalClass]
public abstract partial class Effect : Resource
{
	/// <summary>The chance it applies, rolled on the gameplay stream so a seed replays; most entries always apply.</summary>
	[Export(PropertyHint.Range, "0.01,1,0.01")] public float Chance { get; set; } = 1;

	/// <summary>The entry's own amount: points, metres, poise or seconds, whichever it scales by; 0 for none. A dose replaces it.</summary>
	public virtual float Dose => 0;

	/// <summary>
	/// Push and stagger ride the hit reaction: a contact carrying them fills its push and poise when it is built
	/// (<see cref="Carry"/>), so the hurtbox never applies them after damage.
	/// </summary>
	public virtual bool RidesHit => false;

	/// <summary>Authoring rules every deliverer checks: a chance in (0, 1] and the effect's own.</summary>
	public virtual bool IsValid => float.IsFinite(Chance) && Chance is > 0 and <= 1;

	/// <summary>The amount it acts with at <paramref name="dose"/>: the dose, else the entry's own (<see cref="Dose"/>).</summary>
	public float AmountAt(float dose) => dose != 0 ? dose : Dose;

	/// <summary>Whether the chance passes on <paramref name="random"/>; an entry with a chance needs a stream to pass.</summary>
	private bool Rolls(RandomNumberGenerator random) => Chance >= 1 || random != null && random.Randf() < Chance;

	/// <summary>Rolls the chance, on the context's stream or the target's own, and applies the entry to <paramref name="target"/>.</summary>
	public bool TryApply(IBuffTarget target, in EffectContext context) =>
		target != null && !RidesHit && Rolls(context.Random ?? target.Buffs?.Random) && Apply(target, in context);

	/// <summary>
	/// Acts on <paramref name="target"/> once the chance passed; false when it changed nothing. The entries that ride the hit
	/// act in <see cref="Carry"/> instead and never get here.
	/// </summary>
	protected virtual bool Apply(IBuffTarget target, in EffectContext context) => false;

	/// <summary>A contact built with this entry at <paramref name="dose"/>; only the effects that ride the hit change it.</summary>
	public virtual DamageContext Carry(in DamageContext contact, float dose) => contact;

	/// <summary>Whether applying to <paramref name="target"/> would change anything; AI casters and potions skip useless uses.</summary>
	public virtual bool IsUsefulOn(IBuffTarget target) => true;

	/// <summary>
	/// The tooltip line at <paramref name="dose"/> (0 keeps the entry's own), for a contact of <paramref name="hit"/> (none for
	/// a potion or a ward's reflection) landing <paramref name="hits"/> times on one target: "Chills for 2 s".
	/// </summary>
	public abstract string Describe(float dose = 0, AttackStats hit = default, int hits = 1);

	/// <summary>Every entry valid; an empty list is.</summary>
	public static bool AreValid(Effect[] effects)
	{
		foreach (var effect in effects ?? [])
			if (effect?.IsValid != true) return false;
		return true;
	}

	/// <summary>Applies each entry to <paramref name="target"/>, each rolling its own chance; true when any applied.</summary>
	public static bool ApplyAll(Effect[] effects, IBuffTarget target, in EffectContext context)
	{
		bool applied = false;
		foreach (var effect in effects ?? []) applied |= effect?.TryApply(target, in context) == true;
		return applied;
	}

	/// <summary>Whether any entry would change something on <paramref name="target"/>.</summary>
	public static bool AnyUseful(Effect[] effects, IBuffTarget target)
	{
		foreach (var effect in effects ?? [])
			if (effect != null && !effect.RidesHit && effect.IsUsefulOn(target)) return true;
		return false;
	}

	/// <summary>
	/// <paramref name="contact"/> carrying <paramref name="effects"/> at <paramref name="dose"/>: the push and stagger among
	/// them roll on <paramref name="random"/> and fill the contact now, the rest ride it to the hurtbox, which applies them
	/// once its damage lands.
	/// </summary>
	public static DamageContext CarryAll(Effect[] effects, in DamageContext contact, float dose = 0, RandomNumberGenerator random = null)
	{
		if (effects == null || effects.Length == 0) return contact;
		var carried = contact with { Effects = effects, EffectDose = dose };
		foreach (var effect in effects)
			if (effect is { RidesHit: true } && effect.Rolls(random)) carried = effect.Carry(carried, dose);
		return carried;
	}

	/// <summary>Every entry's tooltip line, as <see cref="Describe"/>.</summary>
	public static IEnumerable<string> DescribeAll(Effect[] effects, float dose = 0, AttackStats hit = default, int hits = 1)
	{
		foreach (var effect in effects ?? [])
			if (effect != null && effect.Describe(dose, hit, hits) is { Length: > 0 } line)
				yield return effect.Chance < 1 ? $"{line} ({effect.Chance:P0} chance)" : line;
	}
}
