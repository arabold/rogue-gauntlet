using Godot;
using Godot.Collections;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Owns runtime buff instances and condition-only status activations for an actor. A buff may impose
/// a <see cref="StatusCondition"/>; the
/// condition is active while at least one active buff carries it, so overlapping sources (poisoned food
/// followed by a poison potion) read as one continuous condition. Observers re-read what they need on
/// <see cref="BuffsChanged"/>.
/// </summary>
[GlobalClass]
public partial class BuffController : Node
{
	/// <summary>Fired once after buffs were applied, removed, expired or cleared.</summary>
	[Signal] public delegate void BuffsChangedEventHandler();

	[Export] public Node3D Actor { get; set; }
	[Export] public HealthComponent Health { get; set; }
	/// <summary>The actor buffs act on; a controller without an <see cref="IBuffTarget"/> actor still serves its own health.</summary>
	public IBuffTarget Target => Actor as IBuffTarget ?? (_standalone ??= new StandaloneTarget(this));
	private StandaloneTarget _standalone;

	private bool ShouldNarratePlayer(bool narrate = true) => Actor is Player && narrate && Health?.IsDead != true;

	/// <summary>Health and buffs only, for controllers wired without a full actor (tests, props).</summary>
	private sealed class StandaloneTarget(BuffController controller) : IBuffTarget
	{
		public HealthComponent Health => controller.Health;
		public BuffController Buffs => controller;
		public IStatModifierTarget Modifiers => controller.Actor as IStatModifierTarget;
	}

	public Array<ActiveBuff> ActiveBuffs { get; } = new();

	public override void _Ready()
	{
		if (Health != null) this.SubscribeUntilExit(Health, h => h.Died += OnDeath, h => h.Died -= OnDeath);
		UpdateProcessing();
	}

	// A periodic buff may be inside its own tick when it kills its owner.
	private void OnDeath() => Callable.From(ClearBuffs).CallDeferred();

	public override void _PhysicsProcess(double delta)
	{
		if (RemoveWhere(active => active.IsExpired, "expired"))
		{
			EmitSignalBuffsChanged();
		}
	}

	/// <summary>Whether any active buff currently imposes <paramref name="condition"/>.</summary>
	public bool HasCondition(StatusCondition condition)
	{
		if (condition == null) return false;
		// Indexed, like HasEquivalent: monster conditions ask this on every decision.
		for (int index = 0; index < ActiveBuffs.Count; index++)
			if (ActiveBuffs[index].Buff.Condition == condition) return true;
		return false;
	}
	/// <summary>Whether an equivalent shared definition is already active on this actor.</summary>
	public bool HasEquivalent(Buff definition)
	{
		if (definition == null) return false;
		string path = definition.ResourcePath;
		var condition = definition.Condition;
		for (int index = 0; index < ActiveBuffs.Count; index++)
		{
			var active = ActiveBuffs[index].Buff;
			if (ReferenceEquals(active, definition) || (condition != null && active.Condition == condition)
				|| (!string.IsNullOrEmpty(path) && active.ResourcePath == path)) return true;
		}
		return false;
	}
	/// <summary>
	/// Whether <paramref name="active"/> is an affliction healing ends: a timed activation of a harmful condition. A hold
	/// that a source keeps on (a poison pool, a slowing field) lasts while its source holds it.
	/// </summary>
	private static bool IsCurable(ActiveBuff active) => !active.IsExpired && !active.IsPermanent && active.Buff.Condition?.Harmful == true;

	/// <summary>Whether healing would end something here (see <see cref="CureAfflictions"/>).</summary>
	public bool HasCurableAffliction => ActiveBuffs.Any(IsCurable);

	/// <summary>Ends every curable affliction, as healing does; returns whether any ended.</summary>
	public bool CureAfflictions()
	{
		if (!RemoveWhere(IsCurable, "cured")) return false;
		EmitSignalBuffsChanged();
		return true;
	}

	/// <summary>Whether a live condition activation is still owned by a source.</summary>
	public bool HasStatusFrom(object source) => source != null && ActiveBuffs.Any(a => !a.IsExpired && ReferenceEquals(a.Source, source));

