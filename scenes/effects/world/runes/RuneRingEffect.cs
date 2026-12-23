using Godot;

/// <summary>The approved scroll reading ring, shared by gameplay and the appearance workbench.</summary>
[GlobalClass]
public partial class RuneRingEffect : WorldEffectInstance
{
	[Export] public Node3D GlyphRing { get; set; }
	[Export] public MeshInstance3D[] Glyphs { get; set; } = [];
	[Export] public MeshInstance3D Band { get; set; }
	[Export] public MeshInstance3D Wave { get; set; }
	private static readonly StringName Dissolution = "dissolution";
	private static readonly StringName ReleaseAmount = "release_amount";
	private ItemAppearance _appearance;
	public bool Configure(ItemAppearance appearance)
	{
		_appearance = appearance;
		foreach (var glyph in Glyphs) glyph.Mesh = appearance?.GlyphMesh;
		return appearance?.GlyphMesh != null;
	}
	public override bool Validate(SurfaceAppearanceController controller) => _appearance?.GlyphMesh != null && GlyphRing != null && Band != null && Wave != null && Glyphs.Length > 0 && base.Validate(controller);
	public override void Start(WorldEffectHost host, uint seed)
	{
		base.Start(host, seed);
		foreach (var layer in Layers)
		{
			var material = (ShaderMaterial)layer.MaterialOverride;
			Color tint = material.GetShaderParameter("tint").AsColor();
			material.SetShaderParameter("tint", new Color(_appearance.GlyphColor, tint.A));
		}
		if (AccentLight != null) AccentLight.LightColor = _appearance.GlyphColor;
	}
	/// <summary>Lift the intact band before the characters separate and pass their light to the airborne wave.</summary>
	protected override void ApplyVisuals()
	{
		base.ApplyVisuals();
		float time = VisualTime / Duration;
		float rise = Mathf.SmoothStep(0, 0.67f, time);
		float release = Mathf.Clamp((time - 0.67f) / 0.33f, 0, 1);
		float radius = 1.38f + 0.14f * rise;
		GlyphRing.Position = Vector3.Up * (0.52f + 1.24f * rise + 0.25f * release);
		GlyphRing.Rotation = Vector3.Up * (3.6f * time + 0.38f * rise);
		Band.Scale = new Vector3(radius, 1, radius);
		Band.Visible = release < 0.21f;
		((ShaderMaterial)Band.MaterialOverride).SetShaderParameter(Dissolution, Mathf.SmoothStep(0, 0.21f, release));

		float spread = 1 - Mathf.Pow(1 - release, 3);
		for (int i = 0; i < Glyphs.Length; i++)
		{
			float angle = Mathf.Tau * i / Glyphs.Length;
			var glyph = Glyphs[i];
			glyph.Position = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle)) * (radius + 0.017f + 2.1f * spread);
			glyph.Rotation = Vector3.Up * angle;
			glyph.Scale = Vector3.One * (0.60f + 0.08f * spread);
			((ShaderMaterial)glyph.MaterialOverride).SetShaderParameter(Dissolution, Mathf.Min(1, release * 2.2f));
		}

		// Preserve the launch speed, then coast through the ripple's staggered fade.
		float travel = release + 0.4f * spread;
		Wave.Visible = release > 0 && release < 1;
		Wave.Scale = Vector3.One * ((radius + 3.4f * travel) / 0.87f);
		((ShaderMaterial)Wave.MaterialOverride).SetShaderParameter(ReleaseAmount, release);
		if (AccentLight != null) AccentLight.LightEnergy *= 1 + 1.8f * Mathf.Exp(-Mathf.Abs(time - 0.67f) * 36);
	}
}