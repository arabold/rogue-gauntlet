using Godot;

/// <summary>
/// Drags the target all the way to its attacker, from any distance, unlike a negative <see cref="PushEffect"/>, which
/// moves it a fixed way. It rides the hit, so a contact carrying it fills its <see cref="DamageContext.Pull"/> when it is
/// built (see <see cref="MovementComponent.PullForced"/>).
/// </summary>
[Tool]
[GlobalClass]
public partial class PullEffect : Effect
{
	/// <summary>Distance between the two bodies' centres at which the pull ends.</summary>
	[Export(PropertyHint.Range, "0.5,10,0.05,suffix:m")] public float Gap { get; set; } = 1.8f;
	[Export(PropertyHint.Range, "1,60,0.5,suffix:m/s")] public float Speed { get; set; } = 22;

	public override float Amount => Speed;
	public override bool RidesHit => true;
	protected override bool IsValidAmount(float amount) => float.IsFinite(amount) && amount > 0 && float.IsFinite(Gap) && Gap > 0;

	public override DamageContext Carry(in DamageContext contact, int level, float powerScale = 1f) =>
		contact with { Pull = new ContactPull(Gap, ScaledAmountAt(level, powerScale)) };

	public override string Describe(int level = 0, AttackStats hit = default, int hits = 1, float powerScale = 1f) => "Drags the target in";
}