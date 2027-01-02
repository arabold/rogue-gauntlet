using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// One activation of a <see cref="LastingEffect"/> on its target: its clock, its ticks, its level and who set it.
/// The entry is a shared definition; everything one application changes lives here.
/// </summary>
public partial class ActiveBuff : Node
{
	public IBuffTarget Target { get; private set; }
	public LastingEffect Effect { get; private set; }
	public object Source { get; private set; }
	/// <summary>Seconds until its look ends, the waiting entries (<see cref="Doses"/>) included; <see cref="ActingDuration"/> is how long its present numbers hold.</summary>
	public double RemainingDuration => _waiting.Count > 0 ? _waiting[^1].Remaining : _remaining;
	/// <summary>Seconds the acting entry has left: its changes and ticks end then, or give way to a weaker entry's.</summary>
	public double ActingDuration => _remaining;
	public double TickProgress => _tickAccumulator;
	/// <summary>Spell level that applied the current effect, used by its amount and appearance. Untiered effects use the base look.</summary>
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
	/// <param name="TicksLeft">Ticks it may still deal: as many as fit its own seconds, however the beat it joins falls.</param>
	/// <param name="KillSecondsLeft">Seconds kills may still add to it (<see cref="ExtendOnKill"/>).</param>
	public readonly record struct Dose(LastingEffect Effect, EffectContext Context, double Remaining, double TickProgress, int TicksLeft,
		float KillSecondsLeft = 0)
	{
		public float Strength => Effect.Strength(Context.Level);
	}

	/// <summary>The acting entry, then the weaker ones that outlast it, each for longer than the one before.</summary>
	public IEnumerable<Dose> Doses => _waiting.Prepend(new Dose(Effect,
		new EffectContext(Level, Origin, Faction, Credit: Credit), _remaining, _tickAccumulator, _ticksLeft, _killSecondsLeft));

	/// <summary>The acting entry ran out and a waiting one took over.</summary>
	[Signal] public delegate void HandedOverEventHandler();

	private List<Dose> _waiting = [];
	/// <summary>Seconds the acting entry has left.</summary>
	private double _remaining;
	private double _tickAccumulator = 0;
	/// <summary>Ticks the acting entry may still deal; not counted while it is permanent.</summary>
	private int _ticksLeft;
	/// <summary>Seconds kills may still add to the acting entry.</summary>
	private float _killSecondsLeft;
	private const float SecondsPerKill = 1;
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
		_ticksLeft = TicksWithin(effect, seconds);
		_killSecondsLeft = KillSecondsOf(effect, in context);
		Take(in context);
		Effect.OnApply(this);
	}

	/// <summary>Restarts the clock: <paramref name="duration"/> seconds, or held on for 0.</summary>
	public void Refresh(float duration)
	{
		_isPermanent = duration <= 0;
		_waiting.Clear();
		_remaining = duration;
		_ticksLeft = TicksWithin(Effect, duration);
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
		Overlap(new Dose(effect, context, seconds, progress, TicksWithin(effect, seconds), KillSecondsOf(effect, in context)));
	}

	private static float KillSecondsOf(LastingEffect effect, in EffectContext context) => SpellLevels.At(effect.KillSecondsByLevel, context.Level);

	/// <summary>
	/// Keeps the acting entry going a little longer for a kill of its bearer's, until it has added all it may
	/// (<see cref="LastingEffect.KillSecondsByLevel"/>); false when it added nothing.
	/// </summary>
	public bool ExtendOnKill()
	{
		float seconds = Mathf.Min(SecondsPerKill, _killSecondsLeft);
		if (seconds <= 0 || IsPermanent || IsExpired || _removed) return false;
		_killSecondsLeft -= seconds;
		_remaining += seconds;
		_ticksLeft += TicksWithin(Effect, seconds);
		// A weaker entry it now outlasts would never have its turn.
		_waiting.RemoveAll(dose => dose.Remaining <= _remaining);
		return true;
	}

	/// <summary>The ticks <paramref name="effect"/> deals in <paramref name="seconds"/> on its own.</summary>
	private static int TicksWithin(LastingEffect effect, double seconds) =>
		(int)Math.Floor((seconds + TickTolerance) * effect.TicksPerSecond);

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
		_ticksLeft = next.TicksLeft;
		_killSecondsLeft = next.KillSecondsLeft;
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
		Level = context.Level;
		Origin = context.Origin;
		Credit = context.Credit;
		Faction = context.Faction != DamageSourceFlags.None ? context.Faction : DamageSourceFlags.Environment;
	}

	/// <summary>Restore a prevalidated clock without replaying periodic ticks.</summary>
	public void RestoreClock(double remaining, double tickProgress, int ticksLeft, float killSecondsLeft)
	{
		_remaining = remaining;
		_isPermanent = remaining <= 0;
		_tickAccumulator = tickProgress;
		_ticksLeft = ticksLeft;
		_killSecondsLeft = killSecondsLeft;
	}

	/// <summary>
	/// Lands one tick of <paramref name="amount"/> on the target like any hit (<see cref="HealthEffect.Strike"/>). A timed
	/// effect's seconds already took the target's resistance; a hold has none to shorten, so its ticks take it.
	/// </summary>
	public void Strike(float amount, DamageElement element)
	{
		if (IsPermanent && Target?.HurtBox is { } hurtBox) amount *= ResistanceRules.Share(hurtBox.Resistance(element));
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

		// A frame that crosses the end of an entry gives the rest of its time to the next one.
		bool handedOver = false;
		while (true)
		{
			// Only count time up to what remains, so a large frame near expiry cannot drive extra ticks past the end.
			// Permanent activations accrue the full frame.
			double step = IsPermanent ? delta : Math.Min(delta, _remaining);
			if (!Advance(step)) return;
			delta -= step;
			if (_waiting.Count == 0 || _remaining > TickTolerance) break;
			ActNext();
			handedOver = true;
		}
		if (handedOver) EmitSignalHandedOver();
		if (IsExpired) Deactivate();
	}

	/// <summary>Runs every entry's clock on by <paramref name="step"/> and lands the acting one's ticks; false once a tick ended it all.</summary>
	private bool Advance(double step)
	{
		if (!IsPermanent) _remaining -= step;
		for (int index = 0; index < _waiting.Count; index++)
			_waiting[index] = _waiting[index] with { Remaining = _waiting[index].Remaining - step };
		if (Effect.TicksPerSecond <= 0) return true;

		double interval = 1.0 / Effect.TicksPerSecond;
		_tickAccumulator += step;
		// A tick due on the last frame lands even when summed frame times fall a hair short of it.
		while (_tickAccumulator >= interval - TickTolerance)
		{
			// The beat goes on past an entry that has dealt all its own seconds are worth.
			if (IsPermanent || _ticksLeft > 0)
			{
				_ticksLeft--;
				Effect.OnTick(this);
			}
			if (_removed || Target?.Health?.IsDead == true) return false;
			_tickAccumulator = Math.Max(0, _tickAccumulator - interval);
		}
		return true;
	}
}