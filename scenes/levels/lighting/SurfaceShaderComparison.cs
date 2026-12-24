using Godot;
using System.Collections.Generic;
using System.Text;

/// <summary>What a comparison build of the surface shaders changes (<see cref="SurfaceShaderComparison"/>).</summary>
[System.Flags]
public enum SurfaceShaderOption
{
	None = 0,
	/// <summary>Lambert diffuse in place of Burley. Phones already draw this way: the engine's
	/// <c>rendering/shading/overrides/force_lambert_over_burley.mobile</c> is on by default.</summary>
	Lambert = 1,
	/// <summary>The relief read at a level of detail worked out in the shader, in place of explicit gradients.</summary>
	LodSampling = 2,
	/// <summary>Colors, masks and tilts computed at medium precision.</summary>
	RelaxedPrecision = 4
}

/// <summary>
/// Temporary: builds of the dungeon surface shaders with cheaper variants compiled in, switched from the debug menu to
/// compare their look and cost on a phone. Once that settles which ship, the chosen code moves into the shaders and
/// this class, its menu entries and the shaders' <c>SURFACE_*</c> blocks go.
/// </summary>
public static class SurfaceShaderComparison
{
	private static readonly Dictionary<(Shader, SurfaceShaderOption, SurfaceCut), Shader> Builds = [];

	/// <summary>The variants every finished surface is drawn with, in every world.</summary>
	public static SurfaceShaderOption Options
	{
		get;
		set
		{
			if (field == value) return;
			field = value;
			SurfaceFinishMaterials.ReshadeAll();
		}
	}

	/// <summary><paramref name="authored"/> with <see cref="Options"/> compiled in, and what the wall
	/// cutaway does to it (<paramref name="cut"/>); itself with none.</summary>
	public static Shader Build(Shader authored, SurfaceCut cut = SurfaceCut.None)
	{
		if (Options == SurfaceShaderOption.None && cut == SurfaceCut.None) return authored;
		if (Builds.TryGetValue((authored, Options, cut), out var build)) return build;
		var defines = new StringBuilder();
		if (Options.HasFlag(SurfaceShaderOption.Lambert)) defines.Append("#define SURFACE_LAMBERT\n");
		if (Options.HasFlag(SurfaceShaderOption.LodSampling)) defines.Append("#define SURFACE_LOD_SAMPLING\n");
		if (Options.HasFlag(SurfaceShaderOption.RelaxedPrecision)) defines.Append("#define SURFACE_RELAXED_PRECISION\n");
		if (cut == SurfaceCut.Wall) defines.Append("#define SURFACE_CUTAWAY\n");
		if (cut is SurfaceCut.Prop or SurfaceCut.Hung) defines.Append("#define SURFACE_MOUNTED\n");
		if (cut == SurfaceCut.Hung) defines.Append("#define SURFACE_HUNG\n");
		// The defines follow the first line, which names the shader type and must stay first.
		string code = authored.Code;
		build = new Shader { Code = code.Insert(code.IndexOf('\n') + 1, defines.ToString()) };
		Builds.Add((authored, Options, cut), build);
		return build;
	}
}