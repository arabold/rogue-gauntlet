using Godot;
using System;

/// <summary>
/// Exclusive committed-action ownership and allowed transitions using generation-stamped leases.
/// </summary>
[GlobalClass]
public partial class ActorActionGateComponent : Node
{
	[Signal] public delegate void ActionAcquiredEventHandler(int kind, int phase);
	[Signal] public delegate void ActionReleasedEventHandler(int kind);
	[Signal] public delegate void ActionInterruptedEventHandler(int kind, int reason);
	[Signal] public delegate void StaggerStartedEventHandler(float duration);
	[Signal] public delegate void StaggerEndedEventHandler();
	/// <summary>The first status lock began or the last one ended (<see cref="IsStatusLocked"/>).</summary>
	[Signal] public delegate void StatusLockChangedEventHandler(bool locked);

	public ActorActionKind CurrentKind { get; private set; } = ActorActionKind.None;
	public ActorActionPhase CurrentPhase { get; private set; } = ActorActionPhase.None;
	public ulong CurrentGeneration { get; private set; } = 0;
	public ActorActionLease CurrentLease { get; private set; } = ActorActionLease.None;

	private Action<ActionInterruptReason> _currentOnInterrupted;
	private ulong _leaseSequence = 0;

	[Export] public CombatAnimationComponent AnimationComponent { get; set; }
	[Export] public DefenseAnimationProfile AnimationProfile { get; set; }
	/// <summary>
	/// Lets the next primary attack replace attack recovery. The player enables it; monsters keep
	/// recovery committed, so it stays the window in which they can be punished.
	/// </summary>
	[Export] public bool RecoveryCancels { get; set; }
	/// <summary>
	/// A stagger waits until the running attack or dash is over, so a hero can never cut a boss's action short, only earn
	/// the opening after it. Gatekeepers enable it; a wall their own charge runs into still staggers them at once.
	/// </summary>
	[Export] public bool StaggersAfterAction { get; set; }
	/// <summary>A stagger is waiting for the running action to end (<see cref="StaggersAfterAction"/>); the actor starts nothing new.</summary>
	public bool IsStaggerPending => _pendingStagger > 0;
	/// <summary>Whether a stagger now would wait for the running action.</summary>
	public bool DefersStagger => StaggersAfterAction && CurrentKind is not (ActorActionKind.None or ActorActionKind.Guard or ActorActionKind.ForcedReaction);
	private float _pendingStagger;
	private bool _wasIdle;
	public bool Disabled { get; private set; }
	private readonly System.Collections.Generic.HashSet<object> _statusLocks = [];
	public bool IsStatusLocked => _statusLocks.Count > 0;

	/// <summary>
	/// Stops actions for as long as at least one independent status owns a lock. An unstoppable action runs on and the
	/// lock ends it when its uninterruptible window closes.
	/// </summary>
	public void SetStatusLock(object owner, bool locked)
	{
		if (owner == null) return;
		bool was = IsStatusLocked;
		if (!locked) _statusLocks.Remove(owner);
		else if (_statusLocks.Add(owner) && !IsUnstoppable) CancelCurrent(ActionInterruptReason.Invalidated);
		if (IsStatusLocked != was) EmitSignalStatusLockChanged(IsStatusLocked);
	}
	public float StaggerRemaining => _staggerRemaining;

	/// <summary>Transfer an accepted preparation lease to its combat executor.</summary>
	public bool Adopt(ActorActionLease lease, Action<ActionInterruptReason> interrupted)
	{
		if (!IsLeaseCurrent(lease)) return false;
		_currentOnInterrupted = interrupted != null && _currentOnInterrupted != null
			? (Action<ActionInterruptReason>)Delegate.Combine(interrupted, _currentOnInterrupted)
			: (interrupted ?? _currentOnInterrupted);
		return true;
	}

