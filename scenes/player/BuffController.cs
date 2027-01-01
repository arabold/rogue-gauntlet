using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Owns an actor's lasting effects (<see cref="LastingEffect"/>): one <see cref="ActiveBuff"/> per activation, one
/// activation per look, the clocks, the cures and the holds of sources that keep an effect on (equipment, a pool, a
/// debug toggle). A look is active while any activation shows it, so overlapping sources (poisoned food followed by a
/// poison potion) read as one. Observers re-read what they need on <see cref="BuffsChanged"/>.
/// </summary>
[GlobalClass]
public partial class BuffController : Node
{
	/// <summary>Fired once after effects were applied, removed, expired or cleared.</summary>
	[Signal] public delegate void BuffsChangedEventHandler();

	[Export] public Node3D Actor { get; set; }
	[Export] public HealthComponent Health { get; set; }
	/// <summary>The actor effects act on; a controller without an <see cref="IBuffTarget"/> actor still serves its own health.</summary>
	public IBuffTarget Target => Actor as IBuffTarget ?? (_standalone ??= new StandaloneTarget(this));
	private StandaloneTarget _standalone;
	/// <summary>The actor's own gameplay stream, which the chance of an entry applied straight to it rolls on.</summary>
	public RandomNumberGenerator Random { get; } = new();

	private bool ShouldNarratePlayer(bool narrate = true) => Actor is Player && narrate && Health?.IsDead != true;

	/// <summary>Health and effects only, for controllers wired without a full actor (tests, props).</summary>
	private sealed class StandaloneTarget(BuffController controller) : IBuffTarget
	{
		public HealthComponent Health => controller.Health;
		public BuffController Buffs => controller;
		public IStatModifierTarget Modifiers => controller.Actor as IStatModifierTarget;
	}

	/// <summary>
	/// Seeds <see cref="Random"/> from the actor's stable identity, beside its other combat streams
	/// (<see cref="EnemyBase.ConfigureCombatRandom"/>); until then it derives from the level's seed and the node's path.
	/// </summary>
	public void ConfigureRandom(ulong seed) => Random.Seed = seed;

	public List<ActiveBuff> ActiveBuffs { get; } = [];

	public override void _Ready()
	{
		ConfigureRandom(GenerationRandom.DeriveSeed(this.GetAncestorOrNull<Level>()?.Seed ?? RunState.DefaultSeed, "combat.effects",
			GetPath().ToString()));
		if (Health != null) this.SubscribeUntilExit(Health, h => h.Died += OnDeath, h => h.Died -= OnDeath);
		UpdateProcessing();
	}

	// An effect may be inside its own tick when it kills its owner.
	private void OnDeath() => Callable.From(ClearBuffs).CallDeferred();

	public override void _PhysicsProcess(double delta)
	{
		if (RemoveWhere(active => active.IsExpired, "expired"))
		{
			EmitSignalBuffsChanged();
		}
	}

	/// <summary>Whether any activation shows <paramref name="look"/>.</summary>
	public bool HasCondition(StatusCondition look)
	{
		if (look == null) return false;
		// Indexed, like HasEquivalent: monster conditions ask this on every decision.
		for (int index = 0; index < ActiveBuffs.Count; index++)
			if (ActiveBuffs[index].Effect.Look == look) return true;
		return false;
	}

	/// <summary>Whether any active look sets <see cref="StatusCondition.PreventsDash"/>.</summary>
	public bool PreventsDash => ActiveBuffs.Exists(static active => active.Effect.Look?.PreventsDash == true);

	/// <summary>Whether any activation puts the actor in <paramref name="state"/>.</summary>
	public bool HasState(ActorState state)
	{
		for (int index = 0; index < ActiveBuffs.Count; index++)
			if (ActiveBuffs[index].Effect is StateEffect effect && effect.State == state) return true;
		return false;
	}

