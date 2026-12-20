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

	public override float Amount => Metres;
	public override bool RidesHit => true;
	protected override bool IsValidAmount(float amount) => float.IsFinite(amount) && amount != 0;

	public override DamageContext Carry(in DamageContext contact, int level, float powerScale = 1f) =>
		contact with { ForcedPush = contact.ForcedPush + ScaledAmountAt(level, powerScale) };

	public override string Describe(int level = 0, AttackStats hit = default, int hits = 1, float powerScale = 1f) =>
		SpellLevels.Pushes(ScaledAmountAt(level, powerScale) * hits);
}
