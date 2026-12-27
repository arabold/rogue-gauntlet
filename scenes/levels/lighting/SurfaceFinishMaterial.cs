using Godot;

/// <summary>
/// A tile's or prop's authored <see cref="BaseMaterial3D"/> drawn as a dungeon surface: the same color, with each
/// face's material response, from the kind baked into it, and the world-anchored relief; or plain and matte where
/// its world draws without surface detail (<see cref="SurfaceFinishMaterials"/> picks the shader, and the material
/// holds both shaders' values). Effects that fade or restyle a tile go through <see cref="SourceOf"/> and work on the
/// authored material.
/// </summary>
public partial class SurfaceFinishMaterial : ShaderMaterial
{
	private static readonly StringName AlbedoTexture = "albedo_texture", Albedo = "albedo", Wetness = "wetness",
		Kinds = "kinds", KindDetail = "kind_detail", PlainRoughness = "plain_roughness", PlainMetallic = "plain_metallic",
		PlainSpecular = "plain_specular";

	/// <summary>An authored material this one renders: tiles that look alike share one surface. Never modified.</summary>
	[Export] public BaseMaterial3D Source { get; set; }

	/// <summary>The standard material a surface looks like: a finished material's source, or the material itself.</summary>
	public static Material SourceOf(Material material) => material is SurfaceFinishMaterial finished ? finished.Source : material;

	/// <summary>
	/// What the surface shader reproduces: an opaque, textured, back-culled color. Anything else (glass, flames, glowing
	/// crystals) keeps its authored material.
	/// </summary>
	public static bool Supports(BaseMaterial3D source) =>
		source.ShadingMode == BaseMaterial3D.ShadingModeEnum.PerPixel
		&& source.Transparency == BaseMaterial3D.TransparencyEnum.Disabled
		&& source.CullMode == BaseMaterial3D.CullModeEnum.Back
		&& source.TextureFilter is BaseMaterial3D.TextureFilterEnum.Linear or BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps
		&& !source.NormalEnabled && !source.EmissionEnabled && !source.DetailEnabled && !source.VertexColorUseAsAlbedo
		&& source.RoughnessTexture == null && source.MetallicTexture == null
		&& !source.Uv1Triplanar && source.Uv1Scale == Vector3.One && source.Uv1Offset == Vector3.Zero && source.NextPass == null;

	/// <summary>
	/// A private copy of <paramref name="kinds"/>' surface showing <paramref name="source"/>'s color, finished by the
	/// material kind baked into each face. Faces of no kind keep the source's own roughness and metal, and so does the
	/// metal of the plain surface.
	/// </summary>
	public static SurfaceFinishMaterial Create(BaseMaterial3D source, MaterialKindProfile kinds)
	{
		var material = new SurfaceFinishMaterial { Shader = kinds.Surface.Shader, Source = source, RenderPriority = source.RenderPriority };
		foreach (var template in new[] { kinds.Surface, kinds.Goo })
		foreach (var uniform in template?.Shader.GetShaderUniformList() ?? [])
		{
			StringName name = uniform.AsGodotDictionary()["name"].AsStringName();
			Variant value = template.GetShaderParameter(name);
			if (value.VariantType != Variant.Type.Nil) material.SetShaderParameter(name, value);
		}
		material.SetShaderParameter(AlbedoTexture, source.AlbedoTexture);
		material.SetShaderParameter(Albedo, source.AlbedoColor);
		var (response, detail) = kinds.Tables();
		response[(int)MaterialKind.None] = new Vector4(0, source.Roughness, source.Metallic, 0);
		material.SetShaderParameter(Kinds, response);
		material.SetShaderParameter(KindDetail, detail);
		material.SetShaderParameter(PlainRoughness, kinds.PlainRoughness);
		material.SetShaderParameter(PlainMetallic, source.Metallic);
		material.SetShaderParameter(PlainSpecular, kinds.PlainSpecular);
		return material;
	}

	/// <summary>How wet the surface's world is, from dry (0) to soaked (1).</summary>
	public void SetWetness(float wetness) => SetShaderParameter(Wetness, wetness);
}
