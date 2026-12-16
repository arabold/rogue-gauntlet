using Godot;
using System;

/// <summary>
/// How heavy a body armor or helmet is. Heavier pieces carry more armor; a heavy body piece slows its wearer and a light
/// one quickens them (<see cref="Armor.SpeedModifier"/>), and heavier body armor shortens the dodge
/// (<see cref="Armor.DodgeDistanceModifier"/>). The balance model sizes all three from the weight; the game has no passive
/// evasion, so footwork is movement.
/// </summary>
public enum ArmorWeight
{
	Light,
	Medium,
	Heavy,
}

[Tool]
[GlobalClass]
public partial class Armor : EquipableItem
{
	/// <summary>The weight class the balance model sizes this body armor or helmet for; shields ignore it.</summary>
	[Export] public ArmorWeight Weight { get; set => SetValue(ref field, value); } = ArmorWeight.Medium;
	/// <summary>
	/// Body armor's or a helmet's model on the hero. Body armor is a whole suit, its own arms and legs included, exported
	/// skinned on the hero rig: its meshes move onto the hero's own skeleton and bend with the body
	/// (<see cref="WornEquipment"/>). A helmet may be skinned too, or rigid in the head bone's rest frame (+Z forward).
	/// <see cref="Item.Scene"/> stays the pickup and inventory model (a suit's torso alone). Unassigned, nothing shows.
	/// </summary>
	[Export] public PackedScene WornScene { get; set => SetValue(ref field, value); }
	/// <summary>
	/// Parts of the hero's model this piece covers and hides while worn, named like the model's nodes end
	/// (<c>Hair</c>, <c>Ears</c>, <c>Arms</c>, <c>Legs</c>): a helmet hides the hair it would otherwise
	/// poke through, and a body armor suit hides the hero's arms and legs for its own. Hidden hair shows the head's scalp
	/// in its place.
	/// </summary>
	[Export] public string[] HiddenModelParts { get; set => SetValue(ref field, value ?? []); } = [];
	/// <summary>
	/// Authored armor bonus at quality scale 1. Stacks up with other items' armor bonus; the wearer gets
	/// <see cref="ScaledArmorPoints"/>.
	/// </summary>
	[Export] public int ArmorPoints { get; set => SetValue(ref field, value); } = 0;
	/// <summary>Armor bonus after quality scaling, rounded to whole points.</summary>
	public int ScaledArmorPoints => (int)ScaleWhole(ArmorPoints);
	/// <summary>
	/// The element this piece's own material resists (a polar bear's pelt frost, <see cref="DamageElement.Water"/>), by
	/// <see cref="BaseResistance"/>. Physical damage and arcane resist nothing (<see cref="ResistanceRules"/>).
	/// </summary>
	[Export] public DamageElement ResistedElement { get; set => SetValue(ref field, value); } = DamageElement.None;
	/// <summary>
	/// The piece's own resistance to <see cref="ResistedElement"/>, a fraction like a resistance affix's, which adds to it.
	/// Part of the base, so quality does not scale it and it shows as soon as the item's stats are known.
	/// </summary>
	[Export(PropertyHint.Range, "0,0.5,0.05")] public float BaseResistance { get; set => SetValue(ref field, value); }
	/// <summary>
	/// Speed modifier for this armor. Quality does not scale it.
	/// </summary>
	[Export] public float SpeedModifier { get; set => SetValue(ref field, value); } = 1.0f;
	/// <summary>Share of the dodge's distance this armor allows, as a multiplier (0.5 halves it). Quality does not scale it.</summary>
	[Export] public float DodgeDistanceModifier { get; set => SetValue(ref field, value); } = 1.0f;

	/// <summary>The strongest combined resistance gets the slot badge. The details list every contribution.</summary>
	public DamageElement StrongestResistance
	{
		get
		{
			var strongest = BaseResistance > 0 ? ResistedElement : DamageElement.None;
			float best = BaseResistance;
			// Each resistance family can roll only once. Its bonus adds to the matching material.
			foreach (var modifier in AffixModifiers)
			{
				if (ResistanceRules.Element(modifier.Stat) is not { } element) continue;
				float total = modifier.Value + (element == ResistedElement ? BaseResistance : 0);
				if (total <= best) continue;
				best = total;
				strongest = element;
			}
			return strongest;
		}
	}

	protected override System.Collections.Generic.IEnumerable<StatModifier> BuildIntrinsicModifiers()
	{
		yield return new StatModifier { Stat = StatType.Armor, Op = ModifierOp.Flat, Value = ScaledArmorPoints };
		// SpeedModifier are authored as multipliers (1.0 = no change), so a
		// value of 0.9 becomes a -10% percent modifier.
		yield return new StatModifier { Stat = StatType.Speed, Op = ModifierOp.Percent, Value = SpeedModifier - 1f };
		yield return new StatModifier { Stat = StatType.DodgeDistance, Op = ModifierOp.Percent, Value = DodgeDistanceModifier - 1f };
		if (BaseResistance != 0 && ResistanceRules.Stat(ResistedElement) is { } resistance)
			yield return new StatModifier { Stat = resistance, Op = ModifierOp.Flat, Value = BaseResistance };
	}
}