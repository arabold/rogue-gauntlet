using Godot;

/// <summary>
/// Connects the Stunned state to actor control and pose, and each look of it (frozen, webbed, petrified, paralyzed,
/// goo-bound) to its appearance on the shared visual host. The pose holds by disabling the
/// animation tree's processing, not its <c>Active</c> flag: reactivating a tree restarts its state machine from
/// <c>Start</c>, which would replay a monster's spawn clip on thaw.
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
	/// <summary>Overhead rotating ring shown while staggered/dazed, confused, or stunned without a dedicated surface look.</summary>
	[Export] public WorldEffectDefinition IncapacitatedAppearance { get; set; }
	[Export(PropertyHint.Range, "0,2,0.05")] public float MinStaggerDurationForIndicator { get; set; } = 0.35f;
	[Export] public HealthComponent Health { get; set; }
	/// <summary>Further looks of a stun this component shows besides frost, such as the hero's goo, web, stone and paralysis.</summary>
	[Export] public Godot.Collections.Array<HeldStatusProfile> AdditionalHolds { get; set; } = [];
	/// <summary>Frost first, then the additional holds, snapshotted at ready so syncs never walk Godot collections.</summary>
	private HeldStatusProfile[] _holds = [];
	private readonly System.Collections.Generic.HashSet<HeldStatusProfile> _activeHolds = [];
	private readonly object _incapacitatedToken = new();
	private bool _holding;
	private bool _staggerShowsIndicator;
	private bool _incapacitatedShown;
	private ProcessModeEnum _animationProcessMode;
	public bool IsFrozen => Health?.IsDead != true && Statuses?.HasState(ActorState.Stunned) == true;
	/// <summary>Toggle this component's own frozen stun (the debug menu's) without removing ones that spells set.</summary>
	public void SetFrozen(bool frozen) => Statuses?.HoldState(ActorState.Stunned, Condition, this, frozen);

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
		this.SubscribeUntilExit(ActionGate, g =>
		{
			g.StaggerStarted += OnStaggerStarted;
			g.StaggerEnded += OnStaggerEnded;
		}, g =>
		{
			g.StaggerStarted -= OnStaggerStarted;
			g.StaggerEnded -= OnStaggerEnded;
		});
		_staggerShowsIndicator = ActionGate.IsStaggered && ActionGate.StaggerRemaining >= MinStaggerDurationForIndicator;
		Sync();
	}

	private void OnStaggerStarted(float duration)
	{
		_staggerShowsIndicator = duration >= MinStaggerDurationForIndicator;
		Sync();
	}

	private void OnStaggerEnded()
	{
		_staggerShowsIndicator = false;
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
		bool incapacitated = !Health.IsDead && ((ActionGate.IsStaggered && _staggerShowsIndicator)
			|| Statuses.HasState(ActorState.Confused) || (stunned && _activeHolds.Count == 0));
		if (incapacitated != _incapacitatedShown)
		{
			_incapacitatedShown = incapacitated;
			ShowIncapacitated(incapacitated);
		}
	}

	private void ShowIncapacitated(bool active, bool immediate = false)
	{
		if (IncapacitatedAppearance != null && IsInstanceValid(Effects) && Effects.IsInsideTree())
			Effects.SetSustained(_incapacitatedToken, IncapacitatedAppearance, active, 0, immediate: immediate);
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
			Effects.SetSustained(hold, hold.Appearance, active, 0, immediate: immediate);
	}

	public override void _ExitTree()
	{
		if (IsInstanceValid(Statuses) && Statuses.IsInsideTree()) Statuses.RemoveStatuses(this);
		if (_incapacitatedShown)
		{
			_incapacitatedShown = false;
			ShowIncapacitated(false, immediate: true);
		}
		_staggerShowsIndicator = false;
		if (!_holding) return;
		SetHolding(false);
		foreach (var hold in _activeHolds) Show(hold, false, immediate: true);
		_activeHolds.Clear();
	}
}