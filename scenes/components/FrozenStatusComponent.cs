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
	/// <summary>Further holds this component drives besides frost, such as the hero's goo, web, stone and paralysis.</summary>
	[Export] public Godot.Collections.Array<HeldStatusProfile> AdditionalHolds { get; set; } = [];
	/// <summary>Frost first, then the additional holds, snapshotted at ready so syncs never walk Godot collections.</summary>
	private HeldStatusProfile[] _holds = [];
	private readonly System.Collections.Generic.HashSet<HeldStatusProfile> _activeHolds = [];
	private bool _holding;
	private bool _hardLock;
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
		_holds = [new HeldStatusProfile { Condition = Condition, Appearance = Appearance }, .. System.Linq.Enumerable.Where(AdditionalHolds, hold => hold?.Condition != null)];
		this.SubscribeUntilExit(Statuses, s => s.BuffsChanged += Sync, s => s.BuffsChanged -= Sync);
		this.SubscribeUntilExit(Health, h => h.Died += Sync, h => h.Died -= Sync);
		Sync();
	}

	private void Sync()
	{
		bool hardLock = false;
		foreach (var hold in _holds)
		{
			bool active = !Health.IsDead && Statuses.HasCondition(hold.Condition);
			if (active ? _activeHolds.Add(hold) : _activeHolds.Remove(hold))
				Show(hold, active, immediate: hold.HardLock);
			hardLock |= active && hold.HardLock;
		}
		SetHolding(_activeHolds.Count > 0, hardLock);
	}

	private void SetHolding(bool holding, bool hardLock)
	{
		if (_holding == holding && _hardLock == hardLock) return;
		ActionGate.SetStatusLock(this, holding, hardLock);
		_hardLock = hardLock;
		if (_holding == holding) return;
		_holding = holding;
		if (holding) _animationProcessMode = Animation.ProcessMode;
		Animation.ProcessMode = holding ? ProcessModeEnum.Disabled : _animationProcessMode;
	}

	private void Show(HeldStatusProfile hold, bool active, bool immediate = false)
	{
		if (hold.Appearance != null && IsInstanceValid(Effects) && Effects.IsInsideTree())
			Effects.SetSustained(hold, hold.Appearance, active, 0, immediate: immediate);
	}

	public override void _ExitTree()
	{
		if (IsInstanceValid(Statuses) && Statuses.IsInsideTree()) Statuses.SetPersistentStatus(Condition, this, false);
		if (!_holding) return;
		SetHolding(false, false);
		foreach (var hold in _activeHolds) Show(hold, false, immediate: true);
		_activeHolds.Clear();
	}
}
