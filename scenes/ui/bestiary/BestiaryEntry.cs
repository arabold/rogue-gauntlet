using Godot;

/// <summary>
/// One page of the bestiary: the monster it describes, its field notes and portrait, and how the preview stages it. Pages
/// live only in the <see cref="BestiaryRoster"/>, which loads while the bestiary is open, so play never holds a portrait.
/// </summary>
[Tool]
[GlobalClass]
public partial class BestiaryEntry : Resource
{
	/// <summary>Name, resistances (shown as matchups) and the journal's ID. Forms sharing a definition share a page.</summary>
	[Export] public MonsterDefinition Monster { get; set; }
	/// <summary>Habitat, behavior and a useful tell; the page derives the elements, so the prose leaves them out.</summary>
	[Export(PropertyHint.MultilineText)] public string Description { get; set; } = "";
	/// <summary>A tightly cropped, transparent still of the equipped, awake monster.</summary>
	[Export] public Texture2D Portrait { get; set; }
	/// <summary>The equipped, awake monster the preview animates, loaded only while its page is selected.</summary>
	[Export(PropertyHint.File, "*.tscn")] public string Scene { get; set; } = "";
	/// <summary>Camera-local center (X, Y) and orthographic height (Z) enclosing the idle pose and every attack.</summary>
	[Export] public Vector3 Frame { get; set; } = new(0, 1, 3);
}