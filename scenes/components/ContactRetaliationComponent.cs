using Godot;

/// <summary>
/// Punishes whoever strikes this actor in melee: each direct melee hit that damages it applies <see cref="Effects"/> to
/// the attacker, each rolling its chance on the attacker's own stream. Ranged, spell and area hits are safe, so
/// the counter to such a monster is to fight it from a distance. The acid blob corrodes its attackers this way, and the
/// Vigil Eye paralyzes them.
/// </summary>
[GlobalClass]
public partial class ContactRetaliationComponent : Node
{
	[Export] public HurtBoxComponent HurtBox { get; set; }
	/// <summary>What an attacker suffers, such as the acid blob's acid burn or the Vigil Eye's paralysis.</summary>
	[Export] public Effect[] Effects { get; set; } = [];

	public override void _Ready()
	{
		if (HurtBox == null || Effects.Length == 0 || !Effect.AreValid(Effects))
		{
			GD.PushError($"{GetParent()?.Name}/{Name}: assign HurtBox and valid Effects; melee attackers go unpunished.");
			return;
		}
		HurtBox.ContactResolved += OnContactResolved;
	}

	private void OnContactResolved(in CombatContactFeedback feedback)
	{
		var contact = feedback.Context;
		if (feedback.Outcome != DamageOutcome.Damaged || contact.DeliveryKind != DamageDeliveryKind.DirectMelee) return;
		if (contact.OwnerNode is not IBuffTarget { Buffs: not null } attacker || ReferenceEquals(attacker, HurtBox.GetParent())) return;
		bool applied = Effect.ApplyAll(Effects, attacker, new EffectContext(Origin: HurtBox.GetParent(),
			Faction: HurtBoxComponent.GetDamageSource(HurtBox.GetParent()), Random: contact.Random));
		if (CombatTrace.Enabled) CombatTrace.Write(this, "retaliation.applied", ("applied", applied));
	}
}