	/// <summary>Whether <paramref name="effect"/>, or another showing its look, is already active on this actor.</summary>
	public bool HasEquivalent(LastingEffect effect)
	{
		if (effect == null) return false;
		var look = effect.Look;
		for (int index = 0; index < ActiveBuffs.Count; index++)
		{
			var active = ActiveBuffs[index].Effect;
			if (ReferenceEquals(active, effect) || (look != null && active.Look == look)) return true;
		}
		return false;
	}
	/// <summary>
	/// Whether <paramref name="active"/> is an affliction a cure ends: a timed activation of a harmful look. A hold that a
	/// source keeps on (a poison pool, a slowing field) lasts while its source holds it.
	/// </summary>
	private static bool IsCurable(ActiveBuff active) => !active.IsExpired && !active.IsPermanent && active.Effect.Look?.Harmful == true;

	/// <summary>Whether a cure would end something here (see <see cref="CureAfflictions"/>).</summary>
	public bool HasCurableAffliction => ActiveBuffs.Any(IsCurable);

	/// <summary>Ends every curable affliction (<see cref="CureEffect"/>); returns whether any ended.</summary>
	public bool CureAfflictions()
	{
		if (!RemoveWhere(IsCurable, "cured")) return false;
		EmitSignalBuffsChanged();
		return true;
	}

	/// <summary>
	/// Applies <paramref name="effect"/> for its seconds at the <paramref name="context"/>'s level. A look shows
	/// once: a repeat overlaps within the activation that shows it (<see cref="ActiveBuff.Reapply"/>), so an effect
	/// never stacks with itself; one without a look stacks. A source's hold of the look stays apart, so letting go ends
	/// only the hold.
	/// </summary>
	public BuffApplication ApplyBuff(LastingEffect effect, in EffectContext context = default)
	{
		if (effect?.IsValid != true || Target == null || !effect.ActsAt(context.Level) || !effect.CanApplyTo(Target)
			|| context.Level < 0 || (effect.AmountByLevel is { Length: > 0 } && effect.AmountFor(in context) <= 0f))
			return BuffApplication.Rejected;
		var look = effect.Look;
		if (look != null && TimedActivationOf(look) is { } existing)
		{
			// A repeat never turns a timed activation into a hold, so processing stays as it is.
			existing.Reapply(effect, in context);
			Trace("buff.refreshed", existing);
			if (ShouldNarratePlayer()) SignalBus.EmitPlayerBuffRefreshed(effect);
			EmitSignalBuffsChanged();
			return BuffApplication.Refreshed;
		}

		if (GameDebug.CombatLogsEnabled) GameDebug.Combat($"{Actor?.Name ?? Name} applied {effect.DisplayName}");
		bool hadLook = look != null && HasCondition(look);
		Trace("buff.applied", AddActivation(effect, in context));
		if (ShouldNarratePlayer()) SignalBus.EmitPlayerBuffApplied(effect, hadLook);
		EmitSignalBuffsChanged();
		return BuffApplication.Applied;
	}

	/// <summary>The actor killed something: every effect that feeds on kills lasts longer (<see cref="ActiveBuff.ExtendOnKill"/>).</summary>
	public void ExtendOnKill()
	{
		foreach (var active in ActiveBuffs)
			if (active.ExtendOnKill()) Trace("buff.extended", active);
	}

	/// <summary>Seconds until the last activation showing <paramref name="look"/> ends: infinity while one is held, 0 for none.</summary>
	public double SecondsLeft(StatusCondition look)
	{
		double left = 0;
		foreach (var active in ActiveBuffs)
			if (active.Effect.Look == look && !active.IsExpired)
				left = Math.Max(left, active.IsPermanent ? double.PositiveInfinity : active.RemainingDuration);
		return left;
	}

	/// <summary>The live activation unsourced applications of <paramref name="look"/> refresh, if any.</summary>
	private ActiveBuff TimedActivationOf(StatusCondition look)
	{
		// Indexed, like HasCondition: every hit that re-lands a look asks this.
		for (int index = 0; index < ActiveBuffs.Count; index++)
			if (ActiveBuffs[index] is { IsExpired: false, Source: null } active && active.Effect.Look == look) return active;
		return null;
	}

	/// <summary>True while <see cref="BuffsChanged"/> reports a saved activation coming back, which shows but does not start again.</summary>
	public bool IsRestoring { get; private set; }

