using System.Collections.Generic;
using Godot;

/// <summary>
/// What one application of an effect carries besides the entry: the spell <paramref name="Level"/> that set it (0 for none,
/// which keeps each entry's own amount; see <see cref="Effect.AmountByLevel"/>), who set it (<paramref name="Origin"/>, <paramref name="Faction"/>), whom its
/// ticks strike as, the gameplay stream its chance rolls on (<paramref name="Random"/>; without one the target's own
/// stream rolls), the <paramref name="Dose"/> the target's resistance lets through (<see cref="ResistanceRules.Share"/>),
/// which scales a lasting effect's seconds and a health entry's points; none (as in <c>default</c>) is the full dose, and
/// <paramref name="PowerScale"/> from crystal rarity for opt-in <see cref="Effect.ScalesWithPower"/> entries, and
/// <paramref name="Dealt"/> post-mitigation contact damage for <see cref="HealthEffect.HealsAttacker"/>.
/// <paramref name="Credit"/> names what set it and every loss of health it causes.
/// </summary>
public readonly record struct EffectContext(int Level = 0, Node Origin = null,
	DamageSourceFlags Faction = DamageSourceFlags.None, RandomNumberGenerator Random = null, float? Dose = null,
	float PowerScale = 1f, float Dealt = 0, DamageCredit Credit = default)
{
	/// <summary><paramref name="amount"/> through the <see cref="Dose"/>.</summary>
	public float Dosed(float amount) => amount * (Dose ?? 1);
}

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

	/// <summary>The entry's own amount: points, metres, poise or seconds, whichever it scales by; 0 for none.</summary>
	public virtual float Amount => 0;

	/// <summary>
	/// The entry's amount at each spell level, from level 1; a level past the last keeps the last. Empty keeps
	/// <see cref="Amount"/> at every level, as on entries no spell sets (a blow's, a potion's, a trap's).
	/// </summary>
	[Export] public float[] AmountByLevel { get; set; } = [];

	/// <summary>Whether crystal rarity (<see cref="SpellCrystal.SpellPowerScale"/>) scales this entry's primary strength.</summary>
	[Export] public bool ScalesWithPower { get; set; }

	/// <summary>
	/// Push and stagger ride the hit reaction: a contact carrying them fills its push and poise when it is built
	/// (<see cref="Carry"/>), so the hurtbox never applies them after damage.
	/// </summary>
	public virtual bool RidesHit => false;

	/// <summary>Authoring rules every deliverer checks: a chance in (0, 1], a valid amount at every level, and the effect's own.</summary>
	public virtual bool IsValid
	{
		get
		{
			if (!float.IsFinite(Chance) || Chance is <= 0 or > 1 || !IsValidAmount(Amount)) return false;
			foreach (float amount in AmountByLevel ?? [])
				if (!IsValidAmount(amount)) return false;
			return true;
		}
	}

	/// <summary>Whether the entry can act with <paramref name="amount"/>; any finite amount by default.</summary>
	protected virtual bool IsValidAmount(float amount) => float.IsFinite(amount);

	/// <summary>
	/// The element whose resistance doses this entry when a contact of <paramref name="contact"/> delivers it: the
	/// contact's, unless the entry strikes with its own (a burn, a poison), which then decides.
	/// </summary>
	public virtual DamageElement DoseElement(DamageElement contact) => contact;

	/// <summary>Crystal rarity multiplier applied to this effect when <see cref="ScalesWithPower"/> is enabled.</summary>
	protected float PowerFactor(float powerScale) => ScalesWithPower && powerScale > 0f ? powerScale : 1f;

	/// <summary>The amount it acts with at spell <paramref name="level"/> (0 for none): its ladder's, else its own.</summary>
	public float AmountAt(int level) => SpellLevels.At(AmountByLevel, level, Amount);

	/// <summary>Its amount at spell <paramref name="level"/> scaled by crystal rarity when opted in.</summary>
	protected float ScaledAmountAt(int level, float powerScale = 1f) => AmountAt(level) * PowerFactor(powerScale);

	/// <summary>The amount one application acts with: its level's, scaled by crystal rarity and resistance dose.</summary>
	public float AmountFor(in EffectContext context) => context.Dosed(ScaledAmountAt(context.Level, context.PowerScale));

	/// <summary>The most levels any of <paramref name="effects"/> sets an amount for; 0 when none has a ladder.</summary>
	public static int LevelsOf(Effect[] effects)
	{
		int levels = 0;
		foreach (var effect in effects ?? []) levels = System.Math.Max(levels, effect?.AmountByLevel?.Length ?? 0);
		return levels;
	}

	/// <summary>Whether the chance passes on <paramref name="random"/>; an entry with a chance needs a stream to pass.</summary>
	internal bool Rolls(RandomNumberGenerator random) => Chance >= 1 || random != null && random.Randf() < Chance;

	/// <summary>Whether this entry applies at spell <paramref name="level"/>; non-laddered holds stay active and 0-step ladders gate off.</summary>
	public bool ActsAt(int level) => AmountByLevel is not { Length: > 0 } || !Mathf.IsZeroApprox(AmountAt(level));

	/// <summary>Rolls the chance, on the context's stream or the target's own, and applies the entry to <paramref name="target"/>.</summary>
	public bool TryApply(IBuffTarget target, in EffectContext context) =>
		target != null && !RidesHit && ActsAt(context.Level) && Rolls(context.Random ?? target.Buffs?.Random) && Apply(target, in context);

	/// <summary>
	/// Acts on <paramref name="target"/> once the chance passed; false when it changed nothing. The entries that ride the hit
	/// act in <see cref="Carry"/> (<see cref="ContactPayload.Carry"/>) instead and never get here.
	/// </summary>
	protected virtual bool Apply(IBuffTarget target, in EffectContext context) => false;

	/// <summary>A contact built with this entry at spell <paramref name="level"/>; only the effects that ride the hit change it.</summary>
	public virtual DamageContext Carry(in DamageContext contact, int level, float powerScale = 1f) => contact;

	/// <summary>The entry as an attack with <paramref name="weapon"/> deals it; only one that takes a share of the weapon differs.</summary>
	public virtual Effect ForWeapon(Weapon weapon) => this;

	/// <summary>Every entry as an attack with <paramref name="weapon"/> deals it.</summary>
	public static Effect[] ForWeapon(Effect[] effects, Weapon weapon) =>
		System.Array.ConvertAll(effects ?? [], effect => effect?.ForWeapon(weapon));

	/// <summary>Whether applying to <paramref name="target"/> would change anything; AI casters and potions skip useless uses.</summary>
	public virtual bool IsUsefulOn(IBuffTarget target) => true;

	/// <summary>
	/// The tooltip line at spell <paramref name="level"/> (0 for none), for a contact landing <paramref name="hits"/> times on
	/// one target: "Chills for 2 s".
	/// </summary>
	public abstract string Describe(int level = 0, int hits = 1, float powerScale = 1f);

	/// <summary>The stat its line is about, for the picture beside it; a lasting effect's <see cref="LastingEffect.Look"/> comes first.</summary>
	protected virtual StatType? LineStat => null;

	/// <summary>Every entry valid; an empty list is.</summary>
	public static bool AreValid(Effect[] effects)
	{
		foreach (var effect in effects ?? [])
			if (effect?.IsValid != true) return false;
		return true;
	}

	/// <summary>
	/// Applies each entry to <paramref name="target"/>, each rolling its own chance and dosed by the target's resistance to its
	/// own element, as poison is (<see cref="ApplyDosed"/>); true when any applied.
	/// </summary>
	public static bool ApplyAll(Effect[] effects, IBuffTarget target, in EffectContext context)
	{
		if (target?.HurtBox is { } hurtBox) return ApplyDosed(target, hurtBox, in context, effects, DamageElement.None) != 0;
		bool applied = false;
		foreach (var effect in effects ?? []) applied |= effect?.TryApply(target, in context) == true;
		return applied;
	}

	/// <summary>
	/// Applies contact <paramref name="effects"/> to <paramref name="target"/> dosed by <paramref name="hurtBox"/>'s
	/// element resistance, rolling each chance and logging to <see cref="CombatTrace"/>. Shared by hurtboxes and
	/// status-only standing ground. Returns a bit for each entry that applied, by its place in the list.
	/// </summary>
	public static ulong ApplyDosed(IBuffTarget target, HurtBoxComponent hurtBox, in EffectContext context,
		Effect[] effects, DamageElement contactElement, AttackIdentity executionId = default)
	{
		if (target == null || hurtBox == null || effects is not { Length: > 0 }) return 0;
		ulong appliedEntries = 0;
		for (int index = 0; index < effects.Length; index++)
		{
			var effect = effects[index];
			if (effect == null || effect.RidesHit) continue;
			float resist = ResistanceRules.Share(hurtBox.Resistance(effect.DoseElement(contactElement)));
			float powerFactor = effect.PowerFactor(context.PowerScale);
			bool applied = resist > 0 && powerFactor > 0 && effect.TryApply(target, context with { Dose = resist });
			if (applied) appliedEntries |= 1UL << index;
			if (CombatTrace.Enabled)
				CombatTrace.Write(hurtBox, "status.resolved", ("execution_source", executionId.SourceInstanceId),
					("execution", executionId.Sequence), ("effect", effect.GetType().Name),
					("look", (effect as LastingEffect)?.Look?.ResourceName), ("chance", effect.Chance), ("dose", resist),
					("applied", applied));
		}
		return appliedEntries;
	}

	/// <summary>Whether any entry would act at <paramref name="level"/> and change something on <paramref name="target"/>.</summary>
	public static bool AnyUseful(Effect[] effects, IBuffTarget target, int level = 0)
	{
		foreach (var effect in effects ?? [])
			if (effect != null && !effect.RidesHit && effect.ActsAt(level) && effect.IsUsefulOn(target)) return true;
		return false;
	}

	/// <summary>Every entry's tooltip line, as <see cref="Describe"/>.</summary>
	public static IEnumerable<DescriptionLine> DescribeAll(Effect[] effects, int level = 0, int hits = 1, float powerScale = 1f)
	{
		foreach (var effect in effects ?? [])
			if (effect != null && effect.ActsAt(level) && effect.Describe(level, hits, powerScale) is { Length: > 0 } line)
				yield return new(effect.Chance < 1 ? $"{line} ({effect.Chance:P0} chance)" : line, effect.LineStat, (effect as LastingEffect)?.Look);
	}
}