using System;
using Godot;

/// <summary>
/// One activation of a <see cref="LastingEffect"/> on its target: its clock, its ticks, the hit that lit it and who set
/// it. The entry is a shared definition; everything one application changes lives here.
/// </summary>
public partial class ActiveBuff : Node
{
	public IBuffTarget Target { get; private set; }
	public LastingEffect Effect { get; private set; }
	public object Source { get; private set; }
	public double RemainingDuration { get; private set; }
	public double TickProgress => _tickAccumulator;
	/// <summary>The hit that set it, before armor; a burn deals its share of it (<see cref="HealthOverTime.HitShare"/>). 0 for none.</summary>
	public float Hit { get; private set; }
	/// <summary>Level that applied the current effect, used by its appearance. Untiered effects use the base look.</summary>
	public int Level { get; private set; }
	/// <summary>Who set it and deals its ticks while it lives; null for none (a potion, a restored save).</summary>
	public Node Origin { get; private set; }
	/// <summary>What its ticks are credited to, also once <see cref="Origin"/> is gone or the run was loaded.</summary>
	public DamageCredit Credit { get; private set; }
	/// <summary>The faction its ticks strike as: the setter's, the environment's for none.</summary>
	public DamageSourceFlags Faction { get; private set; } = DamageSourceFlags.Environment;

	/// <summary>A non-positive duration means the activation lasts until it is explicitly removed.</summary>
	public bool IsPermanent => _isPermanent;
	public bool IsExpired => !IsPermanent && RemainingDuration <= 0;

	/// <summary>What the effect keeps for this one activation, such as a ward's remaining pool; entries themselves are shared.</summary>
	public object State { get; set; }

	private double _tickAccumulator = 0;
	private const double TickTolerance = 1e-6;
	private bool _removed;
	private bool _isPermanent;

	public override void _Ready() => UpdateProcessing();

	/// <summary>
	/// Starts <paramref name="effect"/> on <paramref name="target"/> for its seconds at the context's level and dose, owned by
	/// <paramref name="source"/>; a <paramref name="hold"/> lasts until its source removes it.
	/// </summary>
	public void Initialize(IBuffTarget target, LastingEffect effect, in EffectContext context = default, object source = null,
		bool hold = false)
	{
		Target = target;
		Effect = effect;
		Source = source;
		float seconds = hold ? 0 : effect.AmountFor(in context);
		_isPermanent = seconds <= 0;
		RemainingDuration = seconds;
		Take(in context);
		Effect.OnApply(this);
	}

	/// <summary>Restarts the clock: <paramref name="duration"/> seconds, or held on for 0.</summary>
	public void Refresh(float duration)
	{
		_isPermanent = duration <= 0;
		RemainingDuration = duration;
		if (IsInsideTree()) UpdateProcessing();
	}

	/// <summary>Spends the effect early, as a ward broken by hits: its controller removes it on its next tick.</summary>
	public void Expire()
	{
		_isPermanent = false;
		RemainingDuration = 0;
	}

	/// <summary>
	/// Takes in a repeat of its look: it lasts at least the repeat's seconds and keeps the stronger of the two entries
	/// (<see cref="LastingEffect.Strength"/>), so a weaker repeat never shortens or cools it.
	/// </summary>
	public void Reapply(LastingEffect effect, in EffectContext context)
	{
		float seconds = effect.AmountFor(in context);
		if (!IsPermanent && seconds > RemainingDuration) Refresh(seconds);
		if (effect.Strength(context.Hit) < Effect.Strength(Hit)) return;
		if (!ReferenceEquals(effect, Effect))
		{
			Effect.OnRemove(this);
			Effect = effect;
			Effect.OnApply(this);
			if (IsInsideTree()) UpdateProcessing();
		}
		Take(in context);
	}

	private void Take(in EffectContext context)
	{
		Hit = context.Hit;
		Level = context.Level;
		Origin = context.Origin;
		Credit = context.Credit;
		Faction = context.Faction != DamageSourceFlags.None ? context.Faction : DamageSourceFlags.Environment;
	}

	/// <summary>Restore a prevalidated clock without replaying periodic ticks.</summary>
	public void RestoreClock(double remaining, double tickProgress)
	{
		RemainingDuration = remaining;
		_isPermanent = remaining <= 0;
		_tickAccumulator = tickProgress;
	}

	/// <summary>Lands one tick of <paramref name="amount"/> on the target like any hit (<see cref="HealthEffect.Strike"/>).</summary>
	public void Strike(float amount, DamageElement element)
	{
		if (amount <= 0 || Target?.Health == null || Target.Health.IsDead) return;
		float before = Target.Health.CurrentHealth;
		HealthEffect.Strike(Target, amount, element, Origin, Faction, Credit, this);
		if (CombatTrace.Enabled && IsInstanceValid(Target.Health))
			CombatTrace.Write(Target.Health, "status.tick", ("buff", Effect.DisplayName), ("amount", before - Target.Health.CurrentHealth),
				("health", Target.Health.CurrentHealth));
	}

	/// <summary>
	/// Reverses the effect exactly once. Both natural expiry and explicit removal funnel through here so
	/// <see cref="LastingEffect.OnRemove"/> is never skipped or applied twice.
	/// </summary>
	public void Deactivate()
	{
		if (_removed || Effect == null) return;
		_removed = true;
		if (IsInsideTree()) SetPhysicsProcess(false);
		Effect.OnRemove(this);
	}

	private void UpdateProcessing() => SetPhysicsProcess(!_removed && (!IsPermanent || Effect.TicksPerSecond > 0));

	public override void _PhysicsProcess(double delta)
	{
		if (_removed) return;

		// Only count time up to what remains, so a large frame near expiry cannot drive extra ticks past the end.
		// Permanent activations accrue the full frame.
		double step = IsPermanent ? delta : Math.Min(delta, RemainingDuration);
		if (!IsPermanent) RemainingDuration -= delta;

		if (Effect.TicksPerSecond > 0)
		{
			double interval = 1.0 / Effect.TicksPerSecond;
			_tickAccumulator += step;
			// A tick due on the last frame lands even when summed frame times fall a hair short of it.
			while (_tickAccumulator >= interval - TickTolerance)
			{
				Effect.OnTick(this);
				if (_removed || Target?.Health?.IsDead == true) return;
				_tickAccumulator = Math.Max(0, _tickAccumulator - interval);
			}
		}

		if (IsExpired) Deactivate();
	}
}
