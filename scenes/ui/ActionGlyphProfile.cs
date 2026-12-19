using Godot;

/// <summary>
/// The gold glyphs of the touch technique button (K), drawn by the UI kit (<c>asset-studio/ui/ui_kit.py</c>): a melee
/// technique, a crossbow's bolt shot or a spell. It is the one action without a slot of its own: the hand slots show
/// what each hand holds, and that says what the hand does.
/// </summary>
[Tool, GlobalClass]
public partial class ActionGlyphProfile : Resource
{
	[Export] public Texture2D Technique { get; set; }
	[Export] public Texture2D Bolt { get; set; }
	[Export] public Texture2D Cast { get; set; }

	/// <summary>The glyph of the main hand's technique, or null for no technique.</summary>
	public Texture2D For(IPlayerAction action) => action switch
	{
		SpellCastAction => Cast,
		BoltShotAction => Bolt,
		MartialTechniqueAction => Technique,
		_ => null,
	};
}