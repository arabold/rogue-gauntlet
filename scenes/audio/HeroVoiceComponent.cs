using Godot;

/// <summary>
/// The hero's own voice on top of the blow that hurts: a short grunt at a trap's spikes or blade, a strained cry when a hit
/// staggers, and a last one at death. Small hits, arrows, fire and poison stay without a voice, so it never wears out.
/// </summary>
[GlobalClass]
public partial class HeroVoiceComponent : Node
{
	[Export] public Node3D Actor { get; set; }
	[Export] public HurtBoxComponent HurtBox { get; set; }
	[Export] public HealthComponent Health { get; set; }
	[Export] public SoundCueProfile TrapCue { get; set; }
	[Export] public SoundCueProfile StaggerCue { get; set; }
	[Export] public SoundCueProfile DeathCue { get; set; }
	/// <summary>The hero's body and gear going down, under the last cry.</summary>
	[Export] public SoundCueProfile FallCue { get; set; }

	public override void _Ready()
	{
		if (HurtBox != null) this.SubscribeUntilExit(HurtBox, box => box.ContactResolved += OnContact, box => box.ContactResolved -= OnContact);
		if (Health != null) this.SubscribeUntilExit(Health, health => health.Died += OnDied, health => health.Died -= OnDied);
	}

	private void OnContact(in CombatContactFeedback contact)
	{
		if (contact.Outcome != DamageOutcome.Damaged || contact.Lethal) return;
		if (IsTrapStrike(contact.Context)) TrapCue?.EmitFrom(Actor);
		else if (contact.Reaction == HitReaction.Staggered) StaggerCue?.EmitFrom(Actor);
	}

	/// <summary>A trap's own steel or stone, not what it shoots or breathes.</summary>
	private static bool IsTrapStrike(in DamageContext contact)
	{
		var source = contact.Faction != DamageSourceFlags.None ? contact.Faction : HurtBoxComponent.GetDamageSource(contact.OwnerNode ?? contact.SourceNode);
		return source == DamageSourceFlags.Trap && contact.Element == DamageElement.None && !contact.IsLingering
			&& contact.DeliveryKind is DamageDeliveryKind.DirectMelee or DamageDeliveryKind.Hazard;
	}

	private void OnDied()
	{
		FallCue?.EmitFrom(Actor);
		DeathCue?.EmitFrom(Actor);
	}
}