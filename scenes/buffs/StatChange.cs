using Godot;
using System.Collections.Generic;

/// <summary>
/// Raises or lowers stats while it lasts: stat potions, the stat scrolls, rage, weakness and equipment. Its modifiers
/// register under the activation, not this entry, so two overlapping drinks of one potion each reverse only their own.
/// </summary>
[Tool]
[GlobalClass]
public partial class StatChange : LastingEffect
{
	[Export] public StatModifier[] Modifiers { get; set; } = [];

	/// <summary>Valid with at least one modifier, every one of them changing its stat.</summary>
	public override bool IsValid
	{
		get
		{
			if (!base.IsValid || Modifiers is not { Length: > 0 }) return false;
			foreach (StatModifier modifier in Modifiers)
				if (modifier?.IsValid != true || modifier.Value == 0f) return false;
			return true;
		}
	}

	protected override StatType? LineStat => Modifiers is [{ } first, ..] ? first.Stat : null;

	/// <summary>The size of its changes together; entries of one look change the same stats, so their sizes compare.</summary>
	public override float Strength(int level)
	{
		float strength = 0;
		foreach (StatModifier modifier in Modifiers) strength += Mathf.Abs(modifier.Value);
		return strength;
	}

	public override void OnApply(ActiveBuff activation) => activation.Target.Modifiers?.AddModifiers(activation, Modifiers);

	public override void OnRemove(ActiveBuff activation) => activation.Target.Modifiers?.RemoveModifiersFrom(activation);

	public override bool CanApplyTo(IBuffTarget target) => base.CanApplyTo(target)
		&& target?.Modifiers != null && target.Modifiers.SupportsModifiers(Modifiers);

	public override LastingEffectSaveData CaptureSaveData(ActiveBuff activation, int level) => new SaveData(ItemSaveCodec.CaptureModifiers(Modifiers));

	/// <summary>A save's stat change: its modifiers, rebuilt and checked as an item's are.</summary>
	public sealed record SaveData(List<StatModifierSaveData> Modifiers) : LastingEffectSaveData
	{
		public override LastingEffect CreateEffect() => new StatChange { Modifiers = ItemSaveCodec.BuildModifiers(Modifiers) };
	}
}