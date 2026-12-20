using Godot;
using System;

/// <summary>A dungeon surface's light response, selected by the mesh library's authored item-name prefixes.</summary>
[Tool]
[GlobalClass]
public partial class SurfaceFinishProfile : Resource
{
	[Export] public string[] ItemPrefixes { get; set; } = [];
	[Export(PropertyHint.Range, "0,1,0.01")] public float Roughness { get; set; } = .85f;
	[Export(PropertyHint.Range, "0,1,0.01")] public float Specular { get; set; } = .35f;
	/// <summary>
	/// Optional surface shader with its relief and damp settings (<c>dungeon_surface.gdshader</c>). Tiles on
	/// <see cref="Atlas"/> that it can reproduce (<see cref="SurfaceFinishMaterial.Supports"/>) are drawn by a copy
	/// that takes their color and this profile's <see cref="Materials"/>. Unassigned, tiles keep their own material.
	/// </summary>
	[Export] public ShaderMaterial Surface { get; set; }
	/// <summary>The palette atlas <see cref="Materials"/> describes; tiles on another texture keep their own material.</summary>
	[Export] public Texture2D Atlas { get; set; }
	/// <summary>Swatch columns and rows of <see cref="Atlas"/>.</summary>
	[Export] public Vector2I AtlasGrid { get; set; } = new(8, 4);
	/// <summary>
	/// What each atlas swatch is made of in this family of tiles. A swatch no entry names is plain: it takes
	/// <see cref="Roughness"/> without relief or dampness.
	/// </summary>
	[Export] public SwatchFinish[] Materials { get; set; } = [];

	/// <summary>
	/// Per swatch, row by row, as the surface shader reads them: relief, roughness, metallic and damp, and each
	/// swatch's grit and grain size.
	/// </summary>
	public (Vector4[] Response, Vector4[] Detail) SwatchTables()
	{
		var response = new Vector4[SurfaceFinishMaterial.MaxSwatches];
		var detail = new Vector4[SurfaceFinishMaterial.MaxSwatches];
		Array.Fill(response, new Vector4(0, Roughness, 0, 0));
		Array.Fill(detail, new Vector4(0, 1, 0, 0));
		foreach (var material in Materials)
		{
			if (material == null) continue;
			foreach (var swatch in material.Swatches)
			{
				int index = swatch.Y * AtlasGrid.X + swatch.X;
				if (swatch.X < 0 || swatch.X >= AtlasGrid.X || swatch.Y < 0 || index < 0 || index >= response.Length) continue;
				response[index] = new Vector4(material.Relief, material.Roughness, material.Metallic, material.Damp);
				detail[index] = new Vector4(material.Grit, material.GrainSize, 0, 0);
			}
		}
		return (response, detail);
	}

	public bool Matches(string itemName) => Array.Exists(ItemPrefixes, prefix =>
		!string.IsNullOrEmpty(prefix) && itemName.StartsWith(prefix, StringComparison.Ordinal));
}