	/// <summary>Restore a prevalidated activation without reapplying its one-time cure.</summary>
	public void RestoreBuff(LastingEffect effect, object source, double remaining, double tickProgress, int ticksLeft, float hit = 0,
		DamageCredit credit = default, float killSecondsLeft = 0)
	{
		var context = new EffectContext(Hit: hit, Credit: credit);
		// Overlapping entries of one look are saved one by one and come back as the one activation they were.
		var active = source == null && effect.Look != null ? TimedActivationOf(effect.Look) : null;
		if (active is { IsPermanent: false } && remaining > 0) active.Overlap(new ActiveBuff.Dose(effect, context, remaining, tickProgress, ticksLeft, killSecondsLeft));
		else
		{
			active = AddActivation(effect, context, source);
			active.RestoreClock(remaining, tickProgress, ticksLeft, killSecondsLeft);
		}
		Trace("buff.restored", active);
		IsRestoring = true;
		EmitSignalBuffsChanged();
		IsRestoring = false;
	}

	/// <summary>
	/// Hold <paramref name="effect"/> on from <paramref name="source"/> until the source lets go, whatever its own seconds:
	/// a pool's poison ticks for as long as the hero stands in it, equipment's stats last while it is worn. Other sources
	/// and timed applications of the same look stay independent. <paramref name="credit"/> names what its ticks come from.
	/// </summary>
	public bool Hold(LastingEffect effect, object source, bool enabled, bool narrate = true, DamageCredit credit = default)
	{
		if (effect == null || (enabled && (effect.IsValid != true || Target == null || !effect.CanApplyTo(Target)))) return false;
		return Hold(source, enabled, narrate, active => SameHold(active.Effect, effect), () => effect, credit);
	}

	/// <summary>
	/// Whether <paramref name="held"/> is the hold of <paramref name="effect"/>: the entry itself, or one of its kind showing
	/// its look, as a loaded save rebuilds it, so the source that held it before the save can still let go.
	/// </summary>
	private static bool SameHold(LastingEffect held, LastingEffect effect) => ReferenceEquals(held, effect)
		|| effect.Look != null && held.Look == effect.Look && held.GetType() == effect.GetType();

	/// <summary>
	/// Put the actor in <paramref name="state"/>, shown as <paramref name="look"/> (none for no look), while
	/// <paramref name="source"/> holds it: the status components' debug toggles.
	/// </summary>
	public bool HoldState(ActorState state, StatusCondition look, object source, bool enabled) =>
		Hold(source, enabled, true, active => active.Effect is StateEffect held && held.State == state && held.Look == look,
			() => new StateEffect { State = state, Look = look, Seconds = 0 });

	/// <summary>Show <paramref name="look"/> alone while <paramref name="source"/> holds it: the debug menu's previews.</summary>
	public bool HoldLook(StatusCondition look, object source, bool enabled) =>
		look != null && Hold(source, enabled, true, active => active.Effect is LookOnlyEffect && active.Effect.Look == look,
			() => new LookOnlyEffect { Look = look, Seconds = 0 });

	/// <summary>
	/// The one hold mechanism: <paramref name="source"/> keeps the activation that <paramref name="matches"/> on until it
	/// lets go. Enabling turns a timed activation from the same source into a hold, or adds one made by
	/// <paramref name="create"/>; disabling removes the source's matching activations and nothing else.
	/// </summary>
	private bool Hold(object source, bool enabled, bool narrate, Func<ActiveBuff, bool> matches, Func<LastingEffect> create,
		DamageCredit credit = default)
	{
		if (source == null || (enabled && Health?.IsDead == true)) return false;
		if (!enabled)
		{
			if (RemoveWhere(a => ReferenceEquals(a.Source, source) && matches(a), "removed", narrate)) EmitSignalBuffsChanged();
			return true;
		}
		var existing = ActiveBuffs.FirstOrDefault(a => ReferenceEquals(a.Source, source) && matches(a) && !a.IsExpired);
		if (existing != null)
		{
			if (!existing.IsPermanent) { existing.Refresh(0); UpdateProcessing(); EmitSignalBuffsChanged(); }
			return true;
		}
		var effect = create();
		bool hadLook = effect.Look != null && HasCondition(effect.Look);
		Trace("buff.applied", AddActivation(effect, new EffectContext(Credit: credit), source, hold: true));
		if (ShouldNarratePlayer(narrate)) SignalBus.EmitPlayerBuffApplied(effect, hadLook);
		EmitSignalBuffsChanged();
		return true;
	}

