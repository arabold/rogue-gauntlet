using Godot;

/// <summary>The hero as they stand in the world, in their worn gear, on a page of the run menu.</summary>
public partial class HeroFigure : SubViewportContainer
{
	[Export] public HeroShowcase Showcase { get; set; }
	/// <summary>The hero shown when the run has no class, as when the gameplay scene runs on its own.</summary>
	[Export] public CharacterClass FallbackClass { get; set; }

	private CharacterClass Class => GameSession.Instance?.ActiveCharacterClass ?? FallbackClass;

	/// <summary>The hero's class by name: "Knight".</summary>
	public string ClassName => Class.DisplayName;

	public void Show(Player player) => Showcase.Show(Class, player.Inventory);

	public void Clear() => Showcase.Clear();
}