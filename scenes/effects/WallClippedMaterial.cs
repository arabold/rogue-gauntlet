using Godot;

/// <summary>
/// An authored <see cref="BaseMaterial3D"/> rebuilt on <c>wall_clipped.gdshaderinc</c>: it looks the same, but stops at
/// walls once <see cref="WallClipComponent"/> gives its mesh an anchor, and draws the hit flash
/// (<see cref="SurfaceAppearanceController"/>). Effects that restyle or fade surfaces go through <see cref="SourceOf"/>
/// and <see cref="PrivateCopy"/>, so base and clipped materials need no special cases. A monster's is also finished by
/// the material kinds baked into its mesh (<see cref="Finish"/>, <see cref="ActorSurfaceFinish"/>).
/// </summary>
public partial class WallClippedMaterial : ShaderMaterial
{
	private static readonly StringName AlbedoColor = "albedo_color";
	private static readonly StringName BaseColor = "shader_parameter/base_color";

	/// <summary>The authored material this one renders. Shared; never modified.</summary>
	[Export] public BaseMaterial3D Source { get; set; }

	private static readonly StringName KindsShown = "kinds_shown", ActorGrain = "actor_grain", KindTable = "kinds", KindDetail = "kind_detail";
	/// <summary>What the actor shaders share with the dungeon's surface template.</summary>
	private static readonly StringName[] Relief = ["relief_texture", "relief_size", "grain_depth", "grain_shade", "grit_shade"];

	private Shader _opaqueShader, _alphaShader;
	private MaterialKindProfile _kinds;
	private (MaterialKind From, MaterialKind To) _swap;
	private WallClippedMaterial _clipped;

	/// <summary>Whether faces show their kinds; off, they keep the source's own gloss. Only for a finished material.</summary>
	public bool Detailed
	{
		get;
		set
		{
			if (field == value) return;
			field = value;
			SetShaderParameter(KindsShown, value);
			if (_clipped != null) _clipped.Detailed = value;
		}
	} = true;

	/// <summary>This look on an actor that stops at walls: a finished material shares one clipped twin; any other
	/// already clips.</summary>
	public WallClippedMaterial Clipped
	{
		get
		{
			if (_kinds == null || (Shader != _kinds.ActorSurface && Shader != _kinds.ActorSurfaceDoubleSided)) return this;
			_clipped ??= Build(Source, _kinds.ActorSurfaceClipped, _kinds.ActorSurfaceClipped, _alphaShader, _kinds, _swap);
			_clipped.Detailed = Detailed;
			return _clipped;
		}
	}

	/// <summary>Whether <paramref name="material"/> is this look, clipped at walls or not.</summary>
	public bool Draws(WallClippedMaterial material) => material == this || (_clipped != null && material == _clipped);

	/// <summary>The base material a surface renders: itself, or a wall-clipped or finished dungeon surface's source.</summary>
	public static BaseMaterial3D SourceOf(Material material) =>
		material is WallClippedMaterial clipped ? clipped.Source : SurfaceFinishMaterial.SourceOf(material) as BaseMaterial3D;

	/// <summary>
	/// An instance-local blending copy of a surface's base or wall-clipped material, and the property holding its color,
	/// for a fade to tween its alpha; a finished dungeon surface fades as its source. Null for any other material, or a
	/// clipped one without the alpha variant.
	/// </summary>
	public static (Material Copy, StringName Color)? PrivateCopy(Material active)
	{
		if (active is WallClippedMaterial clipped)
		{
			if (clipped._alphaShader == null) return null;
			var fade = Build(clipped.Source, clipped._alphaShader, clipped._opaqueShader, clipped._alphaShader,
				clipped._kinds, clipped._swap);
			fade.Detailed = clipped.Detailed;
			return (fade, BaseColor);
		}
		if (SurfaceFinishMaterial.SourceOf(active) is not BaseMaterial3D source) return null;
		var copy = (BaseMaterial3D)source.Duplicate();
		copy.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
		return (copy, AlbedoColor);
	}

