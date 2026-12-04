using Godot;

/// <summary>
/// A crossbow's heavy shot: fires one bolt of the hero's loaded stack (<see cref="Inventory.LoadedBolts"/>), reshaped by
/// its kind (<see cref="CrossbowBolt.Shape"/>). Without bolts it does nothing and spends nothing. Like a spell's mana, the
/// bolt is spent once the shot starts and stays spent if the shot is interrupted. It is the plain shot with a better bolt
/// in its own clip: none of a melee heavy attack's damage, poise, hit-stop or hyper-armor.
/// </summary>
public partial class BoltShotAction : RefCounted, ICombatAttackAction
{
	public RangedWeapon Crossbow { get; }
	private InventoryItemSlot _prepared;

	public BoltShotAction(RangedWeapon crossbow)
	{
		Crossbow = crossbow;
	}

	// The crossbow's own timing and no cooldown, as the bolts run out.
	public float Delay => Crossbow.Delay;
	public float PerformDuration => Crossbow.PerformDuration;
	public float CooldownDuration => 0;
	public string CooldownKey => "crossbow.bolt";

	/// <summary>Prepares the loaded bolt's shot while the crossbow is in the weapon hand; mutates nothing.</summary>
	public bool TryPrepare(Player player, out PreparedAttack attack)
	{
		attack = null;
		_prepared = null;
		Inventory inventory = player.Inventory;
		if (!ReferenceEquals(inventory?.EquippedWeapon, Crossbow)
			|| inventory.LoadedBolts is not { Item: CrossbowBolt bolt } loaded) return false;
		var controller = player.AttackController;
		AttackDefinition shot = bolt.Shape(controller.WeaponDefinition(Crossbow, isSpecial: false));
		shot.AttackStyle = Crossbow.GetEffectiveSecondaryStyle();
		if (!controller.TryPrepareWeaponAttack(Crossbow, out attack, duration: PerformDuration, definition: shot)) return false;
		_prepared = loaded;
		return true;
	}

	/// <summary>Starts the shot and spends its bolt only after the attack controller accepts it.</summary>
	public bool StartPrepared(Player player, PreparedAttack attack, ActorActionLease lease = default)
	{
		Inventory inventory = player.Inventory;
		InventoryItemSlot bolts = _prepared;
		_prepared = null;
		if (bolts == null || !inventory.CanRemove(bolts, 1).Success) return false;
		if (!player.AttackController.StartPreparedWeaponAttack(attack, Crossbow, lease: lease)) return false;
		inventory.RemoveItem(bolts, 1);
		return true;
	}

	/// <summary>Shots run through <see cref="StartPrepared"/>; the action slot never performs them directly.</summary>
	public void PerformAction(Player player) { }
}
