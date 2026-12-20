using Godot;

/// <summary>
/// What a group of palette-atlas swatches is made of in one family of tiles: the atlas colors a model samples say
/// whether a pixel is stone, wood, iron or cloth, and this is that material's light response.
/// </summary>
[Tool]
[GlobalClass]
public partial class SwatchFinish : Resource
{
	/// <summary>The atlas swatches of this material, as column and row from the top left.</summary>
	[Export] public Godot.Collections.Array<Vector2I> Swatches { get; set; } = [];
	/// <summary>How strongly the world's grain shapes the surface: none for cloth, full for rough stone.</summary>
	[Export(PropertyHint.Range, "0,1.5,0.01")] public float Relief { get; set; } = 1f;
	[Export(PropertyHint.Range, "0,1,0.01")] public float Roughness { get; set; } = .85f;
	[Export(PropertyHint.Range, "0,1,0.01")] public float Metallic { get; set; }
	/// <summary>How much of the world's dampness the material holds.</summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float Damp { get; set; } = 1f;
	/// <summary>How strongly fine grit mottles the color: none for dressed stone, full for sand and earth.</summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float Grit { get; set; }
	/// <summary>
	/// The size of the material's grain against stone's, so materials differ in kind and not only in amount: 1 is
	/// stone's fine grain, several times that the broad shallow dents of beaten iron.
	/// </summary>
	[Export(PropertyHint.Range, "0.25,8,0.05")] public float GrainSize { get; set; } = 1f;
}
