using Godot;

/// <summary>
/// Lighting for a normal floor, a dark floor with a held light, or a dark floor where only what is within reach shows.
/// </summary>
[GlobalClass]
public partial class PlayerLightProfile : Resource
{
	/// <summary>Color of both lights, such as a torch's warmth on a dark floor, where no fixture or grade gives any.</summary>
	[Export] public Color Color { get; set; } = new(0.89f, 0.91f, 1f);
	/// <summary>Brightness the flicker multiplies.</summary>
	[Export(PropertyHint.Range, "0,16,0.01,or_greater")] public float Energy { get; set; } = 1f;
	[Export(PropertyHint.Range, "0,64,0.1,or_greater")] public float Range { get; set; } = 25f;
	[Export(PropertyHint.ExpEasing, "attenuation")] public float Attenuation { get; set; } = 1f;
	/// <summary>Unassigned holds the light steady.</summary>
	[Export] public FlickerProfile Flicker { get; set; }
	/// <summary>Rendering layers illuminated by the equipped or standalone forward light.</summary>
	[Export(PropertyHint.Layers3DRender)] public uint LightLayers { get; set; } = 4293919231;

	[Export(PropertyHint.Range, "0,16,0.01,or_greater")] public float HighlightEnergy { get; set; } = 1f;
	[Export(PropertyHint.Range, "0,64,0.1,or_greater")] public float HighlightRange { get; set; } = 30f;
	[Export(PropertyHint.ExpEasing, "attenuation")] public float HighlightAttenuation { get; set; }
	/// <summary>Shine on metal and gloss. A light that reaches the floor needs none: it would glare on wet tiles.</summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float HighlightSpecular { get; set; } = .35f;
	[Export(PropertyHint.Layers3DRender)] public uint HighlightLayers { get; set; } = 4 | 8 | 32 | 64 | 128;
	/// <summary>Where the highlight hangs from the player, in world directions, so it stays put as the hero turns. Higher
	/// spreads it wider and flatter; toward the camera (+X, +Z) it reaches faces and bodies, not only heads.</summary>
	[Export] public Vector3 HighlightOffset { get; set; } = Vector3.Up * 10f;
}