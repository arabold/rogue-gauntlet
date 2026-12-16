using Godot;
using System;

/// <summary>How a <see cref="StatModifier"/> combines with a stat's resolved base value.</summary>
public enum ModifierOp
{
	/// <summary>Added to the base before any percentage scaling.</summary>
	Flat,
	/// <summary>A fraction (0.6 = +60%) summed with other percent modifiers, applied after flats.</summary>
	Percent,
}

/// <summary>
/// A single composable change to one <see cref="StatType"/>: the atomic unit shared by
/// buffs and item affixes. <see cref="PlayerStats"/> resolves a stat as
/// (base + sum of flat modifiers) * (1 + sum of percent modifiers).
/// </summary>
[Tool]
[GlobalClass]
public partial class StatModifier : Resource
{
	[Export] public StatType Stat { get; set; }
	[Export] public ModifierOp Op { get; set; } = ModifierOp.Flat;
	[Export] public float Value { get; set; }

	/// <summary>A defined stat and operation with a finite value.</summary>
	public bool IsValid => Enum.IsDefined(Stat) && Enum.IsDefined(Op) && float.IsFinite(Value);

	/// <summary>True when <see cref="Value"/> is a fraction shown as a percentage, e.g. 0.1 for +10%.</summary>
	public bool IsFraction => Op == ModifierOp.Percent || Stat == StatType.CritChance || ResistanceRules.IsResistance(Stat)
		|| WeaponElement.ForStat(Stat) != DamageElement.None;

	/// <summary>The rounding step for rolled and scaled values: whole percents for fractions, else whole points.</summary>
	public float Unit => IsFraction ? 0.01f : 1f;

	/// <summary><paramref name="value"/> rounded half away from zero to <see cref="Unit"/>.</summary>
	public float Round(float value) => MathF.Round(value / Unit, MidpointRounding.AwayFromZero) * Unit;

	/// <summary>The signed value as players read it, in whole points or whole percents: "+3", "-15" or "+10%".</summary>
	public string FormatValue() => FormatValue(Value, IsFraction);

	public static string FormatValue(float value, bool isFraction)
	{
		float shown = MathF.Round(isFraction ? value * 100 : value, MidpointRounding.AwayFromZero);
		return $"{(shown < 0 ? "" : "+")}{shown:0}{(isFraction ? "%" : "")}";
	}
}