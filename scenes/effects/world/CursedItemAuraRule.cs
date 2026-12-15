using Godot;

/// <summary>A known curse shows its aura; an unknown curse never reveals itself.</summary>
[GlobalClass]
public partial class CursedItemAuraRule : ItemAuraRule
{
	[Export] public WorldEffectDefinition Effect { get; set; }

	public override WorldEffectDefinition Resolve(Item item) => item is ICursable { IsCursed: true, CurseStatusKnown: true } ? Effect : null;
}