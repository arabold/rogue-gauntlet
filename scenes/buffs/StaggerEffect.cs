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

	public override float Dose => Poise;
	public override bool RidesHit => true;
	public override bool IsValid => base.IsValid && float.IsFinite(Poise) && Poise >= 0;

	public override DamageContext Carry(in DamageContext contact, float dose) =>
		contact with { PoiseDamage = contact.PoiseDamage + AmountAt(dose) };

	public override string Describe(float dose = 0, AttackStats hit = default, int hits = 1) =>
		SpellLevels.Staggers(AmountAt(dose));
}
