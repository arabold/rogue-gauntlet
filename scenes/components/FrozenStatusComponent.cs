using Godot;

/// <summary>
/// Connects the Stunned state to actor control and pose, and each look of it (frozen, webbed, petrified, paralyzed,
/// goo-bound) to its appearance on the shared visual host. The pose holds by disabling the
/// animation tree's processing, not its <c>Active</c> flag: reactivating a tree restarts its state machine from
/// <c>Start</c>, which would replay a monster's spawn clip on thaw. A stun without a look here shows the actor's
/// <see cref="IncapacitatedIndicatorComponent"/> instead.
/// </summary>
public partial class FrozenStatusComponent : Node
{
	[Export] public BuffController Statuses { get; set; }
	/// <summary>The frozen look: its appearance, and the look the debug toggle holds.</summary>
	[Export] public StatusCondition Condition { get; set; }
	[Export] public ActorActionGateComponent ActionGate { get; set; }
	[Export] public AnimationTree Animation { get; set; }
	[Export] public WorldEffectHost Effects { get; set; }
	[Export] public WorldEffectDefinition Appearance { get; set; }
	[Export] public HealthComponent Health { get; set; }
	/// <summary>Further looks of a stun this component shows besides frost, such as the hero's goo, web, stone and paralysis.</summary>
	[Export] public Godot.Collections.Array<HeldStatusProfile> AdditionalHolds { get; set; } = [];
	/// <summary>
	/// Frost first, then the additional holds, snapshotted on entering the tree so syncs never walk Godot collections and
	/// a sibling may ask <see cref="ShowsHeldLook"/> in its own <c>_Ready</c>.
	/// </summary>
	private HeldStatusProfile[] _holds = [];
	private readonly System.Collections.Generic.HashSet<HeldStatusProfile> _activeHolds = [];
	private bool _holding;
	private ProcessModeEnum _animationProcessMode;
	public bool IsFrozen => Health?.IsDead != true && Statuses?.HasState(ActorState.Stunned) == true;
	/// <summary>Whether the actor is stunned and one of this component's looks (frost, goo, web, stone, paralysis) shows it.</summary>
	public bool ShowsHeldLook
	{
		get
		{
			if (Statuses == null || Health?.IsDead != false || !Statuses.HasState(ActorState.Stunned)) return false;
			foreach (var hold in _holds) if (Statuses.HasCondition(hold.Condition)) return true;
			return false;
		}
	}
	/// <summary>Toggle this component's own frozen stun (the debug menu's) without removing ones that spells set.</summary>
	public void SetFrozen(bool frozen) => Statuses?.HoldState(ActorState.Stunned, Condition, this, frozen);

	public override void _EnterTree() =>
		_holds = Condition == null ? [] : [new HeldStatusProfile { Condition = Condition, Appearance = Appearance }, .. System.Linq.Enumerable.Where(AdditionalHolds, hold => hold?.Condition != null)];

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
		bool stunned = !Health.IsDead && Statuses.HasState(ActorState.Stunned);
		foreach (var hold in _holds)
		{
			bool active = stunned && Statuses.HasCondition(hold.Condition);
			if (active ? _activeHolds.Add(hold) : _activeHolds.Remove(hold)) Show(hold, active);
		}
		SetHolding(stunned);
	}

	private void SetHolding(bool holding)
	{
		if (_holding == holding) return;
		_holding = holding;
		if (holding) _animationProcessMode = Animation.ProcessMode;
		Animation.ProcessMode = holding ? ProcessModeEnum.Disabled : _animationProcessMode;
		ActionGate.SetStatusLock(this, holding);
	}

	private void Show(HeldStatusProfile hold, bool active, bool immediate = false)
	{
		if (hold.Appearance != null && IsInstanceValid(Effects) && Effects.IsInsideTree())
			Effects.SetSustained(hold, hold.Appearance, active, 0,
				active && hold.Condition == Condition ? ConfigureFrost : null, immediate, () => Statuses.SecondsLeft(hold.Condition));
	}

	/// <summary>The activation owns the tier, so a change of weapon cannot change a freeze in progress.</summary>
	private bool ConfigureFrost(WorldEffectInstance effect)
	{
		if (effect is FrozenEffect frost)
			foreach (var buff in Statuses.ActiveBuffs)
				if (buff.Effect.Look == Condition) frost.ConfigureLevel(buff.Level);
		return true;
	}

	public override void _ExitTree()
	{
		if (IsInstanceValid(Statuses) && Statuses.IsInsideTree()) Statuses.RemoveStatuses(this);
		if (!_holding) return;
		SetHolding(false);
		foreach (var hold in _activeHolds) Show(hold, false, immediate: true);
		_activeHolds.Clear();
	}
}