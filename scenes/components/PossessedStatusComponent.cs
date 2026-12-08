using Godot;

/// <summary>
/// Connects the possessed condition to the actor's green surface appearance, hurtbox faction filter, and AI target reset.
/// </summary>
[GlobalClass]
public partial class PossessedStatusComponent : Node
{
	[Export] public BuffController Statuses { get; set; }
	[Export] public HealthComponent Health { get; set; }
	[Export] public WorldEffectHost Effects { get; set; }
	[Export] public HurtBoxComponent HurtBox { get; set; }
	[Export] public EnemyBehaviorComponent Behavior { get; set; }
	[Export] public StatusCondition Condition { get; set; }
	[Export] public WorldEffectDefinition Appearance { get; set; }

	private bool _active;
	private bool _hasSavedFilter;
	private DamageSourceFlags _savedDamageFilter;

	public bool IsPossessed => Health?.IsDead != true && Statuses?.HasCondition(Condition) == true;

	/// <summary>Toggle this component's persistent source without disturbing spell-owned possession sources.</summary>
	public void SetPossessed(bool enabled) => Statuses?.SetPersistentStatus(Condition, this, enabled);

	public override void _Ready()
	{
		if (Statuses == null || Health == null || Effects == null || Condition == null || Appearance == null)
		{
			GD.PushError($"{Name}: possessed status requires assigned status, health, effects, condition and appearance.");
			return;
		}
		this.SubscribeUntilExit(Statuses, statuses => statuses.BuffsChanged += Sync, statuses => statuses.BuffsChanged -= Sync);
		this.SubscribeUntilExit(Health, health => health.Died += Sync, health => health.Died -= Sync);
		if (!Effects.IsNodeReady()) this.SubscribeUntilExit(Effects, effects => effects.Ready += Sync, effects => effects.Ready -= Sync);
		Sync();
	}

	private void Sync()
	{
		bool active = IsPossessed;
		if (!Effects.IsNodeReady() || _active == active) return;
		_active = active;
		Effects.SetSustained(this, Appearance, active, 0);
		if (HurtBox != null)
		{
			if (active)
			{
				if (!_hasSavedFilter)
				{
					_savedDamageFilter = HurtBox.DamageFilter;
					_hasSavedFilter = true;
				}
				HurtBox.DamageFilter = (_savedDamageFilter & ~DamageSourceFlags.Player) | DamageSourceFlags.Enemy | DamageSourceFlags.Boss;
			}
			else if (_hasSavedFilter)
			{
				HurtBox.DamageFilter = _savedDamageFilter;
				_hasSavedFilter = false;
			}
		}
		Behavior?.OnAllegianceChanged();
	}

	public override void _ExitTree()
	{
		if (IsInstanceValid(Statuses) && Statuses.IsInsideTree()) Statuses.RemoveStatuses(this);
		if (_active && IsInstanceValid(Effects) && Effects.IsInsideTree()) Effects.SetSustained(this, Appearance, false, 0, immediate: true);
		if (_active && _hasSavedFilter && IsInstanceValid(HurtBox)) HurtBox.DamageFilter = _savedDamageFilter;
		_active = false;
		_hasSavedFilter = false;
	}
}