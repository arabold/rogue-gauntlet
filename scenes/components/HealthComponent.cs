using Godot;

[GlobalClass]
public partial class HealthComponent : Node
{
	[Signal] public delegate void HealthChangedEventHandler(float currentHealth, float maxHealth);
	[Signal] public delegate void DiedEventHandler();

	private float _maxHealth = 50;
	private float _currentHealth = 50;

	[Export]
	public float MaxHealth
	{
		get => _maxHealth;
		set
		{
			if (Mathf.IsEqualApprox(_maxHealth, value)) { return; }
			_maxHealth = value;
			if (!IsNodeReady()) { return; }
			EmitSignalHealthChanged(_currentHealth, _maxHealth);
		}
	}

	[Export]
	public float CurrentHealth
	{
		get => _currentHealth;
		set
		{
			if (Mathf.IsEqualApprox(_currentHealth, value)) { return; }
			_currentHealth = value;
			if (!IsNodeReady()) { return; }
			EmitSignalHealthChanged(_currentHealth, _maxHealth);
		}
	}
	public bool IsDead => CurrentHealth <= 0;
	/// <summary>Current health as a share of the maximum; 1 without a positive maximum.</summary>
	public float Fraction => MaxHealth > 0 ? CurrentHealth / MaxHealth : 1;
	/// <summary>An optional capability asked before damage kills, which may leave the actor alive instead.</summary>
	public IDeathGuard DeathGuard { get; set; }
	/// <summary>Health a blow the <see cref="DeathGuard"/> caught leaves: the actor is alive, but only just.</summary>
	public const float CaughtHealth = 0.01f;

	public HealthComponent()
	{
		_currentHealth = _maxHealth;
	}

	public void SetHealth(float health, float maxHealth)
	{
		maxHealth = Mathf.Max(0, maxHealth);
		float clamped = Mathf.Clamp(health, 0, maxHealth);
		if (Mathf.IsEqualApprox(clamped, _currentHealth) && Mathf.IsEqualApprox(maxHealth, _maxHealth))
		{
			return;
		}

		_maxHealth = maxHealth;
		_currentHealth = clamped;
		GD.Print($"Updated {GetOwner()?.Name ?? Name} health to {_currentHealth}/{_maxHealth}.");
		EmitSignalHealthChanged(_currentHealth, _maxHealth);
	}

	/// <summary>Take <paramref name="amount"/> damage; true when the blow was lethal, even when the death guard caught it.</summary>
	public bool TakeDamage(float amount)
	{
		bool lethal = false;
		if (CurrentHealth > 0)
		{
			GD.Print($"{GetOwner()?.Name ?? Name} took {amount} damage.");
			float remaining = CurrentHealth - amount;
			lethal = remaining <= 0;
			if (lethal && DeathGuard?.TryCatchLethalBlow() == true) remaining = CaughtHealth;
			CurrentHealth = remaining;
			if (!IsNodeReady())
			{
				EmitSignalHealthChanged(CurrentHealth, MaxHealth);
			}

			if (CurrentHealth <= 0)
			{
				Die();
			}
		}
		return lethal;
	}

	/// <summary>
	/// Heals by <paramref name="amount"/>, up to the maximum. Potions, food, fountains and spells heal through here; growth
	/// of the maximum (a level-up, gear) sets health directly instead.
	/// </summary>
	public void Heal(float amount)
	{
		if (amount > 0)
		{
			GD.Print($"{GetOwner()?.Name ?? Name} healed for {amount}.");
			float before = CurrentHealth;
			CurrentHealth = Mathf.Clamp(CurrentHealth + amount, 0, MaxHealth);
			CombatTrace.Write(this, "health.healed", ("amount", CurrentHealth - before), ("health", CurrentHealth), ("max_health", MaxHealth));
			if (!IsNodeReady())
			{
				EmitSignalHealthChanged(CurrentHealth, MaxHealth);
			}
		}
	}

	private void Die()
	{
		GD.Print($"{GetOwner()?.Name ?? Name} has died.");
		EmitSignalDied();
	}
}