	/// <summary>
	/// Applies <paramref name="buff"/>, first ending the afflictions it cures (healing ends poison, blindness and
	/// confusion). A refreshing buff restarts its existing activation instead (see <see cref="Buff.RefreshKey"/>), and an
	/// escalating one deepens into its next step (see <see cref="Buff.EscalatesTo"/>).
	/// </summary>
	public BuffApplication ApplyBuff(Buff buff)
	{
		if (buff?.IsValid != true || Target == null || !buff.CanApplyTo(Target)) return BuffApplication.Rejected;
		if (buff.CuresAfflictions) RemoveWhere(IsCurable, "cured");
		ActiveBuff superseded = null;
		if (buff.EscalatesTo != null)
		{
			buff = Escalate(buff, out superseded);
			if (buff == null || !buff.CanApplyTo(Target)) return BuffApplication.Rejected;
			// The deeper step replaces the one it grew from silently; the player hears that it deepened.
			if (superseded != null) RemoveWhere(active => active == superseded, "escalated", narrate: false);
		}
		bool hadCondition = buff.Condition != null && HasCondition(buff.Condition);
		string key = buff.RefreshKey;
		if (key.Length > 0)
		{
			var existing = ActiveBuffs.FirstOrDefault(active => !active.IsExpired && string.Equals(active.StackKey, key, StringComparison.Ordinal));
			if (existing != null)
			{
				existing.Refresh(buff.Duration);
				Trace("buff.refreshed", existing);
				if (ShouldNarratePlayer())
				{
					SignalBus.EmitPlayerBuffRefreshed(buff);
				}
				EmitSignalBuffsChanged();
				return BuffApplication.Refreshed;
			}
		}

		GameDebug.Combat($"{Actor?.Name ?? Name} applied buff {buff.Name}");
		AddActivation(buff);
		if (ShouldNarratePlayer())
		{
			SignalBus.EmitPlayerBuffApplied(buff, hadCondition, escalated: superseded != null);
		}
		EmitSignalBuffsChanged();
		return BuffApplication.Applied;
	}

	/// <summary>
	/// The step of <paramref name="buff"/>'s escalation chain an application lands on: the step after the deepest one
	/// active here, whose activation it <paramref name="superseded"/>, or the chain's first step when none is. Null at the
	/// chain's peak. Only applied steps count, never one a source holds on.
	/// </summary>
	private Buff Escalate(Buff buff, out ActiveBuff superseded)
	{
		superseded = null;
		Buff next = buff;
		for (Buff step = buff; step != null; step = step.EscalatesTo)
		{
			ActiveBuff active = null;
			// A saved step also matches its reloaded copy, by file.
			string path = step.HasSavedIdentity ? step.ResourcePath : null;
			for (int index = 0; index < ActiveBuffs.Count && active == null; index++)
			{
				var candidate = ActiveBuffs[index];
				if (!candidate.IsExpired && candidate.Source == null && (ReferenceEquals(candidate.Buff, step)
					|| (path != null && candidate.Buff.ResourcePath == path))) active = candidate;
			}
			if (active == null) continue;
			superseded = active;
			next = step.EscalatesTo;
		}
		return next;
	}

	/// <summary>Restore a prevalidated activation without reapplying its one-time cure.</summary>
	public void RestoreBuff(Buff buff, object source, double remaining, double tickProgress)
	{
		AddActivation(buff, source, remaining, tickProgress);
		if (source is IStatusRestoreSource tracked) tracked.StatusRestored(this);
		EmitSignalBuffsChanged();
	}

	/// <summary>Apply or refresh a timed condition owned by a source; other sources remain independent.</summary>
	public bool ApplyStatus(StatusCondition condition, object source, float duration)
	{
		if (condition == null || source == null || !float.IsFinite(duration) || duration <= 0 || Health?.IsDead == true) return false;
		bool hadCondition = HasCondition(condition);
		var existing = ActiveBuffs.FirstOrDefault(a => !a.IsExpired && ReferenceEquals(a.Source, source) && a.Buff.Condition == condition);
		if (existing != null)
		{
			existing.Refresh(duration);
			UpdateProcessing();
		}
		else
		{
			var statusBuff = new Buff { Name = condition.ResourceName, Condition = condition, Duration = duration };
			AddActivation(statusBuff, source);
			if (ShouldNarratePlayer())
			{
				SignalBus.EmitPlayerBuffApplied(statusBuff, hadCondition);
			}
		}
		EmitSignalBuffsChanged();
		return true;
	}

	/// <summary>Enable or disable one persistent condition source without disturbing other sources.</summary>
	public bool SetPersistentStatus(StatusCondition condition, object source, bool enabled, bool narrate = true) =>
		condition != null && Hold(source, enabled, narrate, active => active.Buff.Condition == condition,
			() => new Buff { Name = condition.ResourceName, Condition = condition });

	/// <summary>
	/// Hold <paramref name="definition"/> on from <paramref name="source"/> until the source lets go, whatever the
	/// definition's own duration: a pool's poison ticks for as long as the hero stands in it. Other sources and timed
	/// applications of the same definition stay independent.
	/// </summary>
	public bool SetPersistentBuff(Buff definition, object source, bool enabled, bool narrate = true)
	{
		if (definition == null || (enabled && (definition.IsValid != true || Target == null || !definition.CanApplyTo(Target)))) return false;
		return Hold(source, enabled, narrate, active => active.Buff == definition, () => definition);
	}

