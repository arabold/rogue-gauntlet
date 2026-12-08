using Godot;

/// <summary>
/// Shared palette-driven world burst backed by clean sigil/streak shaders and tinted motes. Layers whose material
/// authors a <c>tint</c> take <see cref="Tint"/> and <see cref="Brightness"/>; others, such as Blessed's starburst,
/// keep their own colours.
/// </summary>
[GlobalClass]
public partial class TintedWorldEffect : WorldEffectInstance
{
	[Export] public Color Tint { get; set; } = Colors.White;
	[Export] public Color Highlight { get; set; } = Colors.White;
	[Export(PropertyHint.Range, "0.2,4.0,0.05")] public float Brightness { get; set; } = 1.5f;
	[Export(PropertyHint.Range, "0.1,3.0,0.05")] public float LightEnergy { get; set; } = 0.9f;
	[Export(PropertyHint.Range, "0.4,2.5,0.05")] public float VisualScale { get; set; } = 1.0f;

	public override void Start(WorldEffectHost host, uint seed)
	{
		Vector3 layerScale = new(VisualScale, Mathf.Lerp(1f, VisualScale, 0.5f), VisualScale);
		foreach (var layer in Layers) layer.Scale *= layerScale;
		if (AccentLight != null)
		{
			AccentLight.LightColor = Tint;
			AccentLight.LightEnergy = LightEnergy;
		}
		TintEmitters(Tint, Highlight);
		base.Start(host, seed);
		foreach (var layer in Layers)
		{
			var material = (ShaderMaterial)layer.MaterialOverride;
			Variant authoredTint = material.GetShaderParameter("tint");
			if (authoredTint.VariantType != Variant.Type.Color) continue;
			material.SetShaderParameter("tint", Tint with { A = authoredTint.AsColor().A });
			material.SetShaderParameter("brightness", Brightness);
		}
	}
}