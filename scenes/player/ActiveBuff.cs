using System;
using System.Collections.Generic;
using System.Linq;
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
	/// <summary>Seconds until its look ends, the waiting entries (<see cref="Doses"/>) included.</summary>
	public double RemainingDuration => _waiting.Count > 0 ? _waiting[^1].Remaining : _remaining;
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

	/// <summary>One overlapping entry with its own clock, as it acts, waits and is saved.</summary>
	public readonly record struct Dose(LastingEffect Effect, EffectContext Context, double Remaining, double TickProgress)
	{
		public float Strength => Effect.Strength(Context.Hit);
	}

	/// <summary>The acting entry, then the weaker ones that outlast it, each for longer than the one before.</summary>
	public IEnumerable<Dose> Doses => _waiting.Prepend(new Dose(Effect,
		new EffectContext(Level, Hit, Origin, Faction, Credit: Credit), _remaining, _tickAccumulator));

	/// <summary>The acting entry ran out and a waiting one took over.</summary>
	public event Action HandedOver;

	private List<Dose> _waiting = [];
	/// <summary>Seconds the acting entry has left.</summary>
	private double _remaining;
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
		_remaining = seconds;
		Take(in context);
		Effect.OnApply(this);
	}

	/// <summary>Restarts the clock: <paramref name="duration"/> seconds, or held on for 0.</summary>
	public void Refresh(float duration)
	{
		_isPermanent = duration <= 0;
		_waiting.Clear();
		_remaining = duration;
		if (IsInsideTree()) UpdateProcessing();
	}

	/// <summary>Spends the effect early, as a ward broken by hits: its controller removes it on its next tick.</summary>
	public void Expire()
	{
		_isPermanent = false;
		_waiting.Clear();
		_remaining = 0;
	}

	/// <summary>
	/// Takes in a repeat of its look, which overlaps what is here (<see cref="Overlap"/>). One that lasts until removed
	/// needs no repeat.
	/// </summary>
	public void Reapply(LastingEffect effect, in EffectContext context)
	{
		float seconds = effect.AmountFor(in context);
		if (IsPermanent || seconds <= 0) return;
		// At one tick rate the beat goes on, so quick repeats cannot keep putting off the next tick.
		double progress = effect.TicksPerSecond == Effect.TicksPerSecond ? _tickAccumulator : 0;
		Overlap(new Dose(effect, context, seconds, progress));
	}

	/// <summary>
	/// Adds <paramref name="dose"/> beside the entries already here: the strongest acts, and only those that outlast
	/// every stronger one wait for their turn, so together they never do more than they would apart.
	/// </summary>
	public void Overlap(Dose dose)
	{
		var kept = new List<Dose>();
		foreach (var next in Doses.Prepend(dose).OrderByDescending(static entry => entry.Strength).ThenByDescending(static entry => entry.Remaining))
			if (kept.Count == 0 || next.Remaining > kept[^1].Remaining) kept.Add(next);
		_waiting = kept;
		ActNext();
	}

	/// <summary>Hands over to the first waiting entry.</summary>
	private void ActNext()
	{
		var next = _waiting[0];
		_waiting.RemoveAt(0);
		// Each tick rate counts its own beat, or a slow one's progress would burst into several quick ticks.
		if (next.Effect.TicksPerSecond != Effect.TicksPerSecond) _tickAccumulator = next.TickProgress;
		_remaining = next.Remaining;
		Become(next.Effect, next.Context);
	}

	private void Become(LastingEffect effect, in EffectContext context)
	{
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
		_remaining = remaining;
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
		double step = IsPermanent ? delta : Math.Min(delta, _remaining);
		if (!IsPermanent) _remaining -= delta;
		for (int index = 0; index < _waiting.Count; index++)
			_waiting[index] = _waiting[index] with { Remaining = _waiting[index].Remaining - delta };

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

		if (_waiting.Count > 0 && _remaining <= TickTolerance)
		{
			do ActNext(); while (_waiting.Count > 0 && _remaining <= TickTolerance);
			HandedOver?.Invoke();
		}
		if (IsExpired) Deactivate();
	}
}
