using Godot;

/// <summary>
/// Wears off the coating of the hero's weapon (<see cref="Weapon.Coating"/>): each attack on which it takes hold
/// costs one of its hits, however many monsters a swing or a fan of bolts strikes. A miss, a blocked or killing blow, a
/// failed chance and a monster that refuses the effect cost none.
/// </summary>
[GlobalClass]
public partial class WeaponCoatingComponent : Node
{
	[Export] public Player Player { get; set; }

	/// <summary>The attack that paid last, so the rest of its contacts are free.</summary>
	private AttackIdentity _paid;

	public override void _Ready()
	{
		if (Player == null)
		{
			GD.PushError($"{Name}: assign the player.");
			return;
		}
		this.SubscribeUntilExit(SignalBus.Instance, _ => SignalBus.CombatContactResolved += OnContact,
			_ => SignalBus.CombatContactResolved -= OnContact);
	}

	private void OnContact(in CombatContactFeedback feedback)
	{
		if (feedback.AppliedEffects == 0 || feedback.Context.OwnerNode != Player || feedback.Context.AttackId == _paid) return;
		// The weapon that struck, which may have left the hand while its bolt flew.
		if (Player.Inventory.EntryOf(feedback.Context.Credit.InstanceId)?.Item is not Weapon { CoatingEffect: { } coating } weapon
			|| !feedback.Applied(coating)) return;
		_paid = feedback.Context.AttackId;
		weapon.SpendCoating();
		Player.Inventory.NotifyChanged();
	}
}
