using Godot;

/// <summary>One <see cref="MaterialKind"/>'s light response, wherever a mesh is made of it.</summary>
[Tool]
[GlobalClass]
public partial class MaterialKindFinish : Resource
{
	/// <summary>The matte roughness environment meshes are imported with: a kind's unless it says otherwise.</summary>
	public const float MatteRoughness = .85f;
	/// <summary>The specular a dry surface shows unless its kind says otherwise.</summary>
	public const float DrySpecular = .3f;

	[Export] public MaterialKind Kind { get; set; }
	/// <summary>How strongly the world's grain shapes the surface: none for cloth, full for rough stone.</summary>
	[Export(PropertyHint.Range, "0,1.5,0.01")] public float Relief { get; set; } = 1f;
	[Export(PropertyHint.Range, "0,1,0.01")] public float Roughness { get; set; } = MatteRoughness;
	[Export(PropertyHint.Range, "0,1,0.01")] public float Metallic { get; set; }
	/// <summary>How much of the world's dampness the material holds.</summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float Damp { get; set; } = 1f;
	/// <summary>How strongly fine grit mottles the color: none for dressed stone, full for sand and earth.</summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float Grit { get; set; }
	/// <summary>The size of the material's grain against stone's: 1 is stone's fine grain, several times that the
	/// broad shallow dents of beaten iron.</summary>
	[Export(PropertyHint.Range, "0.25,8,0.05")] public float GrainSize { get; set; } = 1f;
	/// <summary>How strongly the dry surface mirrors light head-on: low for cloth and earth, high for polished stone.
	/// Damp patches shine with the world's damp specular instead.</summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float Specular { get; set; } = DrySpecular;
	/// <summary>How strongly an actor or item shimmers from teal through blue to violet as it turns against the view. The dungeon's
	/// own surfaces show none.</summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float Sheen { get; set; }
}
