using Godot;

/// <summary>
/// A pool of magic around its target that takes damage in place of health: whatever still gets through resistances and
/// armor drains the ward first, and a drained ward ends early. The Mage's protective burst leaves one.
/// </summary>
[Tool]
[GlobalClass]
public partial class WardEffect : LastingEffect
{
	/// <summary>The pool, as a share of the target's maximum health.</summary>
	[Export(PropertyHint.Range, "0.01,2,0.01,or_greater")] public float HealthShare { get; set; } = 0.1f;

	/// <summary>A saved ward's remaining pool, in place of the share; none for an authored ward.</summary>
	private float? _savedPool;

	internal static float Remaining(ActiveBuff active) => active.State is Pool pool ? pool.Remaining : 0;

	public override bool IsValid => base.IsValid && float.IsFinite(HealthShare) && HealthShare > 0
		&& (_savedPool is not { } pool || (float.IsFinite(pool) && pool > 0));

	public override bool CanApplyTo(IBuffTarget target) => base.CanApplyTo(target) && target?.HurtBox != null && target.Health != null;

	public override void OnApply(ActiveBuff activation)
	{
		var ward = new Pool(activation, _savedPool ?? activation.Target.Health.MaxHealth * HealthShare);
		activation.State = ward;
		activation.Target.HurtBox.InstallShield(ward);
	}

	public override void OnRemove(ActiveBuff activation)
	{
		if (activation.State is Pool ward && IsInstanceValid(activation.Target.HurtBox)) activation.Target.HurtBox.RemoveShield(ward);
		activation.State = null;
	}

	public override LastingEffectSaveData CaptureSaveData(ActiveBuff activation) =>
		new SaveData(((Pool)activation.State).Remaining);

	/// <summary>
	/// A save's ward: the damage its pool still takes, so loading refunds no spent protection and it does not matter whether
	/// effects on maximum health are restored before or after it.
	/// </summary>
	public sealed record SaveData(float Pool) : LastingEffectSaveData
	{
		public override LastingEffect CreateEffect() => new WardEffect { _savedPool = Pool };
	}

	public override string Describe(int level = 0, AttackStats hit = default, int hits = 1, float powerScale = 1f) =>
		$"Shields you from damage worth {HealthShare:P0} of your health for {ScaledAmountAt(level, powerScale):0.#} s";

	/// <summary>One activation's remaining pool.</summary>
	private sealed class Pool(ActiveBuff activation, float remaining) : ICombatShield
	{
		public float Remaining => remaining;

		public float Absorb(float damage)
		{
			float absorbed = Mathf.Min(Mathf.Max(0, damage), remaining);
			remaining -= absorbed;
			if (remaining <= 0)
			{
				// The activation goes on its controller's next tick; a spent pool must not shield from another hit before then.
				activation.Target.HurtBox.RemoveShield(this);
				activation.Expire();
			}
			return absorbed;
		}

		/// <summary>Another shield took its place.</summary>
		public void End() => activation.Expire();
	}
}