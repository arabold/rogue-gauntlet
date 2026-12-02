using Godot;

/// <summary>
/// A timed or permanent effect applied to an actor. A plain <see cref="Buff"/> with only a
/// <see cref="Condition"/> is a status with no behavior of its own, such as blindness or confusion:
/// the systems that care react to the condition. Subclasses add behavior with a magnitude on apply,
/// tick or removal (healing, poison, stat modifiers, game speed).
/// </summary>
[Tool]
[GlobalClass]
public partial class Buff : Resource
{
    [Export] public string Name;
    /// <summary>
    /// Duration of the buff in seconds. A value of 0 means the buff is permanent.
    /// </summary>
    [Export] public float Duration = 1f;
    /// <summary>
    /// Status imposed while this buff is active, e.g. poisoned. Null for buffs without one (most stat buffs).
    /// </summary>
    [Export] public StatusCondition Condition { get; set; }
    /// <summary>
    /// Whether applying this buff ends its target's afflictions, as healing does: every timed activation of a
    /// <see cref="StatusCondition.Harmful"/> condition (see <see cref="BuffController.CureAfflictions"/>).
    /// </summary>
    [Export] public bool CuresAfflictions { get; set; }
	/// <summary>Whether a repeated application refreshes the current activation or creates another.</summary>
	[Export] public BuffStacking Stacking { get; set; }
	/// <summary>
	/// The step a repeated application deepens into: applying this buff to a target already under it ends that
	/// activation and applies <see cref="EscalatesTo"/> instead, which may escalate in turn. Each application then
	/// deepens a chain of steps by one while the target stays under it (a ghost's chill: slowed, slower, slowest,
	/// frozen), and the chain starts over at its first step once the step it reached has ended. The last step is the
	/// peak: applications while it lasts change nothing, so repeated hits cannot hold it on. Every later step must be
	/// timed. Empty for an ordinary buff, which follows its <see cref="Stacking"/>.
	/// </summary>
	[Export] public Buff EscalatesTo { get; set; }

	/// <summary>Saved as its own file, so it has a stable identity that saves and refreshes can name.</summary>
	public bool HasSavedIdentity => !string.IsNullOrEmpty(ResourcePath) && !IsBuiltIn();

	/// <summary>
	/// The identity repeated applications refresh under: the definition's file, so every source of the same venom shares
	/// one activation. Empty for stacking buffs, and for a refreshing buff without a file (which cannot be applied).
	/// </summary>
	public string RefreshKey => Stacking == BuffStacking.Refresh && HasSavedIdentity ? ResourcePath : "";

	/// <summary>
	/// Authoring rules every source can check: a finite duration, a file for a refreshing buff, and an escalation chain
	/// that ends (see <see cref="EscalatesTo"/>).
	/// </summary>
	public virtual bool IsValid => float.IsFinite(Duration) && Duration >= 0 && System.Enum.IsDefined(Stacking)
		&& (Stacking != BuffStacking.Refresh || HasSavedIdentity) && HasValidEscalation;

	/// <summary>
	/// Whether the <see cref="EscalatesTo"/> chain ends without revisiting a step, and each later step is a valid timed buff:
	/// a permanent step would never let go.
	/// </summary>
	private bool HasValidEscalation
	{
		get
		{
			if (EscalatesTo == null) return true;
			var steps = new System.Collections.Generic.List<Buff> { this };
			for (var step = EscalatesTo; step != null; step = step.EscalatesTo)
			{
				if (steps.Contains(step)) return false;
				steps.Add(step);
			}
			for (int index = 1; index < steps.Count; index++)
				if (steps[index].Duration <= 0 || !steps[index].IsValid) return false;
			return true;
		}
	}

	/// <summary>Rejects targets that do not provide the capabilities required by this effect.</summary>
	public virtual bool CanApplyTo(IBuffTarget target) => target?.Health?.IsDead != true;

	/// <summary>Whether applying to <paramref name="target"/> would change anything; AI casters skip useless casts.</summary>
	public virtual bool IsUsefulOn(IBuffTarget target) => target?.Buffs?.HasEquivalent(this) == false;

    /// <summary>
    /// Starts the effect for one <paramref name="activation"/>. A buff is a shared definition that can be active
    /// several times at once, so register reversible effects under the activation, never under the buff itself.
    /// </summary>
    public virtual void OnApply(ActiveBuff activation)
    { }

    /// <summary>Reverses exactly what <see cref="OnApply"/> registered for <paramref name="activation"/>.</summary>
    public virtual void OnRemove(ActiveBuff activation)
    { }
}
