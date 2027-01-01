using Godot;

[GlobalClass]
public partial class HealthComponent : Node
{
	[Signal] public delegate void HealthChangedEventHandler(float currentHealth, float maxHealth);
	[Signal] public delegate void HpLostEventHandler(float amount);
	/// <summary>A heal gave back <paramref name="amount"/> health, without what went past the maximum.</summary>
	[Signal] public delegate void HealedEventHandler(float amount);
	[Signal] public delegate void DiedEventHandler();
	public delegate void DamageTakenHandler(in DamageContext hit, float lost);
	/// <summary>
	/// Health really went, without overkill, and to what: a hit or a curse's price. A lethal loss is reported before
	/// <see cref="Died"/>. A plain event because a hit is no Variant.
	/// </summary>
	public event DamageTakenHandler DamageTaken;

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

	/// <summary>Takes <paramref name="amount"/> damage that no contact dealt; true when it was lethal.</summary>
	public bool TakeDamage(float amount, Node source = null) =>
		TakeDamage(amount, new DamageContext { OwnerNode = source, Amount = amount });

	/// <summary>Takes <paramref name="amount"/> damage from <paramref name="hit"/>; true when the blow was lethal, even when the death guard caught it.</summary>
	public bool TakeDamage(float amount, in DamageContext hit)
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
			float lost = before - Mathf.Max(CurrentHealth, 0);
			ShowLoss(lost);
			ReportDamage(in hit, lost);
			if (!IsNodeReady())
			{
				EmitSignalHealthChanged(CurrentHealth, MaxHealth);
			}

			if (CurrentHealth <= 0)
			{
				LethalHit = hit;
				try { Die(); }
				finally { LethalHit = default; }
			}
		}
		return lethal;
	}

	/// <summary>
	/// Heals by <paramref name="amount"/>, up to the maximum. Potions, food, fountains and spells heal through here; growth
	/// of the maximum (a level-up, gear) sets health directly instead. The dead stay dead: healing never brings an actor back.
	/// </summary>
	public void Heal(float amount)
	{
		if (amount > 0 && !IsDead)
		{
			GD.Print($"{GetOwner()?.Name ?? Name} healed for {amount}.");
			float before = CurrentHealth;
			CurrentHealth = Mathf.Clamp(CurrentHealth + amount, 0, RecoverableMaxHealth);
			CombatTrace.Write(this, "health.healed", ("amount", CurrentHealth - before), ("health", CurrentHealth), ("max_health", MaxHealth));
			if (CurrentHealth > before) EmitSignalHealed(CurrentHealth - before);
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

	/// <summary>Raises <see cref="DamageTaken"/> for health already taken, for a price paid without a hit.</summary>
	public void ReportDamage(in DamageContext hit, float lost)
	{
		if (lost > 0) DamageTaken?.Invoke(in hit, lost);
	}

	/// <summary>
	/// The hit that dealt the lethal blow, readable while <see cref="Died"/> is emitted: the hurtbox publishes the contact only
	/// afterwards, when a fallen run is already written.
	/// </summary>
	public DamageContext LethalHit { get; private set; }

	private void Die()
	{
		GD.Print($"{GetOwner()?.Name ?? Name} has died.");
		EmitSignalDied();
	}
}