	public void ResetForSimulation()
	{
		_pendingStagger = 0;
		CancelCurrent(ActionInterruptReason.Invalidated);
		Disabled = false;
	}

	public void Disable()
	{
		Disabled = true;
		_pendingStagger = 0;
		CancelCurrent(ActionInterruptReason.Death);
	}

	/// <summary>
	/// True while the current action reports an armored phase, or the actor is <see cref="ActorState.Steadfast"/>: ordinary
	/// hits flinch instead of interrupting it. The action's own armor clears whenever ownership changes, so a stale executor
	/// cannot leave an actor armored.
	/// </summary>
	public bool IsHyperArmored => _actionArmored || IsSteadfast;
	/// <summary>True while an effect keeps the actor <see cref="ActorState.Steadfast"/>: hits drain no poise either.</summary>
	public bool IsSteadfast => Statuses?.HasState(ActorState.Steadfast) == true;
	private bool _actionArmored;
	/// <summary>Optional: the effects that may keep the actor steadfast between and during actions.</summary>
	[Export] public BuffController Statuses { get; set; }

	/// <summary>
	/// True while the current action's armor is uninterruptible (<see cref="AttackDefinition.Interruptible"/>).
	/// The gate refuses stagger and replacement actions. Death ends it immediately.
	/// </summary>
	public bool IsUnstoppable { get; private set; }

	/// <summary>
	/// Publish the current action's armor. Closing an uninterruptible window under a status lock ends the action, as the
	/// lock would have on arrival; the owner's interruption callback runs before this returns.
	/// </summary>
	public void ReportHyperArmor(ActorActionLease lease, bool armored, bool unstoppable = false)
	{
		unstoppable &= armored;
		if (!IsLeaseCurrent(lease) || (_actionArmored == armored && IsUnstoppable == unstoppable)) return;
		_actionArmored = armored;
		IsUnstoppable = unstoppable;
		if (CombatTrace.Enabled) CombatTrace.Write(this, "action.hyper_armor", ("kind", CurrentKind.ToString()), ("armored", armored),
			("unstoppable", unstoppable), ("lease", lease.LeaseId));
		if (!unstoppable && IsStatusLocked) CancelCurrent(ActionInterruptReason.Invalidated);
	}

	public bool AllowsLocomotion => !IsStatusLocked && (!IsBusy || (CurrentKind == ActorActionKind.Guard && CurrentPhase == ActorActionPhase.Active));
	public bool IsBusy => CurrentKind != ActorActionKind.None;
	public bool IsStaggered => CurrentKind == ActorActionKind.ForcedReaction;
	private float _staggerRemaining;
	private double _staggerElapsed;
	private ActorActionLease _staggerLease = ActorActionLease.None;

	public override void _Ready()
	{
		ProcessPhysicsPriority = CombatPhysics.Defense;
		SetPhysicsProcess(false);
	}

	/// <summary>
	/// Stagger the actor for <paramref name="duration"/> seconds, ending its action, or once that action is over
	/// (<see cref="StaggersAfterAction"/>). False when it cannot be staggered.
	/// </summary>
	public bool TryStagger(float duration)
	{
		if (!float.IsFinite(duration) || duration <= 0) return false;
		if (DefersStagger)
		{
			if (Disabled || IsUnstoppable) return false;
			_pendingStagger = Mathf.Max(_pendingStagger, duration);
			_wasIdle = false;
			SetPhysicsProcess(true);
			if (CombatTrace.Enabled) CombatTrace.Write(this, "action.stagger_pending", ("duration", duration), ("kind", CurrentKind.ToString()));
			return true;
		}
		var result = TryAcquire(
			ActorActionKind.ForcedReaction,
			ActorActionPhase.Active,
			reason =>
			{
				_staggerRemaining = 0f;
				_staggerLease = ActorActionLease.None;
				AnimationComponent?.EndPose(this);
				SetPhysicsProcess(IsStaggerPending);
				EmitSignalStaggerEnded();
			},
			out var lease);

		if (result != ActorActionRequestResult.Success)
		{
			return false;
		}

		_pendingStagger = 0;
		_staggerLease = lease;
		_staggerRemaining = duration;
		_staggerElapsed = 0;
		AnimationComponent?.BeginPose(this, AnimationProfile?.StaggerClip ?? "", 0.05f);
		SetPhysicsProcess(true);
		EmitSignalStaggerStarted(duration);
		return true;
	}

