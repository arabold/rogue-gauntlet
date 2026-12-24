using Godot;
using System.Collections.Generic;
using System.Text;

/// <summary>Builds of the dungeon surface shaders with what a surface needs compiled in, so only cut walls pay for a
/// discard and only mounted props for moving vertices: either costs a shader the engine's shared shadow pass.</summary>
public static class SurfaceShaderBuilds
{
	private static readonly Dictionary<(Shader, SurfaceShaderOption, SurfaceCut), Shader> Builds = [];

	/// <summary><paramref name="authored"/> drawn as <paramref name="cut"/> asks and with
	/// <see cref="SurfaceShaderComparison.Options"/>; itself with neither.</summary>
	public static Shader Get(Shader authored, SurfaceCut cut)
	{
		var options = SurfaceShaderComparison.Options;
		if (options == SurfaceShaderOption.None && cut == SurfaceCut.None) return authored;
		if (Builds.TryGetValue((authored, options, cut), out var build)) return build;
		var defines = new StringBuilder();
		if (options.HasFlag(SurfaceShaderOption.Lambert)) defines.Append("#define SURFACE_LAMBERT\n");
		if (options.HasFlag(SurfaceShaderOption.LodSampling)) defines.Append("#define SURFACE_LOD_SAMPLING\n");
		if (options.HasFlag(SurfaceShaderOption.RelaxedPrecision)) defines.Append("#define SURFACE_RELAXED_PRECISION\n");
		if (cut == SurfaceCut.Wall) defines.Append("#define CUTAWAY_WALL\n");
		if (cut == SurfaceCut.Mounted) defines.Append("#define CUTAWAY_MOUNTED\n");
		// The defines follow the first line, which names the shader type and must stay first.
		string code = authored.Code;
		build = new Shader { Code = code.Insert(code.IndexOf('\n') + 1, defines.ToString()) };
		Builds.Add((authored, options, cut), build);
		return build;
	}
}
