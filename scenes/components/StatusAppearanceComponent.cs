using Godot;

/// <summary>
/// Connects one look to a sustained visual while the actor lives (burning, iron and stone skin); the debug toggle shows
/// the look alone.
/// </summary>
public partial class StatusAppearanceComponent : Node
{
	[Export] public BuffController Statuses { get; set; }
	[Export] public StatusCondition Condition { get; set; }
	[Export] public WorldEffectHost Host { get; set; }
	[Export] public WorldEffectDefinition Effect { get; set; }
	public bool IsActive => Statuses?.Health?.IsDead != true && Statuses?.HasCondition(Condition) == true;
	private bool _shown;

	public override void _Ready()
	{
		if (Statuses == null || Condition == null)
		{ GD.PushError($"{Name}: assign the actor's status controller and condition."); return; }
		if ((Host == null) != (Effect == null)) GD.PushWarning($"{Name}: assign both effect host and appearance to enable visuals.");
		this.SubscribeUntilExit(Statuses, s => s.BuffsChanged += Sync, s => s.BuffsChanged -= Sync);
		if (Statuses.Health != null) this.SubscribeUntilExit(Statuses.Health, h => h.Died += Sync, h => h.Died -= Sync);
		if (Host != null && !Host.IsNodeReady()) this.SubscribeUntilExit(Host, h => h.Ready += Sync, h => h.Ready -= Sync);
		Sync();
	}

	private void Sync()
	{
		bool active = IsActive;
		if (Host == null || Effect == null || !Host.IsNodeReady() || _shown == active) return;
		if (Host.SetSustained(this, Effect, active, 0, immediate: active && Statuses.IsRestoring) != WorldEffectResult.Rejected) _shown = active;
	}

	/// <summary>Toggle this component's own look without disturbing other sources of it.</summary>
	public void SetActive(bool active) => Statuses?.HoldLook(Condition, this, active);

	public override void _ExitTree()
	{
		if (IsInstanceValid(Statuses) && Statuses.IsInsideTree()) Statuses.RemoveStatuses(this);
		if (_shown && IsInstanceValid(Host) && Host.IsInsideTree()) Host.SetSustained(this, Effect, false, 0, immediate: true);
		_shown = false;
	}
}
