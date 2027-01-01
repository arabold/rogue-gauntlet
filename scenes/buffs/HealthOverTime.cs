using Godot;

/// <summary>
/// Health each second: <see cref="Points"/> a tick, or a <see cref="HitShare"/> of the hit that set it a second (fire's
/// burn). A loss ticks as a hit of <see cref="Element"/> that sets nothing off: wards absorb it and Vulnerable raises
/// it, armor does not (<see cref="HealthEffect.Strike"/>). A gain heals. Burning, poison and regeneration are its looks.
/// </summary>
[Tool]
[GlobalClass]
public partial class HealthOverTime : LastingEffect
{
	/// <summary>Health each tick: gained (positive) or lost (negative).</summary>
	[Export] public float Points { get; set; }
	/// <summary>Share of the hit that set it, lost each second, on top of <see cref="Points"/>.</summary>
	[Export(PropertyHint.Range, "0,2,0.01")] public float HitShare { get; set; }
	/// <summary>The element a loss ticks with; None is physical (venom, poison).</summary>
	[Export] public DamageElement Element { get; set; }
	[Export(PropertyHint.Range, "0.1,10,0.1")] public float Ticks { get; set; } = 1;

	public override float TicksPerSecond => Ticks;

	/// <summary>Its own element doses it, so no resistance shortens poison and a fire resistance shortens any burn.</summary>
	public override DamageElement DoseElement(DamageElement contact) => Element;

	public override bool IsValid => base.IsValid && float.IsFinite(Points) && float.IsFinite(HitShare) && HitShare >= 0
		&& (Points != 0 || HitShare > 0) && float.IsFinite(Ticks) && Ticks > 0 && System.Enum.IsDefined(Element);

	/// <summary>Health lost each second by an activation lit by <paramref name="hit"/>; negative for a heal.</summary>
	public float LossPerSecond(float hit) => hit * HitShare - Points * Ticks;

	public override float Strength(float hit) => Mathf.Abs(LossPerSecond(hit));

	/// <summary>A loss always acts; a heal only helps a hurt target.</summary>
	public override bool IsUsefulOn(IBuffTarget target) => base.IsUsefulOn(target)
		&& (LossPerSecond(0) > 0 || target?.Health is { Fraction: < 1 });

	public override LastingEffectSaveData CaptureSaveData(ActiveBuff activation) => new SaveData(Points, HitShare, Element, Ticks);

	/// <summary>A save's health over time: health a tick, share of the hit a second, element and ticks a second.</summary>
	public sealed record SaveData(float Points, float HitShare, DamageElement Element, float Ticks) : LastingEffectSaveData
	{
		public override LastingEffect CreateEffect() =>
			new HealthOverTime { Points = Points, HitShare = HitShare, Element = Element, Ticks = Ticks };
	}

	public override void OnTick(ActiveBuff activation)
	{
		float loss = LossPerSecond(activation.Hit) / Ticks;
		if (loss > 0) activation.Strike(loss, Element);
		else if (loss < 0 && activation.Target?.Health is { IsDead: false } health) health.Heal(-loss);
	}

	protected override StatType? LineStat => LossPerSecond(1) < 0 ? StatType.MaxHealth : StatType.MinDamage;

	public override string Describe(int level = 0, AttackStats hit = default, int hits = 1, float powerScale = 1f)
	{
		float loss = LossPerSecond(hit.Average);
		if (loss < 0) return $"{Verb("Heals")} {SpellLevels.Points(-loss)} a second for {AmountAt(level):0.#} s";
		// The verb follows what it is, not whether the hit is known: a burn burns, with or without a weapon behind it.
		string verb = ForSeconds(Element == DamageElement.Fire ? "Burns" : "Poisons", level, powerScale);
		return HitShare > 0 && hit.Average <= 0
			? $"{verb}: {HitShare:P0} of the hit a second"
			: $"{verb}: {SpellLevels.Points(loss)} damage a second";
	}
}