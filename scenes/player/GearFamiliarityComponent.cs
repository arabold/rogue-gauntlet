using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Teaches the hero's worn gear its hidden numbers by use (<see cref="EquipableItem.Learn"/>): every hit the hero lands
/// counts for the weapons they hold, every blow that reaches them for the armor and shields they wear, and game time for
/// their jewelry (<see cref="EquipableItem.LearnsBy"/>). Lasting effects' ticks (burning, poison) count for neither.
/// Only gear with hidden numbers learns, and only while worn; each piece of jewelry counts its own time worn, and the
/// component ticks only while some worn jewelry is still learning.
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

	/// <summary>Time each piece of jewelry has been worn since it last learned a step.</summary>
	private readonly Dictionary<EquipableItem, float> _worn = [];

	public override void _Ready()
	{
		if (Player?.Inventory == null || HurtBox == null || Profile == null)
		{
			GD.PushError($"{Name}: assign the player (with its inventory), its hurt box and a familiarity profile.");
			SetPhysicsProcess(false);
			return;
		}
		this.SubscribeUntilExit(SignalBus.Instance, _ => SignalBus.CombatContactResolved += OnContact,
			_ => SignalBus.CombatContactResolved -= OnContact);
		this.SubscribeUntilExit(Player.Inventory, inventory => inventory.Changed += OnInventoryChanged,
			inventory => inventory.Changed -= OnInventoryChanged);
	}

	/// <summary>
	/// Something was put on or taken off: time on jewelry taken off is dropped (under a step, and the entry would keep the
	/// item alive), and ticking resumes until a tick finds nothing left to learn.
	/// </summary>
	private void OnInventoryChanged()
	{
		if (_worn.Count > 0)
			foreach (EquipableItem item in _worn.Keys.Except(Player.Inventory.WornGear).ToArray()) _worn.Remove(item);
		SetPhysicsProcess(true);
	}

	public override void _PhysicsProcess(double delta)
	{
		bool learning = false;
		foreach (InventoryItemSlot entry in Player.Inventory.EquippedItems.Values)
		{
			if (!Learns(entry, FamiliarityKind.Wear, out EquipableItem item)) continue;
			float worn = _worn.GetValueOrDefault(item) + (float)delta;
			if (worn < WearStep)
			{
				_worn[item] = worn;
				learning = true;
				continue;
			}
			_worn.Remove(item);
			Learn(entry, item, worn / Profile.SecondsToLearn);
			learning |= item.HasHiddenNumbers;
		}
		if (learning) return;
		_worn.Clear();
		SetPhysicsProcess(false);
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
		foreach (InventoryItemSlot entry in Player.Inventory.EquippedItems.Values.Distinct().ToArray())
		{
			if (Learns(entry, kind, out EquipableItem item)) Learn(entry, item, progress);
		}
	}

	/// <summary>Whether the worn <paramref name="entry"/> works, still hides its numbers and learns by <paramref name="kind"/>.</summary>
	private bool Learns(InventoryItemSlot entry, FamiliarityKind kind, out EquipableItem item)
	{
		item = entry?.Item as EquipableItem;
		return item is { HasHiddenNumbers: true } && item.LearnsBy == kind && !Player.Inventory.IsDisabled(item);
	}

	private void Learn(InventoryItemSlot entry, EquipableItem item, float progress)
	{
		if (!item.Learn(progress)) return;
		// Announced as a change to a worn item, so its stats re-register and the hand panels show its numbers.
		Player.Inventory.ChangeItem<EquipableItem>(entry, _ => { });
		SignalBus.EmitItemAttributesLearned(Player, item);
	}
}