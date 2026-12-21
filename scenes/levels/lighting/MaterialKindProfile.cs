using Godot;
using System;

/// <summary>
/// The look of every <see cref="MaterialKind"/>, defined once for the whole game, and the surface that draws an
/// environment mesh by the kinds baked into it. A kind no entry names is neutral: no relief, matte, dry.
/// </summary>
[Tool]
[GlobalClass]
public partial class MaterialKindProfile : Resource
{
	/// <summary>Kinds the surface shader's table holds (<c>MAX_KINDS</c> in <c>dungeon_surface.gdshader</c>);
	/// a face baked with a value outside it, negative or past its end, draws as <see cref="MaterialKind.None"/>.</summary>
	public const int TableSize = 32;
	/// <summary>The roughness of a kind without a look: the matte environment meshes are imported with.</summary>
	private const float NeutralRoughness = .85f;
	/// <summary>The dry specular of a kind without a look, and of faces of no kind.</summary>
	private const float NeutralSpecular = .3f;

	/// <summary>
	/// The surface every finished mesh is drawn with: <c>dungeon_surface.gdshader</c> with its relief texture and the
	/// settings all kinds share (grain depth and shade, how far damp patches spread in a soaked world and how they shine).
	/// Each finished material is a copy that takes its source's color and this profile's tables.
	/// </summary>
	[Export] public ShaderMaterial Surface { get; set; }
	[Export] public MaterialKindFinish[] Kinds { get; set; } = [];
	/// <summary>The one matte finish every surface takes without surface detail, the cheapest a dungeon draws: a plain
	/// standard material cannot tell its faces' kinds apart.</summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float PlainRoughness { get; set; } = .9f;
	[Export(PropertyHint.Range, "0,1,0.01")] public float PlainSpecular { get; set; } = NeutralSpecular;

	/// <summary>Whether a mesh surface carries baked kinds: its format has UV2, which nothing else in the game uses.
	/// Only <see cref="ArrayMesh"/>es can.</summary>
	public static bool CarriesKinds(Mesh mesh, int surface) =>
		mesh is ArrayMesh array && (array.SurfaceGetFormat(surface) & Mesh.ArrayFormat.FormatTexUV2) != 0;

	/// <summary>The UV2 <c>u</c> a face of <paramref name="kind"/> carries; <c>v</c> stays 0, reserved.</summary>
	public static float Carrier(MaterialKind kind) => (int)kind / 255f;

	/// <summary>
	/// Per kind, as the surface shader reads them: relief, roughness, metallic and damp, and grit, grain size and dry
	/// specular. <see cref="MaterialKind.None"/> is left neutral here; the material fills it in from its own source.
	/// </summary>
	public (Vector4[] Response, Vector4[] Detail) Tables()
	{
		var response = new Vector4[TableSize];
		var detail = new Vector4[TableSize];
		Array.Fill(response, new Vector4(0, NeutralRoughness, 0, 0));
		Array.Fill(detail, new Vector4(0, 1, NeutralSpecular, 0));
		foreach (var finish in Kinds)
		{
			int index = (int)(finish?.Kind ?? MaterialKind.None);
			if (index <= 0 || index >= TableSize) continue;
			response[index] = new Vector4(finish.Relief, finish.Roughness, finish.Metallic, finish.Damp);
			detail[index] = new Vector4(finish.Grit, finish.GrainSize, finish.Specular, 0);
		}
		return (response, detail);
	}
}
