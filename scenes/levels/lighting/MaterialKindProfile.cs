using Godot;
using System;

/// <summary>
/// The look of every <see cref="MaterialKind"/>, defined once for the whole game, and the surfaces that draw an
/// environment mesh, a monster or an item by the kinds baked into it. A kind no entry names is neutral: no relief, matte, dry.
/// </summary>
[Tool]
[GlobalClass]
public partial class MaterialKindProfile : Resource
{
	/// <summary>Kinds the surface shader's table holds (<c>MAX_KINDS</c> in <c>dungeon_surface.gdshader</c>);
	/// a face baked with a value outside it, negative or past its end, draws as <see cref="MaterialKind.None"/>.</summary>
	public const int TableSize = 32;

	/// <summary>
	/// The surface every finished mesh is drawn with: <c>dungeon_surface.gdshader</c> with its relief texture and the
	/// settings all kinds share (grain depth and shade, how far damp patches spread in a soaked world and how they shine).
	/// Each finished material is a copy that takes its source's color and this profile's tables.
	/// </summary>
	[Export] public ShaderMaterial Surface { get; set; }
	/// <summary>The goo that <see cref="MaterialKind.Slime"/> faces of the environment are drawn as, the same material its
	/// pools wear: the surface shader animates it from these values.</summary>
	[Export] public ShaderMaterial Goo { get; set; }
	/// <summary>The surfaces monsters and items are drawn with by the same kinds (<see cref="ActorSurfaceFinish"/>): the usual one,
	/// one for sources that show both sides of a face, one that stops at walls, and one that blends for fades.</summary>
	[ExportGroup("Actors")]
	[Export] public Shader ActorSurface { get; set; }
	[Export] public Shader ActorSurfaceDoubleSided { get; set; }
	[Export] public Shader ActorSurfaceClipped { get; set; }
	[Export] public Shader ActorSurfaceAlpha { get; set; }
	/// <summary>How strongly the grain shows on a monster or item against the dungeon's: a small moving body needs less.</summary>
	[Export(PropertyHint.Range, "0,1.5,0.05")] public float ActorGrain { get; set; } = .5f;
	[ExportGroup("")]
	[Export] public MaterialKindFinish[] Kinds { get; set; } = [];
	/// <summary>The shader finished materials draw with instead while surface detail is off
	/// (<c>dungeon_surface_plain.gdshader</c>): the material's color under one matte response, the cheapest a dungeon
	/// draws.</summary>
	[Export] public Shader PlainSurface { get; set; }
	/// <summary>That one matte response: it does not tell a surface's kinds apart.</summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float PlainRoughness { get; set; } = .9f;
	[Export(PropertyHint.Range, "0,1,0.01")] public float PlainSpecular { get; set; } = MaterialKindFinish.DrySpecular;

	/// <summary>Whether a mesh surface is a monster's or item's with baked kinds: beside them it carries the place of its grain on
	/// the body (<c>CUSTOM0</c>), which no environment mesh or item does.</summary>
	public static bool CarriesActorKinds(Mesh mesh, int surface) => CarriesKinds(mesh, surface)
		&& (((ArrayMesh)mesh).SurfaceGetFormat(surface) & Mesh.ArrayFormat.FormatCustom0) != 0;

	/// <summary>Whether a mesh surface carries baked kinds: its format has UV2, which nothing else in the game uses.
	/// Only <see cref="ArrayMesh"/>es can.</summary>
	public static bool CarriesKinds(Mesh mesh, int surface) =>
		mesh is ArrayMesh array && (array.SurfaceGetFormat(surface) & Mesh.ArrayFormat.FormatTexUV2) != 0;

	/// <summary>
	/// Per kind, as the surface shader reads them: relief, roughness, metallic and damp, and grit, grain size, dry
	/// specular and sheen. A kind without an entry is a finish's defaults without relief or damp, and so is
	/// <see cref="MaterialKind.None"/> here; the material fills that one in from its own source.
	/// </summary>
	public (Vector4[] Response, Vector4[] Detail) Tables()
	{
		var response = new Vector4[TableSize];
		var detail = new Vector4[TableSize];
		Array.Fill(response, new Vector4(0, MaterialKindFinish.MatteRoughness, 0, 0));
		Array.Fill(detail, new Vector4(0, 1, MaterialKindFinish.DrySpecular, 0));
		foreach (var finish in Kinds)
		{
			int index = (int)(finish?.Kind ?? MaterialKind.None);
			if (index <= 0 || index >= TableSize) continue;
			response[index] = new Vector4(finish.Relief, finish.Roughness, finish.Metallic, finish.Damp);
			detail[index] = new Vector4(finish.Grit, finish.GrainSize, finish.Specular, finish.Sheen);
		}
		return (response, detail);
	}
}