	public override void _PhysicsProcess(double delta)
	{
		if (IsStaggerPending) StartPendingStagger();
		if (_staggerRemaining > 0)
		{
			_staggerRemaining -= (float)delta;
			AnimationComponent?.SamplePose(this, System.Math.Max(0, _staggerElapsed += delta));
			if (_staggerRemaining <= 0)
			{
				_staggerRemaining = 0;
				if (IsLeaseCurrent(_staggerLease))
				{
					AnimationComponent?.EndPose(this);
					Release(_staggerLease);
					_staggerLease = ActorActionLease.None;
					EmitSignalStaggerEnded();
				}
				SetPhysicsProcess(false);
			}
		}
	}

	/// <summary>
	/// One idle tick passes first: an action in two parts, such as a bite and the hop back after it, starts its second part
	/// in the tick after the first ended.
	/// </summary>
	private void StartPendingStagger()
	{
		bool idle = !DefersStagger && !IsStatusLocked;
		if (idle && _wasIdle) TryStagger(_pendingStagger);
		_wasIdle = idle;
	}

	/// <summary>
	/// Take the actor's action if the current one yields to <paramref name="kind"/>. A <paramref name="refire"/> is the
	/// next shot of a weapon that holds its aim (<see cref="AttackController.CanRefire"/>) or the hero's class move: with
	/// recovery cancels it may also replace the other attack kind's recovery, so a plain shot follows a special one and back.
	/// </summary>
	public ActorActionRequestResult TryAcquire(
		ActorActionKind kind,
		ActorActionPhase phase,
		Action<ActionInterruptReason> onInterrupted,
		out ActorActionLease lease,
		bool refire = false)
	{
		lease = ActorActionLease.None;

		if (Disabled || IsStatusLocked) return ActorActionRequestResult.Disabled;

		if (kind == ActorActionKind.None)
		{
			return ActorActionRequestResult.InvalidDefinition;
		}

		bool finishesFirst = StaggersAfterAction && CurrentPhase == ActorActionPhase.WindUp && kind is ActorActionKind.Guard or ActorActionKind.Dodge;
		if (IsUnstoppable || finishesFirst || !CanTransition(CurrentKind, CurrentPhase, kind, RecoveryCancels, refire))
		{
			return ActorActionRequestResult.Busy;
		}

		// Allowed transition: synchronously interrupt existing owner
		CancelCurrent(ActionInterruptReason.NewAction);

		CurrentGeneration++;
		_leaseSequence++;
		CurrentKind = kind;
		CurrentPhase = phase;
		_currentOnInterrupted = onInterrupted;
		CurrentLease = new ActorActionLease(CurrentGeneration, kind, _leaseSequence);
		lease = CurrentLease;

		if (CombatTrace.Enabled) CombatTrace.Write(this, "action.acquired", ("kind", kind.ToString()), ("phase", phase.ToString()), ("lease", lease.LeaseId));
		EmitSignalActionAcquired((int)kind, (int)phase);
		return ActorActionRequestResult.Success;
	}

	public void ReportPhase(ActorActionLease lease, ActorActionPhase phase)
	{
		if (!IsLeaseCurrent(lease)) return;
		if (CurrentPhase != phase && CombatTrace.Enabled) CombatTrace.Write(this, "action.phase", ("kind", CurrentKind.ToString()), ("phase", phase.ToString()), ("lease", lease.LeaseId));
		CurrentPhase = phase;
	}

