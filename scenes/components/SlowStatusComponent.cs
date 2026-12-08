using Godot;

/// <summary>
/// Maps the Slowed state to the actor's movement without blocking actions, and shows the optional appearance while it
/// lasts. Leave the effects host or appearance unassigned to show nothing.
/// </summary>
public partial class SlowStatusComponent : Node
{
	[Export] public BuffController Statuses { get; set; }
	[Export] public MovementComponent Movement { get; set; }
	[Export] public HealthComponent Health { get; set; }
	/// <summary>The look the debug toggle holds.</summary>
	[Export] public StatusCondition Condition { get; set; }
	/// <summary>The share of its speed a slowed actor keeps: half.</summary>
	[Export(PropertyHint.Range, "0.05,1,0.05")] public float SpeedFactor { get; set; } = .5f;
	[Export] public WorldEffectHost Effects { get; set; }
	[Export] public WorldEffectDefinition Appearance { get; set; }
	private bool _shown;
	public bool IsSlowed => Health?.IsDead != true && Statuses?.HasState(ActorState.Slowed) == true;
	/// <summary>Toggle this component's own slow (the debug menu's) without removing ones that hits set.</summary>
	public void SetSlowed(bool enabled) => Statuses?.HoldState(ActorState.Slowed, Condition, this, enabled);
	public override void _Ready()
	{
		if (Statuses == null || Movement == null || Health == null || !float.IsFinite(SpeedFactor) || SpeedFactor <= 0 || SpeedFactor > 1)
		{ GD.PushError($"{Name}: slow status needs a speed factor, status, movement and health."); return; }
		if ((Effects == null) != (Appearance == null)) GD.PushWarning($"{Name}: assign both effects and appearance to show the slow.");
		this.SubscribeUntilExit(Statuses, status => status.BuffsChanged += Sync, status => status.BuffsChanged -= Sync);
		this.SubscribeUntilExit(Health, health => health.Died += Sync, health => health.Died -= Sync);
		Sync();
	}
	private void Sync()
	{
		bool slowed = IsSlowed;
		Movement.SetStatusSpeedFactor(this, slowed ? SpeedFactor : 1);
		if (Effects == null || Appearance == null || _shown == slowed) return;
		if (Effects.SetSustained(this, Appearance, slowed, 0) != WorldEffectResult.Rejected) _shown = slowed;
	}
	public override void _ExitTree()
	{
		if (IsInstanceValid(Statuses) && Statuses.IsInsideTree()) Statuses.RemoveStatuses(this);
		if (IsInstanceValid(Movement)) Movement.SetStatusSpeedFactor(this, 1);
		if (_shown && IsInstanceValid(Effects) && Effects.IsInsideTree()) Effects.SetSustained(this, Appearance, false, 0, immediate: true);
		_shown = false;
	}
}
