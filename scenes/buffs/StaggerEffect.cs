using Godot;

/// <summary>
/// Wears the target's poise; a break stops it briefly, and it is Vulnerable while it lasts. It rides the hit reaction,
/// so a contact carrying it adds its poise to <see cref="DamageContext.PoiseDamage"/> when it is built.
/// </summary>
[Tool]
[GlobalClass]
public partial class StaggerEffect : Effect
{
	[Export(PropertyHint.Range, "0,100,0.5,or_greater")] public float Poise { get; set; } = 10;

	public override float Amount => Poise;
	public override bool RidesHit => true;
	protected override bool IsValidAmount(float amount) => float.IsFinite(amount) && amount >= 0;

	public override DamageContext Carry(in DamageContext contact, int level, float powerScale = 1f) =>
		contact with { PoiseDamage = contact.PoiseDamage + ScaledAmountAt(level, powerScale) };

	public override string Describe(int level = 0, AttackStats hit = default, int hits = 1, float powerScale = 1f) =>
		SpellLevels.Staggers(ScaledAmountAt(level, powerScale));
}
