using Godot;

/// <summary>
/// A look with no rule of its own: the debug menu's previews hold it (burning, iron and stone skin) so a look shows
/// without its effect. Never authored; <see cref="BuffController.HoldLook"/> makes it.
/// </summary>
[Tool]
public sealed partial class LookOnlyEffect : LastingEffect
{
	/// <summary>Valid only with the look it shows.</summary>
	public override bool IsValid => base.IsValid && Look != null;

	protected override bool Apply(IBuffTarget target, in EffectContext context) => false;

	public override LastingEffectSaveData CaptureSaveData(ActiveBuff activation) => new SaveData();

	/// <summary>A save's look held alone: nothing beyond the look, which every activation saves.</summary>
	public sealed record SaveData : LastingEffectSaveData
	{
		public override LastingEffect CreateEffect() => new LookOnlyEffect();
	}

	public override string Describe(int level = 0, AttackStats hit = default, int hits = 1, float powerScale = 1f) => "";
}
