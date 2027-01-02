using Godot;
using System.Text.Json.Serialization;

/// <summary>
/// An effect that lasts: applying it starts an activation (<see cref="ActiveBuff"/>) on the target's
/// <see cref="BuffController"/>, which keeps its clock, its refresh and its save. It belongs to its target, so it
/// outlives the hit or spell that set it. Its <see cref="Look"/> is what the player sees and reads (visual, color, log
/// lines): a target holds one activation per look, and overlapping entries never stack: the strongest acts for its
/// own seconds, then a weaker one that outlasts it for the rest. One without a look, a stat potion, stacks.
/// </summary>
[Tool]
[GlobalClass]
public abstract partial class LastingEffect : Effect
{
	/// <summary>Seconds it lasts on its target; 0 lasts while its source holds it (equipment, a pool, a debug toggle).</summary>
	[Export(PropertyHint.Range, "0,120,0.1,or_greater,suffix:s")] public float Seconds { get; set; } = 1;
	/// <summary>The look it shows; the shared file is its identity, compared by reference. None stacks with itself.</summary>
	[Export] public StatusCondition Look { get; set; }
	/// <summary>What logs and traces call an effect without a look ("Haste"); one with a look goes by the look's name.</summary>
	[Export] public string Name { get; set; } = "";
	/// <summary>
	/// What the hero's log says as it starts on the hero, in place of its look's start line: venom's own sickness over
	/// the poisoned look's, a scroll's rush where it has no look. Empty keeps the look's, if any.
	/// </summary>
	[Export] public string StartMessage { get; set; } = "";
	/// <summary>What the log says as it ends on the hero, in place of its look's end line. Empty keeps the look's, if any.</summary>
	[Export] public string EndMessage { get; set; } = "";

	/// <summary>
	/// The most seconds the bearer's kills may add to one activation at each spell level, one second a kill
	/// (<see cref="ActiveBuff.ExtendOnKill"/>); empty or 0 for none.
	/// </summary>
	[Export] public float[] KillSecondsByLevel { get; set; } = [];

	public override float Amount => Seconds;
	protected override bool IsValidAmount(float amount) => float.IsFinite(amount) && amount >= 0;

	/// <summary>Its look's name, else its own.</summary>
	public string DisplayName => Look?.ResourceName is { Length: > 0 } look ? look : Name;

	/// <summary>The hero log's line as it starts: its own, else its look's.</summary>
	public string StartLine => StartMessage is { Length: > 0 } ? StartMessage : Look?.StartMessage ?? "";

	/// <summary>The hero log's line as it ends: its own, else its look's.</summary>
	public string EndLine => EndMessage is { Length: > 0 } ? EndMessage : Look?.EndMessage ?? "";

	/// <summary>Ticks a second for an effect that acts on a clock (<see cref="OnTick"/>); 0 for none.</summary>
	public virtual float TicksPerSecond => 0;

	protected override bool Apply(IBuffTarget target, in EffectContext context) =>
		target.Buffs?.ApplyBuff(this, in context) is BuffApplication.Applied or BuffApplication.Refreshed;

	/// <summary>Rejects targets without what the effect acts on.</summary>
	public virtual bool CanApplyTo(IBuffTarget target) => target?.Health?.IsDead != true;

	/// <summary>Useful unless the target already carries it, or its look.</summary>
	public override bool IsUsefulOn(IBuffTarget target) => target?.Buffs?.HasEquivalent(this) == false;

	/// <summary>How hard an activation set at spell <paramref name="level"/> acts, so the strongest of one look's entries acts first; of equals, the longest.</summary>
	public virtual float Strength(int level) => 0;

	/// <summary>
	/// Starts the effect for one <paramref name="activation"/>. An entry can be active several times at once (a stat
	/// potion), so register reversible effects under the activation, never under the entry itself.
	/// </summary>
	public virtual void OnApply(ActiveBuff activation) { }

	/// <summary>
	/// What a save keeps of <paramref name="activation"/>'s kind, as set at spell <paramref name="level"/>: the settings the kind adds to what every activation shares (seconds, look, name,
	/// end line, clock and source), as a plain record that rebuilds it. None for a kind that cannot be saved.
	/// </summary>
	public virtual LastingEffectSaveData CaptureSaveData(ActiveBuff activation, int level) => null;

	/// <summary>Reverses exactly what <see cref="OnApply"/> registered for <paramref name="activation"/>.</summary>
	public virtual void OnRemove(ActiveBuff activation) { }

	/// <summary>One tick of <paramref name="activation"/>, which carries the target and what the application set.</summary>
	public virtual void OnTick(ActiveBuff activation) { }

	/// <summary>The tooltip's verb: the look's ("Chills"), else the kind's own.</summary>
	protected string Verb(string fallback) => Look?.Verb is { Length: > 0 } verb ? verb : fallback;

	/// <summary>"Chills for 2 s": the verb, the look's if it has one, and the seconds at spell <paramref name="level"/>.</summary>
	protected string ForSeconds(string verb, int level, float powerScale = 1f) =>
		$"{Verb(verb)} for {ScaledAmountAt(level, powerScale):0.#} s";

	public override string Describe(int level = 0, int hits = 1, float powerScale = 1f) =>
		ForSeconds(DisplayName, level, powerScale);
}

/// <summary>
/// A lasting effect's kind in a save, with the settings that kind adds (<see cref="LastingEffect.CaptureSaveData"/>), so
/// the save codec handles only what every activation shares and never names a kind. Each kind keeps its record beside
/// its rules and registers it here under its kind id.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "Kind")]
[JsonDerivedType(typeof(HealthOverTime.SaveData), "health_over_time")]
[JsonDerivedType(typeof(StatChange.SaveData), "stat_change")]
[JsonDerivedType(typeof(StateEffect.SaveData), "state")]
[JsonDerivedType(typeof(WardEffect.SaveData), "ward")]
[JsonDerivedType(typeof(LookOnlyEffect.SaveData), "look")]
public abstract record LastingEffectSaveData
{
	/// <summary>A new effect of this kind with these settings; the codec then sets the shared ones and validates it.</summary>
	public abstract LastingEffect CreateEffect();
}
