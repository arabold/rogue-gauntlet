using Godot;

/// <summary>
/// Health each second, a fixed amount its source sets and no hit changes: a monster's own <see cref="Points"/>, a spell's
/// by its level or a weapon's by its top damage. A loss ticks as a hit of <see cref="Element"/> that sets nothing off:
/// wards absorb it and Vulnerable raises it, armor does not (<see cref="HealthEffect.Strike"/>). A gain heals. Burning, poison and regeneration are its looks.
/// </summary>
[Tool]
[GlobalClass]
public partial class HealthOverTime : LastingEffect
{
	/// <summary>Health each tick: gained (positive) or lost (negative).</summary>
	[Export] public float Points { get; set; }
	/// <summary><see cref="Points"/> at each spell level, from level 1; empty keeps them at every level.</summary>
	[Export] public float[] PointsByLevel { get; set; } = [];
	/// <summary>
	/// Share of the carrying weapon's top damage lost each second, for a coating or a bolt: <see cref="ForWeapon"/> turns it
	/// into <see cref="Points"/> as the attack starts. Without a weapon it takes nothing.
	/// </summary>
	[Export(PropertyHint.Range, "0,2,0.01")] public float WeaponShare { get; set; }
	/// <summary>The element a loss ticks with, whose resistance shortens it; None is physical.</summary>
	[Export] public DamageElement Element { get; set; }
	[Export(PropertyHint.Range, "0.1,10,0.1")] public float Ticks { get; set; } = 1;

	public override float TicksPerSecond => Ticks;

	/// <summary>Its own element doses it, so fire resistance shortens any burn and poison resistance any poison.</summary>
	public override DamageElement DoseElement(DamageElement contact) => Element;

	public override bool IsValid => base.IsValid && float.IsFinite(Points) && System.Array.TrueForAll(PointsByLevel ?? [], float.IsFinite)
		&& float.IsFinite(WeaponShare) && WeaponShare >= 0 && (Points != 0 || PointsByLevel is { Length: > 0 } || WeaponShare > 0)
		&& float.IsFinite(Ticks) && Ticks > 0 && System.Enum.IsDefined(Element);

	/// <summary>Health lost each second when set at spell <paramref name="level"/> (0 for none); negative for a heal.</summary>
	public float LossPerSecond(int level = 0) => -SpellLevels.At(PointsByLevel, level, Points) * Ticks;

	public override float Strength(int level) => Mathf.Abs(LossPerSecond(level));

	private bool Heals => LossPerSecond(1) < 0;

	/// <summary>A copy that takes its <see cref="WeaponShare"/> of the most <paramref name="weapon"/> deals, the same after a graze and a critical hit.</summary>
	public override Effect ForWeapon(Weapon weapon)
	{
		if (WeaponShare <= 0 || weapon == null) return this;
		var dealt = (HealthOverTime)Duplicate();
		dealt.Points = -WeaponShare * weapon.ScaledDamageMax / Ticks;
		dealt.WeaponShare = 0;
		return dealt;
	}

	/// <summary>A loss always acts; a heal only helps a hurt target.</summary>
	public override bool IsUsefulOn(IBuffTarget target) => base.IsUsefulOn(target)
		&& (!Heals || target?.Health is { Fraction: < 1 });

	public override LastingEffectSaveData CaptureSaveData(ActiveBuff activation, int level) => new SaveData(-LossPerSecond(level) / Ticks, Element, Ticks);

	/// <summary>A save's health over time: health a tick, element and ticks a second.</summary>
	public sealed record SaveData(float Points, DamageElement Element, float Ticks) : LastingEffectSaveData
	{
		public override LastingEffect CreateEffect() =>
			new HealthOverTime { Points = Points, Element = Element, Ticks = Ticks };
	}

	public override void OnTick(ActiveBuff activation)
	{
		float loss = LossPerSecond(activation.Level) / Ticks;
		if (loss > 0) activation.Strike(loss, Element);
		else if (loss < 0 && activation.Target?.Health is { IsDead: false } health) health.Heal(-loss);
	}

	protected override StatType? LineStat => Heals ? StatType.MaxHealth : StatType.MinDamage;

	public override string Describe(int level = 0, int hits = 1, float powerScale = 1f)
	{
		float loss = LossPerSecond(level);
		if (loss < 0) return $"{Verb("Heals")} {SpellLevels.Points(-loss)} a second for {AmountAt(level):0.#} s";
		string verb = ForSeconds(Element == DamageElement.Fire ? "Burns" : "Poisons", level, powerScale);
		return loss > 0 ? $"{verb}: {SpellLevels.Points(loss)} damage a second" : verb;
	}
}