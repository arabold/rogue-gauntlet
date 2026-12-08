using Godot;

/// <summary>
/// A primary attribute raised for good, as a level raises it (<see cref="PlayerStats.RaiseAttribute"/>): the attribute
/// potions' effect. Only the hero has attributes; on anyone else it does nothing.
/// </summary>
[Tool]
[GlobalClass]
public partial class AttributeEffect : Effect
{
	/// <summary>The attribute raised; only the primary ones.</summary>
	[Export(PropertyHint.Enum, "Strength,Dexterity,Vitality,Intelligence")] public StatType Attribute { get; set; }
	/// <summary>Points added to the attribute's base.</summary>
	[Export] public float Points { get; set; } = 1;

	public override float Amount => Points;

	public override bool IsValid => base.IsValid && Attribute is StatType.Strength or StatType.Dexterity
		or StatType.Vitality or StatType.Intelligence;

	protected override bool IsValidAmount(float amount) => float.IsFinite(amount) && amount > 0;

	protected override bool Apply(IBuffTarget target, in EffectContext context)
	{
		if (target is not Player { IsDead: false, Stats: { } stats }) return false;
		float points = AmountAt(context.Level);
		if (!stats.RaiseAttribute(Attribute, points)) return false;
		SignalBus.EmitPlayerStatusMessage($"{Attribute} rises by {SpellLevels.Points(points)}.", LogSeverity.Discovery);
		return true;
	}

	public override bool IsUsefulOn(IBuffTarget target) => target is Player { IsDead: false };

	public override string Describe(int level = 0, AttackStats hit = default, int hits = 1) =>
		$"Permanently raises {Attribute} by {SpellLevels.Points(AmountAt(level))}";
}
