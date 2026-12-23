using Godot;

/// <summary>
/// The off-hand action (L) of an empty off hand or a shield: the hero throws close monsters back
/// (<see cref="PlayerAttackController.TryPrepareShove"/>), kicking beside a one-handed weapon or bare hands, striking with
/// a two-handed staff or crossbow, and bashing with a shield from inside its raised guard (<see cref="GuardComponent.TryHost"/>),
/// so a caster or shooter regains its distance and anyone else clears room. It costs no mana; its recharge is the hero's
/// (<see cref="PlayerAttackController.ShoveRechargeRemaining"/>), spent as it starts and shared by every shove, so cutting
/// one short or changing hands or weapons never refunds it.
/// </summary>
public partial class ShoveAction : RefCounted, ICombatAttackAction
{
	private readonly PlayerAttackController _attacks;

	public ShoveAction(Weapon weapon, StringName style, PlayerAttackController attacks)
	{
		Weapon = weapon;
		Style = style;
		_attacks = attacks;
	}

	/// <summary>The main hand's weapon the shove goes with; null for bare hands.</summary>
	public Weapon Weapon { get; }
	/// <summary>
	/// The shove's motion: the main hand's <see cref="Weapon.ShoveStyle"/> (a kick when it has none) or the shield's
	/// <see cref="GuardDefinition.BashStyle"/>. Settable, so swapping a shield for an empty hand keeps a running shove.
	/// </summary>
	public StringName Style { get; set; }
	public float Delay => 0;
	public float PerformDuration => _attacks?.ShoveDuration ?? 0;
	public float CooldownDuration => _attacks?.ShoveCooldown ?? 0;
	public string CooldownKey => "shove";
	public double RechargeRemaining => _attacks?.ShoveRechargeRemaining ?? 0;
	public double RechargeTotal => _attacks?.ShoveRechargeTotal ?? 0;

	/// <summary>Prepares the shove only while its weapon (or none) is the one in the weapon hand. Mutates nothing.</summary>
	public bool TryPrepare(Player player, out PreparedAttack attack)
	{
		attack = null;
		return ReferenceEquals(player.Inventory?.EquippedWeapon, Weapon)
			&& player.AttackController.TryPrepareShove(Weapon, Style, out attack);
	}

	public bool StartPrepared(Player player, PreparedAttack attack, ActorActionLease lease = default)
	{
		if (!player.AttackController.StartPreparedWeaponAttack(attack, Weapon, lease: lease)) return false;
		player.AttackController.SpendShove(attack.Duration);
		return true;
	}

	/// <summary>Shoves run through <see cref="StartPrepared"/>; the action slot never performs them directly.</summary>
	public void PerformAction(Player player) { }
}