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

	public override float Amount => Points;

	public override bool IsValid => base.IsValid && System.Enum.IsDefined(Element);

	protected override bool IsValidAmount(float amount) =>
		float.IsFinite(amount) && amount != 0 && (!OfMaxHealth || Mathf.Abs(amount) <= 1);

	protected override bool Apply(IBuffTarget target, in EffectContext context)
	{
		if (target.Health is not { IsDead: false } health) return false;
		float points = context.Dosed(AmountAt(context.Level)) * (OfMaxHealth ? health.MaxHealth : 1);
		if (points > 0) health.Heal(points);
		else Strike(target, -points, Element, context.Origin, context.Faction);
		return true;
	}

	public override DamageElement DoseElement(DamageElement contact) => Element;

	/// <summary>A loss always acts; a gain only helps a hurt target.</summary>
	public override bool IsUsefulOn(IBuffTarget target) =>
		Points < 0 || target?.Health is { IsDead: false, Fraction: < 1 };

	public override string Describe(int level = 0, AttackStats hit = default, int hits = 1)
	{
		float points = AmountAt(level);
		string amount = OfMaxHealth ? $"{Mathf.Abs(points) * 100:0}% of maximum health" : $"{SpellLevels.Points(Mathf.Abs(points))}";
		return points > 0 ? $"Heals {amount}" : $"Deals {amount} damage";
	}

	/// <summary>
	/// Lands <paramref name="amount"/> on <paramref name="target"/> like any hit, past armor and without a hit reaction:
	/// through its hurtbox (<see cref="DamageDeliveryKind.Status"/>), so a ward absorbs it and Vulnerable raises it, or
	/// straight off the health of a target without one. <paramref name="origin"/> is credited with it.
	/// </summary>
	public static void Strike(IBuffTarget target, float amount, DamageElement element, Node origin, DamageSourceFlags faction,
		Node source = null)
	{
		if (amount <= 0 || target?.Health is not { IsDead: false } health) return;
		if (target is ICombatDamageable damageable)
		{
			var contact = new DamageContext { SourceNode = source, OwnerNode = GodotObject.IsInstanceValid(origin) ? origin : null,
				Faction = faction != DamageSourceFlags.None ? faction : DamageSourceFlags.Environment, Amount = amount,
				DeliveryKind = DamageDeliveryKind.Status, Element = element, BypassArmor = true, SuppressHitReaction = true };
			damageable.ResolveDamage(in contact);
		}
		else health.TakeDamage(amount);
	}
}
