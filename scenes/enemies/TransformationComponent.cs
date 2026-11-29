using Godot;

/// <summary>Changes a living boss's model under cover of smoke when it enters its second health phase.</summary>
[GlobalClass]
public partial class TransformationComponent : Node, IDeathGuard
{
	[Export] public HealthPhaseComponent Phases { get; set; }
	[Export] public HurtBoxComponent HurtBox { get; set; }
	[Export] public ActorActionGateComponent ActionGate { get; set; }
	[Export] public CombatAnimationComponent CombatAnimation { get; set; }
	[Export] public AnimationTree AnimationTree { get; set; }
	[Export] public Node3D InitialModel { get; set; }
	[Export] public Node3D TransformedModel { get; set; }
	[Export] public AnimationPlayer TransformedAnimations { get; set; }
	[Export] public GpuParticles3D Smoke { get; set; }
	[Export(PropertyHint.Range, "0.05,3,0.05,suffix:s")] public float SwapTime { get; set; } = .45f;
	[Export(PropertyHint.Range, "0.05,3,0.05,suffix:s")] public float RecoveryTime { get; set; } = .4f;

	public bool IsTransforming { get; private set; }
	public bool HasTransformed { get; private set; }
	private bool _wasInvulnerable;
	private double _remaining;
	private HealthComponent _health;

	public override void _Ready()
	{
		SetPhysicsProcess(false);
		_health = Phases?.Health;
		if (_health == null || HurtBox == null || ActionGate == null || CombatAnimation == null || AnimationTree == null
			|| InitialModel == null || TransformedModel == null || TransformedAnimations == null || Smoke == null)
		{
			GD.PushError($"{Name}: bind the health phase, combat components, both models, transformed animations and smoke.");
			return;
		}
		if (_health.DeathGuard != null)
		{
			GD.PushError($"{Name}: transformation needs to own this actor's lethal-hit guard.");
			return;
		}

		ProcessPhysicsPriority = CombatPhysics.Defense;
		_health.DeathGuard = this;
		this.SubscribeUntilExit(Phases, p => p.PhaseChanged += OnPhaseChanged, p => p.PhaseChanged -= OnPhaseChanged);
		if (Phases.CurrentPhase > 0) OnPhaseChanged(0, Phases.CurrentPhase);
	}

	// A lethal hit in the human form still crosses the phase threshold. Unfiltered damage cannot kill during the reveal.
	public bool TryCatchLethalBlow() => IsTransforming || !HasTransformed;

	private void OnPhaseChanged(int previous, int current)
	{
		if (current < 1 || IsTransforming || HasTransformed) return;
		IsTransforming = true;
		_wasInvulnerable = HurtBox.Invulnerable;
		HurtBox.Invulnerable = true;
		ActionGate.SetStatusLock(this, true);
		ActionGate.CancelCurrent(ActionInterruptReason.Invalidated);
		Smoke.Restart();
		Smoke.Emitting = true;
		_remaining = SwapTime;
		SetPhysicsProcess(true);
	}

	public override void _PhysicsProcess(double delta)
	{
		_remaining -= delta;
		if (_remaining > 0) return;
		if (HasTransformed)
		{
			EndTransformation();
			return;
		}

		// The old clip was canceled before the swap. Both rigs provide the same state and attack clip names.
		bool active = AnimationTree.Active;
		AnimationTree.Active = false;
		AnimationTree.RootNode = AnimationTree.GetPathTo(TransformedModel);
		AnimationTree.AnimPlayer = AnimationTree.GetPathTo(TransformedAnimations);
		CombatAnimation.AnimationPlayerPath = CombatAnimation.GetPathTo(TransformedAnimations);
		InitialModel.Hide();
		TransformedModel.Show();
		AnimationTree.Active = active;
		if (active && AnimationTree.Get("parameters/playback").AsGodotObject() is AnimationNodeStateMachinePlayback playback)
			playback.Start(CombatAnimation.ReturnState);
		HasTransformed = true;
		_health.Heal(_health.MaxHealth);
		_remaining += RecoveryTime;
		if (CombatTrace.Enabled) CombatTrace.Write(_health.GetParent(), "enemy.transformed", ("health", _health.CurrentHealth));
	}

	private void EndTransformation()
	{
		IsTransforming = false;
		SetPhysicsProcess(false);
		if (IsInstanceValid(ActionGate)) ActionGate.SetStatusLock(this, false);
		if (IsInstanceValid(HurtBox)) HurtBox.Invulnerable = _wasInvulnerable;
	}

	public override void _ExitTree()
	{
		if (IsInstanceValid(_health) && _health.DeathGuard == this) _health.DeathGuard = null;
		if (IsTransforming) EndTransformation();
	}
}