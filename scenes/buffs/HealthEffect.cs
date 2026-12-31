using Godot;

/// <summary>
/// Health, gained or lost at once: a gain heals, a loss lands as a hit of <see cref="Element"/> through the target's
/// hurtbox like a lasting effect's tick, so wards absorb it and Vulnerable raises it. A contact's own damage is its
/// Health entry; this one is for food, potions and casts that act straight on their target.
/// </summary>
[Tool]
[GlobalClass]
public partial class HealthEffect : Effect
{
	/// <summary>Health gained (positive) or lost (negative).</summary>
	[Export] public float Points { get; set; } = 1;
	/// <summary>Whether <see cref="Points"/> count as a share of the target's maximum health, 0.25 being a quarter.</summary>
	[Export] public bool OfMaxHealth { get; set; }
	/// <summary>The element a loss strikes with; None is physical.</summary>
	[Export] public DamageElement Element { get; set; }
	/// <summary>When true, heals the attacker (<see cref="EffectContext.Origin"/>) by <see cref="HitShare"/> of post-mitigation damage dealt.</summary>
	[Export] public bool HealsAttacker { get; set; }
	/// <summary>Share of <see cref="EffectContext.Dealt"/> healed by the attacker when <see cref="HealsAttacker"/> is enabled.</summary>
	[Export(PropertyHint.Range, "0,2,0.01")] public float HitShare { get; set; }

	public override float Amount => Points;

	public override bool IsValid => base.IsValid && System.Enum.IsDefined(Element)
		&& (!HealsAttacker || (float.IsFinite(HitShare) && HitShare > 0 && Points == 0));

	protected override bool IsValidAmount(float amount) =>
		HealsAttacker
			? float.IsFinite(amount) && amount >= 0
			: float.IsFinite(amount) && amount != 0 && (!OfMaxHealth || Mathf.Abs(amount) <= 1);

	protected override bool Apply(IBuffTarget target, in EffectContext context)
	{
		if (HealsAttacker)
		{
			if (context.Dealt <= 0 || context.Origin is not IBuffTarget { Health: { IsDead: false } attackerHealth })
				return false;
			float before = attackerHealth.CurrentHealth;
			attackerHealth.Heal(context.Dealt * HitShare * PowerFactor(context.PowerScale));
			if (CombatTrace.Enabled)
				CombatTrace.Write(context.Origin, "drain.healed", ("target", CombatTrace.Identity(target as Node)),
					("damage", context.Dealt), ("healed", attackerHealth.CurrentHealth - before));
			return true;
		}
		if (target.Health is not { IsDead: false } health) return false;
		float points = AmountFor(in context) * (OfMaxHealth ? health.MaxHealth : 1);
		if (points > 0) health.Heal(points);
		else Strike(target, -points, Element, context.Origin, context.Faction, context.Credit);
		return true;
	}

	public override DamageElement DoseElement(DamageElement contact) => HealsAttacker ? DamageElement.None : Element;

	/// <summary>Draining blows always act; otherwise a loss always acts and a gain only helps a hurt target.</summary>
	public override bool IsUsefulOn(IBuffTarget target) =>
		HealsAttacker || Points < 0 || target?.Health is { IsDead: false, Fraction: < 1 };

	protected override StatType? LineStat => HealsAttacker || Amount > 0 ? StatType.MaxHealth : StatType.MinDamage;

	public override string Describe(int level = 0, AttackStats hit = default, int hits = 1, float powerScale = 1f)
	{
		if (HealsAttacker)
			return $"Heals the attacker for {HitShare * PowerFactor(powerScale):0%} of damage dealt";
		float points = ScaledAmountAt(level, powerScale);
		string amount = OfMaxHealth ? $"{Mathf.Abs(points) * 100:0}% of maximum health" : $"{SpellLevels.Points(Mathf.Abs(points))}";
		return points > 0 ? $"Heals {amount}" : $"Deals {amount} damage";
	}

	/// <summary>
	/// Lands <paramref name="amount"/> on <paramref name="target"/> like any hit, past armor and without a hit reaction:
	/// through its hurtbox (<see cref="DamageDeliveryKind.Status"/>), so a ward absorbs it and Vulnerable raises it, or
	/// straight off the health of a target without one. <paramref name="origin"/> deals it while it lives;
	/// <paramref name="credit"/> names what caused it for good.
	/// </summary>
	public static void Strike(IBuffTarget target, float amount, DamageElement element, Node origin, DamageSourceFlags faction,
		DamageCredit credit, Node source = null)
	{
		if (amount <= 0 || target?.Health is not { IsDead: false } health) return;
		var contact = new DamageContext { SourceNode = source, OwnerNode = GodotObject.IsInstanceValid(origin) ? origin : null, Credit = credit,
			Faction = faction != DamageSourceFlags.None ? faction : DamageSourceFlags.Environment, Amount = amount,
			DeliveryKind = DamageDeliveryKind.Status, Element = element, BypassArmor = true, SuppressHitReaction = true };
		if (target is ICombatDamageable damageable) damageable.ResolveDamage(in contact);
		else health.TakeDamage(amount, in contact);
	}
}