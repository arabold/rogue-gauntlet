using Godot;

/// <summary>What bursts out of the contact when an element strikes a body, the same whoever cast it. Null leaves that element without one.</summary>
[Tool, GlobalClass]
public partial class ElementalImpactProfile : Resource
{
	[Export] public PackedScene Fire { get; set; }
	[Export] public PackedScene Earth { get; set; }
	[Export] public PackedScene Air { get; set; }
	[Export] public PackedScene Water { get; set; }
	[Export] public PackedScene Arcane { get; set; }

	public PackedScene For(DamageElement element) => element switch
	{
		DamageElement.Fire => Fire,
		DamageElement.Earth => Earth,
		DamageElement.Air => Air,
		DamageElement.Water => Water,
		DamageElement.Arcane => Arcane,
		_ => null
	};
}
