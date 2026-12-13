using Godot;

/// <summary>
/// Maps the movement states to the actor's speed without blocking actions: Slowed keeps <see cref="SpeedFactor"/> of it,
/// Rooted none (<see cref="MovementComponent.IsRooted"/>: no walking or dodging, while turning, attacks, guards and
/// items still work). Each shows its optional appearance while it lasts; leave the effects host or an appearance
/// unassigned to show nothing for it.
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
	/// <summary>Shown while the actor is Rooted, in place of <see cref="Appearance"/>.</summary>
	[Export] public WorldEffectDefinition RootedAppearance { get; set; }
	private WorldEffectDefinition _shown;
	private bool IsAlive => Health?.IsDead != true;
	public bool IsSlowed => IsAlive && Statuses?.HasState(ActorState.Slowed) == true;
	public bool IsRooted => IsAlive && Statuses?.HasState(ActorState.Rooted) == true;
	/// <summary>Toggle this component's own slow (the debug menu's) without removing ones that hits set.</summary>
	public void SetSlowed(bool enabled) => Statuses?.HoldState(ActorState.Slowed, Condition, this, enabled);
	public override void _Ready()
	{
		if (Statuses == null || Movement == null || Health == null || !float.IsFinite(SpeedFactor) || SpeedFactor <= 0 || SpeedFactor > 1)
		{ GD.PushError($"{Name}: slow status needs a speed factor, status, movement and health."); return; }
		if (Effects == null && (Appearance != null || RootedAppearance != null)) GD.PushWarning($"{Name}: assign the effects host to show the slow and the root.");
		this.SubscribeUntilExit(Statuses, status => status.BuffsChanged += Sync, status => status.BuffsChanged -= Sync);
		this.SubscribeUntilExit(Health, health => health.Died += Sync, health => health.Died -= Sync);
		Sync();
	}
	private void Sync()
	{
		bool rooted = IsRooted, slowed = IsSlowed;
		Movement.SetStatusSpeedFactor(this, rooted ? 0 : slowed ? SpeedFactor : 1);
		Show(rooted ? RootedAppearance : slowed ? Appearance : null);
	}
	/// <summary>Swap the sustained look for <paramref name="appearance"/>, or end it for null; a root hides the slow's.</summary>
	private void Show(WorldEffectDefinition appearance)
	{
		if (Effects == null || _shown == appearance) return;
		if (_shown != null && Effects.SetSustained(this, _shown, false, 0) == WorldEffectResult.Rejected) return;
		_shown = null;
		if (appearance != null && Effects.SetSustained(this, appearance, true, 0) != WorldEffectResult.Rejected) _shown = appearance;
	}
	public override void _ExitTree()
	{
		if (IsInstanceValid(Statuses) && Statuses.IsInsideTree()) Statuses.RemoveStatuses(this);
		if (IsInstanceValid(Movement)) Movement.SetStatusSpeedFactor(this, 1);
		if (_shown != null && IsInstanceValid(Effects) && Effects.IsInsideTree()) Effects.SetSustained(this, _shown, false, 0, immediate: true);
		_shown = null;
	}
}