using Godot;

/// <summary>
/// A tile's or prop's authored <see cref="BaseMaterial3D"/> drawn by a dungeon surface shader: the same atlas color,
/// with each pixel's material response and the world-anchored relief. A mesh that carries material kinds is drawn by
/// the <see cref="MaterialKindProfile"/>'s shader and table (<see cref="CreateByKind"/>); any other by its
/// <see cref="SurfaceFinishProfile"/>'s swatch table (<see cref="Create"/>). Effects that fade or restyle a tile go
/// through <see cref="SourceOf"/> and work on the authored material.
/// </summary>
public partial class SurfaceFinishMaterial : ShaderMaterial
{
	/// <summary>Swatches the surface shader's table holds.</summary>
	public const int MaxSwatches = 32;
	private static readonly StringName AlbedoTexture = "albedo_texture", Albedo = "albedo", Specular = "specular",
		AtlasGrid = "atlas_grid", Swatches = "swatches", SwatchDetail = "swatch_detail", Wetness = "wetness",
		Polish = "polish", Kinds = "kinds", KindDetail = "kind_detail";
	/// <summary>The roughness tiles are imported with, and the gloss below which a tile keeps its own material.</summary>
	private const float MatteRoughness = .85f, GlossRoughness = .25f;

	/// <summary>An authored material this one renders: tiles that look alike share one surface. Never modified.</summary>
	[Export] public BaseMaterial3D Source { get; set; }

	/// <summary>The standard material a surface looks like: a finished material's source, or the material itself.</summary>
	public static Material SourceOf(Material material) => material is SurfaceFinishMaterial finished ? finished.Source : material;

	/// <summary>
	/// What the surface shaders reproduce: an opaque, textured, back-culled color. Anything else keeps its authored
	/// material and takes the profile's roughness and specular alone.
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
	/// How polished <paramref name="source"/> was authored, from matte (0) to gloss (1): a tile smoother than the
	/// imported matte, such as a crystal or a checkered floor, was made so on purpose and keeps its sheen.
	/// </summary>
	public static float AuthoredPolish(BaseMaterial3D source) =>
		Mathf.Clamp(Mathf.InverseLerp(MatteRoughness, GlossRoughness, source.Roughness), 0f, 1f);

	/// <summary>A private copy of <paramref name="profile"/>'s surface showing <paramref name="source"/>'s color, finished
	/// by the atlas swatch each pixel samples.</summary>
	public static SurfaceFinishMaterial Create(BaseMaterial3D source, SurfaceFinishProfile profile)
	{
		var material = Wear(source, profile, profile.Surface.Shader);
		material.SetShaderParameter(AtlasGrid, profile.AtlasGrid);
		material.SetShaderParameter(Polish, AuthoredPolish(source));
		var (response, detail) = profile.SwatchTables();
		material.SetShaderParameter(Swatches, response);
		material.SetShaderParameter(SwatchDetail, detail);
		return material;
	}

	/// <summary>
	/// A private copy of <paramref name="profile"/>'s surface showing <paramref name="source"/>'s color, finished by the
	/// material kind baked into each face. The kind alone gives the response; the profile supplies only the context its
	/// template sets (dampness, wet minimum, grain depth) and its specular. Faces of no kind keep the source's own
	/// roughness and metal.
	/// </summary>
	public static SurfaceFinishMaterial CreateByKind(BaseMaterial3D source, SurfaceFinishProfile profile, MaterialKindProfile kinds)
	{
		var material = Wear(source, profile, kinds.Shader);
		var (response, detail) = kinds.Tables();
		response[(int)MaterialKind.None] = new Vector4(0, source.Roughness, source.Metallic, 0);
		material.SetShaderParameter(Kinds, response);
		material.SetShaderParameter(KindDetail, detail);
		return material;
	}

	/// <summary>A material drawn by <paramref name="shader"/> with the profile template's settings and the source's color.</summary>
	private static SurfaceFinishMaterial Wear(BaseMaterial3D source, SurfaceFinishProfile profile, Shader shader)
	{
		ShaderMaterial template = profile.Surface;
		var material = new SurfaceFinishMaterial { Shader = shader, Source = source, RenderPriority = source.RenderPriority };
		foreach (var uniform in shader.GetShaderUniformList())
		{
			StringName name = uniform.AsGodotDictionary()["name"].AsStringName();
			Variant value = template.GetShaderParameter(name);
			if (value.VariantType != Variant.Type.Nil) material.SetShaderParameter(name, value);
		}
		material.SetShaderParameter(AlbedoTexture, source.AlbedoTexture);
		material.SetShaderParameter(Albedo, source.AlbedoColor);
		material.SetShaderParameter(Specular, profile.Specular);
		return material;
	}

	/// <summary>How wet the surface's world is, from dry (0) to soaked (1).</summary>
	public void SetWetness(float wetness) => SetShaderParameter(Wetness, wetness);
}
