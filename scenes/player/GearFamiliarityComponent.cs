using Godot;
using System.Linq;

/// <summary>
/// Teaches the hero's worn gear its hidden numbers by use (<see cref="EquipableItem.Learn"/>): every hit the hero lands
/// counts for the weapons they hold, every blow that reaches them for the armor and shields they wear, and game time for
/// their jewelry (<see cref="EquipableItem.LearnsBy"/>). Lasting effects' ticks (burning, poison) count for neither. Only gear with hidden numbers learns, and only while worn.
/// </summary>
[GlobalClass]
public partial class GearFamiliarityComponent : Node
{
	/// <summary>Worn time is handed to jewelry in steps this long, so a ring does not change every frame.</summary>
	private const float WearStep = 1f;

	[Export] public Player Player { get; set; }
	/// <summary>The hero's own hurt box, whose blows teach armor.</summary>
	[Export] public HurtBoxComponent HurtBox { get; set; }
	[Export] public FamiliarityProfile Profile { get; set; }

	private float _worn;

	public override void _Ready()
	{
		if (Player == null || HurtBox == null || Profile == null)
		{
			GD.PushError($"{Name}: assign the player, its hurt box and a familiarity profile.");
			SetPhysicsProcess(false);
			return;
		}
		this.SubscribeUntilExit(SignalBus.Instance, _ => SignalBus.CombatContactResolved += OnContact,
			_ => SignalBus.CombatContactResolved -= OnContact);
	}

	public override void _PhysicsProcess(double delta)
	{
		_worn += (float)delta;
		if (_worn < WearStep) return;
		Teach(FamiliarityKind.Wear, _worn / Profile.SecondsToLearn);
		_worn = 0;
	}

	private void OnContact(in CombatContactFeedback feedback)
	{
		// A burn's or poison's tick is no hit and no blow, whoever lit it.
		if (feedback.Context.DeliveryKind == DamageDeliveryKind.Status
			|| feedback.Outcome is not (DamageOutcome.Damaged or DamageOutcome.Blocked or DamageOutcome.GuardBroken)) return;
		if (feedback.Target == HurtBox) Teach(FamiliarityKind.Blows, 1f / Profile.BlowsToLearn);
		else if (feedback.Context.OwnerNode == Player) Teach(FamiliarityKind.Hits, 1f / Profile.HitsToLearn);
	}

	/// <summary>Adds <paramref name="progress"/> to every worn item that learns by <paramref name="kind"/>.</summary>
	private void Teach(FamiliarityKind kind, float progress)
	{
		if (Player.Inventory == null) return;
		foreach (EquipableItem item in Player.Inventory.WornGear.Where(item => item.HasHiddenNumbers && item.LearnsBy == kind).ToArray())
		{
			if (item.Learn(progress)) SignalBus.EmitItemAttributesLearned(Player, item);
		}
	}
}