	/// <summary>Remove every activation one source holds.</summary>
	public void RemoveStatuses(object source)
	{
		if (source != null && RemoveWhere(active => ReferenceEquals(active.Source, source), "removed")) EmitSignalBuffsChanged();
	}

	/// <summary>Ends every timed activation that puts the actor in <paramref name="state"/>; holds stay with their sources.</summary>
	public void EndState(ActorState state)
	{
		if (RemoveWhere(active => !active.IsPermanent && active.Effect is StateEffect effect && effect.State == state, "ended"))
			EmitSignalBuffsChanged();
	}

	/// <summary>Removes every activation, reversing each exactly once, e.g. before a saved player state is restored.</summary>
	public void ClearBuffs()
	{
		if (RemoveWhere(_ => true, "cleared", narrate: false))
		{
			EmitSignalBuffsChanged();
		}
	}

	/// <summary>
	/// Adds one activation of <paramref name="effect"/> for its <paramref name="context"/>, owned by
	/// <paramref name="source"/>; a <paramref name="hold"/> lasts until its source removes it.
	/// </summary>
	private ActiveBuff AddActivation(LastingEffect effect, in EffectContext context, object source = null, bool hold = false)
	{
		var active = new ActiveBuff();
		active.Initialize(Target, effect, context, source, hold);
		active.HandedOver += EmitSignalBuffsChanged;
		ActiveBuffs.Add(active);
		AddChild(active);
		UpdateProcessing();
		return active;
	}

	/// <summary>Logs an activation's start, refresh or end for playtest reports: its name, look and remaining time.</summary>
	private void Trace(string eventId, ActiveBuff active, string cause = null)
	{
		if (!CombatTrace.Enabled) return;
		CombatTrace.Write(this, eventId, ("buff", active.Effect.DisplayName), ("condition", active.Effect.Look?.ResourceName),
			("remaining", active.IsPermanent ? 0 : active.RemainingDuration), ("cause", cause));
	}

	private void UpdateProcessing() => SetPhysicsProcess(ActiveBuffs.Any(active => !active.IsPermanent));

	/// <summary>
	/// Reverses and frees every activation matching <paramref name="predicate"/>, logging the <paramref name="cause"/>.
	/// Callers emit <see cref="BuffsChanged"/> once afterwards, so observers see one change per operation.
	/// </summary>
	private bool RemoveWhere(Func<ActiveBuff, bool> predicate, string cause, bool narrate = true)
	{
		bool shouldNarrate = ShouldNarratePlayer(narrate);
		List<LastingEffect> removedBuffs = null;
		bool removed = false;
		for (int i = ActiveBuffs.Count - 1; i >= 0; i--)
		{
			ActiveBuff activeBuff = ActiveBuffs[i];
			if (!predicate(activeBuff))
			{
				continue;
			}

			if (shouldNarrate)
			{
				(removedBuffs ??= []).Add(activeBuff.Effect);
			}
			activeBuff.Deactivate();
			Trace("buff.ended", activeBuff, cause);
			ActiveBuffs.RemoveAt(i);
			RemoveChild(activeBuff);
			activeBuff.QueueFree();
			removed = true;
		}

		if (removed) UpdateProcessing();
		if (removedBuffs != null)
		{
			EmitEndedBuffs(removedBuffs);
		}
		return removed;
	}

	/// <summary>Narrates each look that ended with its last activation, and each look-less effect that ended.</summary>
	private void EmitEndedBuffs(List<LastingEffect> removed)
	{
		HashSet<StatusCondition> ended = null;
		foreach (var effect in removed)
		{
			if (effect?.Look is { } look && (HasCondition(look) || !(ended ??= []).Add(look))) continue;
			if (effect != null) SignalBus.EmitPlayerBuffEnded(effect);
		}
	}
}
