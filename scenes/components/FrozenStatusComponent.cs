using Godot;

/// <summary>
/// Connects held conditions to actor control, pose and the shared visual host. The pose holds by disabling the
/// animation tree's processing, not its <c>Active</c> flag: reactivating a tree restarts its state machine from
/// <c>Start</c>, which would replay a monster's spawn clip on thaw.
/// </summary>
public partial class FrozenStatusComponent : Node
{
	[Export] public BuffController Statuses { get; set; }
	[Export] public StatusCondition Condition { get; set; }
	[Export] public ActorActionGateComponent ActionGate { get; set; }
	[Export] public AnimationTree Animation { get; set; }
	[Export] public WorldEffectHost Effects { get; set; }
	[Export] public WorldEffectDefinition Appearance { get; set; }
	[Export] public HealthComponent Health { get; set; }
	[Export] public Godot.Collections.Array<HeldStatusProfile> AdditionalHolds { get; set; } = [];
	private readonly System.Collections.Generic.HashSet<HeldStatusProfile> _activeHolds = [];
	private bool _frozen;
	private bool _holding;
	private ProcessModeEnum _animationProcessMode;
	public bool IsFrozen => Health?.IsDead != true && Statuses?.HasCondition(Condition) == true;
	/// <summary>Toggle this component's persistent source without removing spell-owned freezes.</summary>
	public void SetFrozen(bool frozen) => Statuses?.SetPersistentStatus(Condition, this, frozen);

	public override void _Ready()
	{
		if (Statuses == null || Condition == null || ActionGate == null || Animation == null || Health == null)
		{
			GD.PushError($"{Name}: frozen status requires explicitly assigned status, action, animation and health dependencies.");
			return;
		}
		if ((Effects == null) != (Appearance == null)) GD.PushWarning($"{Name}: assign both effect host and frozen appearance to enable visuals.");
		this.SubscribeUntilExit(Statuses, s => s.BuffsChanged += Sync, s => s.BuffsChanged -= Sync);
		this.SubscribeUntilExit(Health, h => h.Died += Sync, h => h.Died -= Sync);
		Sync();
	}

	private void Sync()
	{
		bool frozen = IsFrozen;
		if (_frozen != frozen)
		{
			_frozen = frozen;
			Show(this, Appearance, frozen);
		}
		bool hardLock = false;
		foreach (var hold in AdditionalHolds)
		{
			if (hold?.Condition == null) continue;
			bool active = !Health.IsDead && Statuses.HasCondition(hold.Condition);
			if (active ? _activeHolds.Add(hold) : _activeHolds.Remove(hold))
				Show(hold, hold.Appearance, active, immediate: hold.HardLock);
			hardLock |= active && hold.HardLock;
		}
		SetHolding(frozen || _activeHolds.Count > 0, hardLock);
	}

	private void SetHolding(bool holding, bool hardLock = false)
	{
		ActionGate.SetStatusLock(this, holding, hardLock);
		if (_holding == holding) return;
		_holding = holding;
		if (holding) _animationProcessMode = Animation.ProcessMode;
		Animation.ProcessMode = holding ? ProcessModeEnum.Disabled : _animationProcessMode;
	}

	private void Show(object owner, WorldEffectDefinition effect, bool active, bool immediate = false)
	{
		if (effect != null && IsInstanceValid(Effects) && Effects.IsInsideTree())
			Effects.SetSustained(owner, effect, active, 0, immediate: immediate);
	}

	public override void _ExitTree()
	{
		if (IsInstanceValid(Statuses) && Statuses.IsInsideTree()) Statuses.SetPersistentStatus(Condition, this, false);
		if (!_holding) return;
		SetHolding(false);
		if (_frozen) Show(this, Appearance, false, immediate: true);
		foreach (var hold in _activeHolds) Show(hold, hold.Appearance, false, immediate: true);
		_activeHolds.Clear();
		_frozen = false;
	}
}
