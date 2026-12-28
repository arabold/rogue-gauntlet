using Godot;

[GlobalClass]
public partial class HealthComponent : Node
{
	[Signal] public delegate void HealthChangedEventHandler(float currentHealth, float maxHealth);
	[Signal] public delegate void HpLostEventHandler(float amount);
	[Signal] public delegate void DiedEventHandler();

	private float _maxHealth = 50;
	private float _currentHealth = 50;
	private float _recoveryLimit = 1;

	/// <summary>Healing stops here. Damage thresholds still use the full maximum.</summary>
	public float RecoverableMaxHealth => MaxHealth * _recoveryLimit;

	[Export]
	public float MaxHealth
	{
		get => _maxHealth;
		set
		{
			if (Mathf.IsEqualApprox(_maxHealth, value)) { return; }
			_maxHealth = value;
			if (_recoveryLimit < 1) _currentHealth = Mathf.Min(_currentHealth, RecoverableMaxHealth);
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
			if (_recoveryLimit < 1) value = Mathf.Min(value, RecoverableMaxHealth);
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

	public void SetHealth(float health, float maxHealth) => SetHealth(health, maxHealth, _recoveryLimit);

	/// <summary>Apply a new maximum and ceiling together so equipment changes clamp only once.</summary>
	public void SetHealth(float health, float maxHealth, float recoveryLimit)
	{
		recoveryLimit = Mathf.Clamp(recoveryLimit, 0, 1);
		maxHealth = Mathf.Max(0, maxHealth);
		float clamped = Mathf.Clamp(health, 0, maxHealth * recoveryLimit);
		if (_recoveryLimit == recoveryLimit && Mathf.IsEqualApprox(clamped, _currentHealth) && Mathf.IsEqualApprox(maxHealth, _maxHealth))
		{
			return;
		}

		_recoveryLimit = recoveryLimit;
		_maxHealth = maxHealth;
		_currentHealth = clamped;
		GD.Print($"Updated {GetOwner()?.Name ?? Name} health to {_currentHealth}/{_maxHealth}.");
		EmitSignalHealthChanged(_currentHealth, _maxHealth);
	}

	/// <summary>Take <paramref name="amount"/> damage; true when the blow was lethal, even when the death guard caught it.</summary>
	public bool TakeDamage(float amount, Node source = null)
	{
		bool lethal = false;
		if (CurrentHealth > 0)
		{
			GD.Print($"{GetOwner()?.Name ?? Name} took {amount} damage.");
			float before = CurrentHealth;
			float remaining = before - amount;
			lethal = remaining <= 0;
			if (lethal && DeathGuard?.TryCatchLethalBlow() == true) remaining = CaughtHealth;
			CurrentHealth = remaining;
			ShowLoss(before - Mathf.Max(CurrentHealth, 0));
			if (!IsNodeReady())
			{
				EmitSignalHealthChanged(CurrentHealth, MaxHealth);
			}

			if (CurrentHealth <= 0)
			{
				LethalSource = source;
				try { Die(); }
				finally { LethalSource = null; }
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
			CurrentHealth = Mathf.Clamp(CurrentHealth + amount, 0, RecoverableMaxHealth);
			CombatTrace.Write(this, "health.healed", ("amount", CurrentHealth - before), ("health", CurrentHealth), ("max_health", MaxHealth));
			if (!IsNodeReady())
			{
				EmitSignalHealthChanged(CurrentHealth, MaxHealth);
			}
		}
	}

	/// <summary>Report an actual deduction. Capacity changes and save restoration stay silent.</summary>
	public void ShowLoss(float amount)
	{
		if (amount > 0 && IsNodeReady()) EmitSignalHpLost(amount);
	}

	internal Node LethalSource { get; private set; }

	private void Die()
	{
		GD.Print($"{GetOwner()?.Name ?? Name} has died.");
		EmitSignalDied();
	}
}