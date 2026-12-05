using Godot;

/// <summary>
/// Throws the target back and spoils its swing; a negative push pulls. It rides the hit reaction, so a contact carrying
/// it fills its <see cref="DamageContext.ForcedPush"/> when it is built (see <see cref="MovementComponent.PushForced"/>).
/// </summary>
[Tool]
[GlobalClass]
public partial class PushEffect : Effect
{
	[Export(PropertyHint.Range, "-10,10,0.05,or_greater,or_less,suffix:m")] public float Metres { get; set; } = 1;

	public override float Dose => Metres;
	public override bool RidesHit => true;
	public override bool IsValid => base.IsValid && float.IsFinite(Metres) && Metres != 0;

	public override DamageContext Carry(in DamageContext contact, float dose) =>
		contact with { ForcedPush = contact.ForcedPush + AmountAt(dose) };

	public override string Describe(float dose = 0, AttackStats hit = default, int hits = 1) =>
		SpellLevels.Pushes(AmountAt(dose) * hits);
}
