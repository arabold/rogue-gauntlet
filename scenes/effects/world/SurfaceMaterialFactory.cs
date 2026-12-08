using Godot;
using System.Collections.Generic;

/// <summary>Builds private surface shaders from an actor's original materials for runtime and editor previews.</summary>
public static class SurfaceMaterialFactory
{
	private static readonly StringName Amount = "amount";
	private static readonly StringName BaseColor = "base_color";
	private static readonly StringName SourceTexture = "source_texture";
	private static readonly StringName SourceRoughness = "source_roughness";
	private static readonly StringName SourceMetallic = "source_metallic";
	private static readonly StringName SourceSpecular = "source_specular";
	private static readonly StringName SourceUvScale = "source_uv_scale";
	private static readonly StringName SourceUvOffset = "source_uv_offset";
	private static readonly StringName SourceNormal = "source_normal";
	private static readonly StringName SourceNormalEnabled = "source_normal_enabled";
	private static readonly StringName SourceNormalScale = "source_normal_scale";
	private static readonly StringName SourceAlphaScissor = "source_alpha_scissor";
	private static readonly StringName SourceCull = "source_cull";
	private static readonly StringName SourceVertexColor = "source_vertex_color";
	private static readonly StringName SourceMipmaps = "source_mipmaps";
	private static readonly StringName SourceRepeat = "source_repeat";
	private static readonly StringName SourceEmission = "source_emission";
	private static readonly StringName SourceEmissionEnergy = "source_emission_energy";
	private static readonly StringName SourceEmissionTexture = "source_emission_texture";
	private static readonly StringName SourceEmissionMultiply = "source_emission_multiply";

	/// <summary>Choose the same winning appearance in gameplay and the editor.</summary>
	public static bool IsHigherPriority(SurfaceAppearanceProfile candidate, StringName candidateId, SurfaceAppearanceProfile current, StringName currentId)
	{
		if (current == null) return true;
		int rank = Rank(candidate.Kind), currentRank = Rank(current.Kind);
		return rank > currentRank || (rank == currentRank && (candidate.Priority > current.Priority
			|| (candidate.Priority == current.Priority && string.CompareOrdinal(candidateId.ToString(), currentId.ToString()) < 0)));
	}
	private static int Rank(SurfaceAppearanceKind kind) => kind switch { SurfaceAppearanceKind.Cloak => 2, SurfaceAppearanceKind.Transition => 1, _ => 0 };

	/// <summary>Reject incompatible custom shaders before replacing any surfaces. Wall-clipped surfaces render their source material.</summary>
	public static bool CanCapture(Node node)
	{
		if (VisualHelper.IsHelper(node)) return true;
		if (node is MeshInstance3D { Mesh: not null } mesh)
			for (int i = 0; i < mesh.Mesh.GetSurfaceCount(); i++)
				if (mesh.GetActiveMaterial(i) is { } material && WallClippedMaterial.SourceOf(material) == null)
				{ GD.PushWarning($"Unsupported source shader on {mesh.Name}; assign a compatible visual variant."); return false; }
		foreach (Node child in node.GetChildren()) if (!CanCapture(child)) return false;
		return true;
	}

	/// <summary>Create isolated surface materials without modifying a node or shared resource.</summary>
	public static (ShaderMaterial[] Overrides, ShaderMaterial[] Materials) Create(MeshMaterialSnapshot snapshot, SurfaceAppearanceProfile profile, float amount)
	{
		var overrides = new ShaderMaterial[snapshot.SurfaceCount];
		var materials = new List<ShaderMaterial>();
		for (int i = 0; i < overrides.Length; i++)
		{
			ShaderMaterial previous = null;
			for (var template = profile.Material; template != null; template = template.NextPass as ShaderMaterial)
			{
				var material = (ShaderMaterial)template.Duplicate(); material.NextPass = null;
				if (previous == null) overrides[i] = material; else previous.NextPass = material;
				previous = material;
				if (WallClippedMaterial.SourceOf(snapshot.ActiveMaterial(i)) is { } source) ApplySource(material, source);
				material.SetShaderParameter(Amount, amount); materials.Add(material);
			}
		}
		return (overrides, materials.ToArray());
	}

	/// <summary>Copies a base material into the source contract (<c>source_surface.gdshaderinc</c>) of a shader material.</summary>
	public static void ApplySource(ShaderMaterial material, BaseMaterial3D source)
	{
		material.SetShaderParameter(BaseColor, source.AlbedoColor);
		material.SetShaderParameter(SourceTexture, source.AlbedoTexture);
		material.SetShaderParameter(SourceRoughness, source.Roughness);
		material.SetShaderParameter(SourceMetallic, source.Metallic);
		material.SetShaderParameter(SourceSpecular, source.MetallicSpecular);
		material.SetShaderParameter(SourceUvScale, source.Uv1Scale);
		material.SetShaderParameter(SourceUvOffset, source.Uv1Offset);
		material.SetShaderParameter(SourceNormal, source.NormalTexture);
		material.SetShaderParameter(SourceNormalEnabled, source.NormalEnabled);
		material.SetShaderParameter(SourceNormalScale, source.NormalScale);
		material.SetShaderParameter(SourceAlphaScissor, source.Transparency == BaseMaterial3D.TransparencyEnum.AlphaScissor ? source.AlphaScissorThreshold : 0f);
		material.SetShaderParameter(SourceCull, (int)source.CullMode);
	}

	/// <summary>
	/// <see cref="ApplySource"/> plus the sampling and emission settings of shaders that redraw the whole surface in place
	/// of its material: the wall-clipped material, which also carries the hit flash.
	/// </summary>
	public static void ApplyFullSource(ShaderMaterial material, BaseMaterial3D source)
	{
		ApplySource(material, source);
		material.SetShaderParameter(SourceVertexColor, source.VertexColorUseAsAlbedo);
		material.SetShaderParameter(SourceMipmaps, source.TextureFilter == BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps);
		material.SetShaderParameter(SourceRepeat, source.TextureRepeat);
		material.SetShaderParameter(SourceEmission, source.Emission);
		material.SetShaderParameter(SourceEmissionEnergy, source.EmissionEnabled ? source.EmissionEnergyMultiplier : 0f);
		material.SetShaderParameter(SourceEmissionTexture, source.EmissionTexture);
		material.SetShaderParameter(SourceEmissionMultiply, source.EmissionOperator == BaseMaterial3D.EmissionOperatorEnum.Multiply);
	}
}