	/// <summary>A clipped copy of <paramref name="source"/>, or null when the shader cannot reproduce it.</summary>
	/// <param name="shader"><c>wall_clipped.gdshader</c>.</param>
	/// <param name="alphaShader"><c>wall_clipped_alpha.gdshader</c>, for depth-prepass alpha sources and fades.</param>
	public static WallClippedMaterial Create(BaseMaterial3D source, Shader shader, Shader alphaShader)
	{
		if (!Supports(source)) return null;
		bool blends = source.Transparency == BaseMaterial3D.TransparencyEnum.AlphaDepthPrePass;
		return blends && alphaShader == null ? null : Build(source, blends ? alphaShader : shader, shader, alphaShader);
	}

	/// <summary>
	/// <paramref name="source"/> finished by the material kinds baked into the faces that draw it, or null when the
	/// shader cannot reproduce it. Faces of no kind keep the source's own gloss; those of <paramref name="replaced"/> look like
	/// <paramref name="replacement"/>.
	/// </summary>
	public static WallClippedMaterial Finish(BaseMaterial3D source, MaterialKindProfile kinds,
		MaterialKind replaced = MaterialKind.None, MaterialKind replacement = MaterialKind.None)
	{
		if (!Supports(source)) return null;
		Shader shader = source.Transparency switch
		{
			BaseMaterial3D.TransparencyEnum.AlphaDepthPrePass => kinds.ActorSurfaceAlpha,
			BaseMaterial3D.TransparencyEnum.AlphaScissor => kinds.ActorSurfaceClipped,
			_ => source.CullMode switch
			{
				BaseMaterial3D.CullModeEnum.Back => kinds.ActorSurface,
				BaseMaterial3D.CullModeEnum.Disabled => kinds.ActorSurfaceDoubleSided,
				// Showing only the inside is too rare for a shader of its own; the clipped one hides the outside itself.
				_ => kinds.ActorSurfaceClipped,
			},
		};
		return Build(source, shader, shader, kinds.ActorSurfaceAlpha, kinds, (replaced, replacement));
	}

	/// <summary>The features character and item materials use; anything else keeps its authored material.</summary>
	private static bool Supports(BaseMaterial3D source) =>
		source.ShadingMode == BaseMaterial3D.ShadingModeEnum.PerPixel
		&& source.Transparency is BaseMaterial3D.TransparencyEnum.Disabled or BaseMaterial3D.TransparencyEnum.AlphaScissor
			or BaseMaterial3D.TransparencyEnum.AlphaDepthPrePass
		&& source.TextureFilter is BaseMaterial3D.TextureFilterEnum.Linear or BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps
		&& !source.NormalEnabled && source.MetallicTexture == null && source.RoughnessTexture == null
		&& !source.Uv1Triplanar && source.NextPass == null;

	private static WallClippedMaterial Build(BaseMaterial3D source, Shader shader, Shader opaqueShader, Shader alphaShader,
		MaterialKindProfile kinds = null, (MaterialKind From, MaterialKind To) swap = default)
	{
		var material = new WallClippedMaterial
		{
			Shader = shader, Source = source, RenderPriority = source.RenderPriority,
			_opaqueShader = opaqueShader, _alphaShader = alphaShader, _kinds = kinds, _swap = swap,
		};
		SurfaceMaterialFactory.ApplyFullSource(material, source);
		material.SetShaderParameter("source_clearcoat", source.ClearcoatEnabled ? source.Clearcoat : 0f);
		material.SetShaderParameter("source_clearcoat_roughness", source.ClearcoatRoughness);
		if (kinds == null) return material;
		foreach (var name in Relief) material.SetShaderParameter(name, kinds.Surface.GetShaderParameter(name));
		material.SetShaderParameter(ActorGrain, kinds.ActorGrain);
		var (response, detail) = kinds.Tables();
		if (swap.From != MaterialKind.None)
		{
			response[(int)swap.From] = response[(int)swap.To];
			detail[(int)swap.From] = detail[(int)swap.To];
		}
		response[(int)MaterialKind.None] = new Vector4(0, source.Roughness, source.Metallic, 0);
		detail[(int)MaterialKind.None] = new Vector4(0, 1, source.MetallicSpecular, 0);
		material.SetShaderParameter(KindTable, response);
		material.SetShaderParameter(KindDetail, detail);
		return material;
	}
}