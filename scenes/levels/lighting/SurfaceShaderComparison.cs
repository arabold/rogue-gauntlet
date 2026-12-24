using Godot;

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
/// Temporary: cheaper variants of the dungeon surface shaders (<see cref="SurfaceShaderBuilds"/>), switched from
/// the debug menu to compare their look and cost on a phone. Once that settles which ship, the chosen code moves into
/// the shaders and this class, its menu entries and the shaders' <c>SURFACE_*</c> blocks go.
/// </summary>
public static class SurfaceShaderComparison
{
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
}
