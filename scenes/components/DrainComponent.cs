using Godot;

/// <summary>
/// Lets an actor feed on its touch: every direct melee hit of its <see cref="AttackController"/> that damages a target
/// heals it by <see cref="Share"/> of the damage that hit dealt, after the target's armor and shields. A blocked, parried
/// or dodged swing drains nothing, even when a block lets some damage through, so defending starves it. The wraith drains
/// this way.
/// </summary>
[GlobalClass]
public partial class DrainComponent : Node
{
	[Export] public AttackController AttackController { get; set; }
	/// <summary>The health the drain restores.</summary>
	[Export] public HealthComponent Health { get; set; }
	/// <summary>The share of each landed hit's damage the actor heals; 0.5 restores half of what it deals.</summary>
	[Export(PropertyHint.Range, "0,2,0.05")] public float Share { get; set; } = .5f;

	public override void _Ready()
	{
		if (AttackController == null || Health == null)
		{
			GD.PushError($"{GetParent()?.Name}/{Name}: assign AttackController and Health; the actor's hits drain nothing.");
			return;
		}
		AttackController.ContactDamaged += OnContactDamaged;
	}

	private void OnContactDamaged(Node3D target, float damage, RandomNumberGenerator random)
	{
		if (Health.IsDead || damage <= 0 || Share <= 0) return;
		float before = Health.CurrentHealth;
		Health.Heal(damage * Share);
		if (CombatTrace.Enabled) CombatTrace.Write(this, "drain.healed", ("target", CombatTrace.Identity(target)),
			("damage", damage), ("healed", Health.CurrentHealth - before));
	}
}
