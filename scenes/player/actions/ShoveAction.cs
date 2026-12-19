using Godot;

/// <summary>
/// The off-hand action (L) of an empty off hand: the hero throws close monsters back
/// (<see cref="PlayerAttackController.TryPrepareShove"/>), kicking beside a one-handed weapon or bare hands and striking
/// with a two-handed staff or crossbow, so a caster or shooter regains its distance and anyone else clears room. It costs
/// no mana and waits out its own cooldown.
/// </summary>
public partial class ShoveAction : RefCounted, ICombatAttackAction
{
	private readonly PlayerAttackController _attacks;

	public ShoveAction(Weapon weapon, PlayerAttackController attacks)
	{
		Weapon = weapon;
		_attacks = attacks;
	}

	/// <summary>The main hand's weapon the shove goes with; null for bare hands.</summary>
	public Weapon Weapon { get; }
	public float Delay => 0;
	public float PerformDuration => _attacks?.ShoveDuration ?? 0;
	public float CooldownDuration => _attacks?.ShoveCooldown ?? 0;
	public string CooldownKey => "shove";

	/// <summary>Prepares the shove only while its weapon (or none) is the one in the weapon hand. Mutates nothing.</summary>
	public bool TryPrepare(Player player, out PreparedAttack attack)
	{
		attack = null;
		return ReferenceEquals(player.Inventory?.EquippedWeapon, Weapon)
			&& player.AttackController.TryPrepareShove(Weapon, out attack);
	}

	public bool StartPrepared(Player player, PreparedAttack attack, ActorActionLease lease = default) =>
		player.AttackController.StartPreparedWeaponAttack(attack, Weapon, lease: lease);

	/// <summary>Shoves run through <see cref="StartPrepared"/>; the action slot never performs them directly.</summary>
	public void PerformAction(Player player) { }
}