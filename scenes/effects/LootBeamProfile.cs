using Godot;

/// <summary>How one tier of loot stands out in its <see cref="LootBeam"/>.</summary>
[GlobalClass]
public partial class LootBeamProfile : Resource
{
	/// <summary>How far up the shaft fades out. Keep it well above the 4 m walls, or loot behind one is hidden.</summary>
	[Export(PropertyHint.Range, "4,16,0.5,suffix:m")] public float Height { get; set; } = 7.5f;
	/// <summary>Multiplies the shaft's width.</summary>
	[Export(PropertyHint.Range, "0.5,2,0.05")] public float Width { get; set; } = 1f;
	/// <summary>How bright the shaft and the pool on the floor are.</summary>
	[Export(PropertyHint.Range, "0,2,0.05")] public float Strength { get; set; } = 1f;
	/// <summary>The share of the scene's sparkles that rise.</summary>
	[Export(PropertyHint.Range, "0,1,0.05")] public float Sparkles { get; set; } = .5f;
}