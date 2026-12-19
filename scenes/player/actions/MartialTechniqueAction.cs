using Godot;

/// <summary>
/// A martial weapon's technique on K, its heavy attack. Without a weapon it is the bare hands' own: a leap that slams the
/// ground around the hero with the bare-hand hit, so an empty main hand has a heavy attack like every weapon. It lasts
/// two punches, as a weapon's lasts two of its swings.
/// </summary>
public partial class MartialTechniqueAction : RefCounted, ICombatAttackAction
{
	/// <summary>The bare hands' timing: a short wind-up, two of <see cref="UnarmedAttackAction"/>'s punches, the heavy attack's cooldown.</summary>
	private const float BareHandsDelay = 0.1f, BareHandsDuration = 1f, BareHandsCooldown = 4f;

	/// <summary>The weapon whose technique this is; null for the bare hands'.</summary>
	public Weapon Weapon { get; }

	public MartialTechniqueAction(Weapon weapon)
	{
		Weapon = weapon;
	}

	public float Delay => Weapon?.SecondaryDelay ?? BareHandsDelay;
	public float PerformDuration => Weapon?.SecondaryPerformDuration ?? BareHandsDuration;
	public float CooldownDuration => Weapon?.SecondaryCooldownDuration ?? BareHandsCooldown;
	public string CooldownKey => Weapon?.GetEffectiveSecondaryStyle().ToString() ?? PlayerAttackController.UnarmedTechniqueStyle;

	/// <summary>Prepares the technique only while its weapon, or no weapon, is the one in the weapon hand.</summary>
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