	public void Release(ActorActionLease lease)
	{
		if (!IsLeaseCurrent(lease)) return;
		var oldKind = CurrentKind;
		CurrentGeneration++;
		CurrentLease = ActorActionLease.None;
		CurrentKind = ActorActionKind.None;
		CurrentPhase = ActorActionPhase.None;
		_actionArmored = IsUnstoppable = false;
		_currentOnInterrupted = null;

		if (CombatTrace.Enabled) CombatTrace.Write(this, "action.released", ("kind", oldKind.ToString()));
		EmitSignalActionReleased((int)oldKind);
	}

	public void CancelCurrent(ActionInterruptReason reason)
	{
		if (CurrentKind == ActorActionKind.None) return;
		var oldCallback = _currentOnInterrupted;
		var oldKind = CurrentKind;
		CurrentGeneration++;
		CurrentLease = ActorActionLease.None;
		CurrentKind = ActorActionKind.None;
		CurrentPhase = ActorActionPhase.None;
		_actionArmored = IsUnstoppable = false;
		_currentOnInterrupted = null;

		if (CombatTrace.Enabled) CombatTrace.Write(this, "action.interrupted", ("kind", oldKind.ToString()), ("reason", reason.ToString()));
		oldCallback?.Invoke(reason);
		EmitSignalActionInterrupted((int)oldKind, (int)reason);
	}

	public bool IsLeaseCurrent(ActorActionLease lease)
	{
		return lease.IsValid
			&& lease.LeaseId == CurrentLease.LeaseId
			&& lease.Generation == CurrentGeneration
			&& lease.Kind == CurrentKind;
	}

	/// <summary>
	/// The transition table; see <see cref="RecoveryCancels"/> for the recovery entries and <see cref="TryAcquire"/> for a
	/// <paramref name="refire"/>.
	/// </summary>
	public static bool CanTransition(
		ActorActionKind currentKind,
		ActorActionPhase currentPhase,
		ActorActionKind newKind,
		bool recoveryCancels,
		bool refire = false)
	{
		if (currentKind == ActorActionKind.None) return true;

		// Forced reaction (damage, stagger, death) overrides all voluntary actions
		if (newKind == ActorActionKind.ForcedReaction) return true;
		if (currentKind == ActorActionKind.ForcedReaction) return false;

		// Item use: committed channel denies voluntary cancellation
		if (currentKind == ActorActionKind.ItemUse) return false;

		// Wind-up yields to dodge or guard and recovery to dodge; active contact stays committed. With recovery
		// cancels, the next primary step may also replace primary recovery, and a refire may
		// replace either weapon attack's recovery. A class move always finishes its own.
		if (currentKind.IsAttack())
		{
			return currentPhase switch
			{
				ActorActionPhase.WindUp => newKind is ActorActionKind.Dodge or ActorActionKind.Guard,
				ActorActionPhase.Recovery => newKind == ActorActionKind.Dodge
					|| (recoveryCancels && currentKind != ActorActionKind.ClassAction
						&& (newKind == currentKind || (refire && newKind.IsAttack()))),
				_ => false
			};
		}

		// Held guard: dodge may replace it
		if (currentKind == ActorActionKind.Guard)
		{
			return newKind == ActorActionKind.Dodge;
		}

		if (currentKind == ActorActionKind.Dash)
		{
			return currentPhase switch
			{
				ActorActionPhase.WindUp => newKind is ActorActionKind.Dodge or ActorActionKind.Guard,
				ActorActionPhase.Recovery => newKind == ActorActionKind.Dodge
					|| (recoveryCancels && newKind == ActorActionKind.PrimaryAttack),
				_ => false
			};
		}

		// World interaction: release, movement, combat or quick item cancels
		if (currentKind == ActorActionKind.WorldInteraction)
		{
			return true;
		}

		return false;
	}
}