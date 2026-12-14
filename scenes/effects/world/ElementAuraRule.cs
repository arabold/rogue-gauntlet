using Godot;

/// <summary>An aura rule that shows one of the five element auras, whose colors match the element everywhere else.</summary>
[GlobalClass]
public abstract partial class ElementAuraRule : ItemAuraRule
{
	[Export] public WorldEffectDefinition Fire { get; set; }
	[Export] public WorldEffectDefinition Water { get; set; }
	[Export] public WorldEffectDefinition Earth { get; set; }
	[Export] public WorldEffectDefinition Air { get; set; }
	[Export] public WorldEffectDefinition Arcane { get; set; }

	/// <summary>The aura of <paramref name="element"/>; null for physical.</summary>
	protected WorldEffectDefinition For(DamageElement element) => element switch
	{
		DamageElement.Fire => Fire,
		DamageElement.Water => Water,
		DamageElement.Earth => Earth,
		DamageElement.Air => Air,
		DamageElement.Arcane => Arcane,
		_ => null,
	};
}