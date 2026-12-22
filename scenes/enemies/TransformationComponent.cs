using Godot;

/// <summary>
/// Changes a living boss's model when it enters its second health phase. The body rises off the floor and comes apart in
/// the shedding effect, the new form condenses out of it with its wings folded, and spreads them as it sinks back down.
/// </summary>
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
	[Export] public WorldEffectHost Effects { get; set; }
	/// <summary>
	/// Hides the change: dissolves the old form until <see cref="SwapTime"/> and condenses the new one after it. Its length is
	/// set so that its surface envelope peaks at the swap.
	/// </summary>
	[Export] public WorldEffectDefinition Shedding { get; set; }
	/// <summary>Optional burst as the wings snap open.</summary>
	[Export] public WorldEffectDefinition Spreading { get; set; }
	/// <summary>Optional wings, folded while the new form condenses.</summary>
	[Export] public WingFoldModifier Wings { get; set; }
	/// <summary>Clip both forms share: the old one plays it up to <see cref="SwapPose"/>, the new one from there on.</summary>
	[Export] public StringName Clip { get; set; } = "Cast";
	[Export(PropertyHint.Range, "0,1,0.01")] public float SwapPose { get; set; } = .4f;
	[Export(PropertyHint.Range, "0.05,3,0.05,suffix:s")] public float SwapTime { get; set; } = .8f;
	[Export(PropertyHint.Range, "0.05,3,0.05,suffix:s")] public float RecoveryTime { get; set; } = 1.65f;
	/// <summary>Seconds after the swap at which the wings start to open, and how long they take.</summary>
	[Export(PropertyHint.Range, "0,3,0.05,suffix:s")] public float SpreadDelay { get; set; } = .45f;
	[Export(PropertyHint.Range, "0.05,3,0.05,suffix:s")] public float SpreadTime { get; set; } = .85f;
	/// <summary>How high the body hovers while it changes.</summary>
	[Export(PropertyHint.Range, "0,2,0.05,suffix:m")] public float HoverHeight { get; set; } = .5f;
	/// <summary>Size at which the new form condenses, before it grows to its own.</summary>
	[Export(PropertyHint.Range, "0.5,1,0.01")] public float CondensedScale { get; set; } = .86f;

	public bool IsTransforming { get; private set; }
	public bool HasTransformed { get; private set; }
	private bool _wasInvulnerable;
	private bool _spreading;
	private double _elapsed;
	private float _initialHeight, _transformedHeight;
	private Vector3 _transformedScale;
	private HealthComponent _health;

	public override void _Ready()
	{
		SetPhysicsProcess(false);
		_health = Phases?.Health;
		if (_health == null || HurtBox == null || ActionGate == null || CombatAnimation == null || AnimationTree == null
			|| InitialModel == null || TransformedModel == null || TransformedAnimations == null || Effects == null || Shedding == null)
		{
			GD.PushError($"{Name}: bind the health phase, combat components, both models, transformed animations and the shedding effect.");
			return;
		}
		if (_health.DeathGuard != null)
		{
			GD.PushError($"{Name}: transformation needs to own this actor's lethal-hit guard.");
			return;
		}

		_initialHeight = InitialModel.Position.Y;
		_transformedHeight = TransformedModel.Position.Y;
		_transformedScale = TransformedModel.Scale;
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
		CombatAnimation.BeginPose(this, Clip, .12);
		Effects.PlayBurstConfigured(Shedding, Seed, PeakAtSwap);
		_elapsed = 0;
		SetPhysicsProcess(true);
	}

	private bool PeakAtSwap(WorldEffectInstance shedding)
	{
		if (shedding.SurfaceEnvelope is not { } curve) return true;
		var peak = Vector2.Zero;
		for (int i = 0; i < curve.PointCount; i++)
			if (curve.GetPointPosition(i) is var point && point.Y > peak.Y) peak = point;
		if (peak.X > 0) shedding.Duration = SwapTime / peak.X;
		return true;
	}

	private uint Seed => (uint)(GetInstanceId() & 0xffffffff);

	public override void _PhysicsProcess(double delta)
	{
		_elapsed += delta;
		if (!HasTransformed && _elapsed >= SwapTime) Swap();
		if (_elapsed >= SwapTime + RecoveryTime)
		{
			EndTransformation();
			return;
		}
		Pose();
	}

	private void Swap()
	{
		// Both rigs provide the same state and attack clip names.
		CombatAnimation.EndPose(this);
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
		CombatAnimation.BeginPose(this, Clip);
		HasTransformed = true;
		_health.Heal(_health.MaxHealth);
		if (CombatTrace.Enabled) CombatTrace.Write(_health.GetParent(), "enemy.transformed", ("health", _health.CurrentHealth));
	}

	/// <summary>Poses the visible form at this moment of the change; gameplay only reads the timing above.</summary>
	private void Pose()
	{
		float sinceSwap = (float)_elapsed - SwapTime;
		float progress = HasTransformed
			? Mathf.Lerp(SwapPose, 1, Mathf.Clamp(sinceSwap / RecoveryTime, 0, 1))
			: SwapPose * Mathf.SmoothStep(0, 1, (float)_elapsed / SwapTime);
		CombatAnimation.SamplePose(this, progress * CombatAnimation.PoseLength(this));
		if (!HasTransformed)
		{
			float rise = HoverHeight * Mathf.SmoothStep(.15f, 1, (float)_elapsed / SwapTime);
			InitialModel.Position = InitialModel.Position with { Y = _initialHeight + rise };
			return;
		}

		float spread = Mathf.Clamp((sinceSwap - SpreadDelay) / SpreadTime, 0, 1);
		if (Wings != null) Wings.Fold = 1 - Overshoot(spread);
		if (!_spreading && spread > .15f)
		{
			_spreading = true;
			if (Spreading != null) Effects.PlayBurst(Spreading, Seed);
		}
		// The wings catch the body: it stays up until they open, then settles onto its feet.
		float sink = Mathf.SmoothStep(SpreadDelay + SpreadTime * .5f, RecoveryTime * .92f, sinceSwap);
		TransformedModel.Position = TransformedModel.Position with { Y = _transformedHeight + HoverHeight * (1 - sink) };
		TransformedModel.Scale = _transformedScale * Mathf.Lerp(CondensedScale, 1, Overshoot(Mathf.Clamp(sinceSwap / (SpreadDelay + SpreadTime), 0, 1)));
	}

	/// <summary>Eases in, swings about a tenth past 1 and settles.</summary>
	private static float Overshoot(float t)
	{
		const float swing = 1.9f;
		float eased = t * t * (3 - 2 * t);
		float back = eased - 1;
		return 1 + (swing + 1) * back * back * back + swing * back * back;
	}

	private void EndTransformation()
	{
		IsTransforming = false;
		SetPhysicsProcess(false);
		if (IsInstanceValid(InitialModel)) InitialModel.Position = InitialModel.Position with { Y = _initialHeight };
		if (IsInstanceValid(TransformedModel))
		{
			TransformedModel.Position = TransformedModel.Position with { Y = _transformedHeight };
			TransformedModel.Scale = _transformedScale;
		}
		if (IsInstanceValid(Wings)) Wings.Fold = 0;
		if (IsInstanceValid(CombatAnimation)) CombatAnimation.EndPose(this);
		if (IsInstanceValid(ActionGate)) ActionGate.SetStatusLock(this, false);
		if (IsInstanceValid(HurtBox)) HurtBox.Invulnerable = _wasInvulnerable;
	}

	public override void _ExitTree()
	{
		if (IsInstanceValid(_health) && _health.DeathGuard == this) _health.DeathGuard = null;
		if (IsTransforming) EndTransformation();
	}
}
