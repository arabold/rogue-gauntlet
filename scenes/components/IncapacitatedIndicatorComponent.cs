using Godot;

/// <summary>
/// Shows the overhead incapacitated look (the dazed halo) while the actor is alive and staggered for at least
/// <see cref="MinStaggerDuration"/>, confused, forgetful, or stunned without a look of its own. Frost, goo, webs, stone and paralysis
/// all share it: a stun whose condition has a look on <see cref="HeldStatus"/> shows that look instead, and any other
/// stun shows this one.
/// </summary>
[GlobalClass]
public partial class IncapacitatedIndicatorComponent : Node
{
	[Export] public BuffController Statuses { get; set; }
	[Export] public ActorActionGateComponent ActionGate { get; set; }
	[Export] public HealthComponent Health { get; set; }
	/// <summary>The looks that replace the indicator during a stun; unassigned, every stun shows the indicator.</summary>
	[Export] public FrozenStatusComponent HeldStatus { get; set; }
	[Export] public WorldEffectHost Effects { get; set; }
	[Export] public WorldEffectDefinition Appearance { get; set; }
	/// <summary>Shorter staggers are a flinch, not a daze, and show nothing.</summary>
	[Export(PropertyHint.Range, "0,2,0.05")] public float MinStaggerDuration { get; set; } = 0.35f;

	private bool _longStagger;
	private bool _shown;

	public override void _Ready()
	{
		if (Statuses == null || ActionGate == null || Health == null || Effects == null || Appearance == null)
		{
			GD.PushError($"{Name}: the incapacitated indicator requires assigned status, action gate, health, effect host and appearance.");
			return;
		}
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
		_longStagger = ActionGate.IsStaggered && ActionGate.StaggerRemaining >= MinStaggerDuration;
		Sync();
	}

	private void OnStaggerStarted(float duration)
	{
		_longStagger = duration >= MinStaggerDuration;
		Sync();
	}

	private void OnStaggerEnded()
	{
		_longStagger = false;
		Sync();
	}

	/// <summary>
	/// Reads the live statuses, never <see cref="HeldStatus"/>'s cached looks, so it does not matter which of the two
	/// components hears <see cref="BuffController.BuffsChanged"/> first.
	/// </summary>
	private void Sync()
	{
		bool shown = !Health.IsDead && ((ActionGate.IsStaggered && _longStagger)
			|| Statuses.HasState(ActorState.Confused) || Statuses.HasState(ActorState.Forgetful)
			|| (Statuses.HasState(ActorState.Stunned) && HeldStatus?.ShowsHeldLook != true));
		if (shown == _shown) return;
		_shown = shown;
		Show(shown);
	}

	private void Show(bool active, bool immediate = false)
	{
		if (IsInstanceValid(Effects) && Effects.IsInsideTree())
			Effects.SetSustained(this, Appearance, active, 0, immediate: immediate);
	}

	public override void _ExitTree()
	{
		_longStagger = false;
		if (!_shown) return;
		_shown = false;
		Show(false, immediate: true);
	}
}