	/// <summary>
	/// The one hold mechanism: <paramref name="source"/> keeps the activation that <paramref name="matches"/> on until it
	/// lets go. Enabling turns a timed activation from the same source into a hold, or adds one made by
	/// <paramref name="create"/>; disabling removes the source's matching activations and nothing else.
	/// </summary>
	private bool Hold(object source, bool enabled, bool narrate, Func<ActiveBuff, bool> matches, Func<Buff> create)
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
		var buff = create();
		bool hadCondition = buff.Condition != null && HasCondition(buff.Condition);
		AddActivation(buff, source, hold: true);
		if (ShouldNarratePlayer(narrate)) SignalBus.EmitPlayerBuffApplied(buff, hadCondition);
		EmitSignalBuffsChanged();
		return true;
	}

	/// <summary>Apply designer-authored initial conditions as independent persistent sources.</summary>
	public void ApplyInitialConditions(Array<StatusCondition> conditions, object source)
	{
		if (conditions == null || source == null) return;
		foreach (var condition in conditions)
		{
			if (condition == null) { GD.PushWarning($"{Name}: initial conditions contain an empty entry."); continue; }
			SetPersistentStatus(condition, source, true, narrate: false);
		}
	}

	/// <summary>Remove all conditions contributed by one source.</summary>
	public void RemoveStatuses(object source)
	{
		if (source != null && RemoveWhere(active => ReferenceEquals(active.Source, source), "removed")) EmitSignalBuffsChanged();
	}

	public void RemoveBuff(Buff buff)
	{
		var activeBuff = ActiveBuffs.FirstOrDefault(b => b.Buff == buff);
		if (activeBuff != null)
		{
			GD.Print($"{Actor?.Name ?? Name} removed buff {buff.Name}");
			RemoveWhere(active => active == activeBuff, "removed");
			EmitSignalBuffsChanged();
		}
	}

	/// <summary>Removes every active buff, reversing each exactly once, e.g. before a saved player state is restored.</summary>
	public void ClearBuffs()
	{
		if (RemoveWhere(_ => true, "cleared", narrate: false))
		{
			EmitSignalBuffsChanged();
		}
	}

	/// <summary>Adds one activation of <paramref name="buff"/>; a <paramref name="hold"/> lasts until its source removes it.</summary>
	private void AddActivation(Buff buff, object source = null, double? remaining = null, double tickProgress = 0, bool hold = false)
	{
		var active = new ActiveBuff();
		active.Initialize(Target, buff);
		if (hold) active.Refresh(0);
		active.SetSource(source);
		if (remaining.HasValue) active.RestoreClock(remaining.Value, tickProgress);
		ActiveBuffs.Add(active);
		AddChild(active);
		UpdateProcessing();
		Trace(remaining.HasValue ? "buff.restored" : "buff.applied", active);
	}

	/// <summary>Logs a buff's start, refresh or end for playtest reports: its name, condition and remaining time.</summary>
	private void Trace(string eventId, ActiveBuff active, string cause = null)
	{
		if (!CombatTrace.Enabled) return;
		CombatTrace.Write(this, eventId, ("buff", active.Buff.Name), ("condition", active.Buff.Condition?.ResourceName),
			("remaining", active.IsPermanent ? 0 : active.RemainingDuration), ("cause", cause));
	}

	private void UpdateProcessing() => SetPhysicsProcess(ActiveBuffs.Any(active => !active.IsPermanent));

	/// <summary>
	/// Reverses and frees every active buff matching <paramref name="predicate"/>, logging the <paramref name="cause"/>.
	/// Callers emit <see cref="BuffsChanged"/> once afterwards, so observers see one change per operation.
	/// </summary>
	private bool RemoveWhere(Func<ActiveBuff, bool> predicate, string cause, bool narrate = true)
	{
		bool shouldNarrate = ShouldNarratePlayer(narrate);
		List<Buff> removedBuffs = null;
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
				(removedBuffs ??= []).Add(activeBuff.Buff);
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

	private void EmitEndedBuffs(List<Buff> removedBuffs)
	{
		HashSet<StatusCondition> endedConditions = null;
		foreach (Buff buff in removedBuffs)
		{
			if (buff == null)
			{
				continue;
			}

			if (buff.Condition is { } condition)
			{
				if (HasCondition(condition) || !(endedConditions ??= []).Add(condition))
				{
					continue;
				}
				SignalBus.EmitPlayerBuffEnded(buff);
				continue;
			}

			if (buff is TimeScaleBuff { TimeScale: < 1f } && ActiveBuffs.Any(a => a.Buff is TimeScaleBuff { TimeScale: < 1f }))
			{
				continue;
			}

			SignalBus.EmitPlayerBuffEnded(buff);
		}
	}
}
