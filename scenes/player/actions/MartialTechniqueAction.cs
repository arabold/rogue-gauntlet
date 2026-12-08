using Godot;

public partial class MartialTechniqueAction : RefCounted, ICombatAttackAction
{
	public Weapon Weapon { get; }

	public MartialTechniqueAction(Weapon weapon)
	{
		Weapon = weapon;
	}

	public float Delay => Weapon.SecondaryDelay;
	public float PerformDuration => Weapon.SecondaryPerformDuration;
	public float CooldownDuration => Weapon.SecondaryCooldownDuration;
	public string CooldownKey => Weapon.GetEffectiveSecondaryStyle().ToString();

	/// <summary>Prepares the technique only while its weapon is the one in the weapon hand.</summary>
	public bool TryPrepare(Player player, out PreparedAttack attack)
	{
		if (!ReferenceEquals(player.Inventory?.EquippedWeapon, Weapon))
		{
			attack = null;
			return false;
		}
		return player.AttackController.TryPrepareWeaponAttack(Weapon, out attack, isSpecial: true, duration: PerformDuration);
	}

	public bool StartPrepared(Player player, PreparedAttack attack, ActorActionLease lease = default)
	{
		return player.AttackController.StartPreparedWeaponAttack(attack, Weapon, isSpecial: true, lease: lease);
	}

	public void PerformAction(Player player)
	{
		player.SpecialAttack();
	}
}