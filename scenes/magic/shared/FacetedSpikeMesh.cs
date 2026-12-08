using Godot;

/// <summary>
/// A faceted spike's proportions: how much its six-sided base wavers, and the height and width of the shoulder ring
/// its point rises from, as fractions of its size.
/// </summary>
public readonly record struct SpikeShape(float Waver, float ShoulderHeight, float ShoulderWidth)
{
	/// <summary>A rough rock spike: an uneven base narrowing low into a long point.</summary>
	public static readonly SpikeShape Pointed = new(.32f, .32f, .56f);
	/// <summary>A quartz crystal: an even, high-shouldered prism with a short point.</summary>
	public static readonly SpikeShape Prism = new(.18f, .58f, .78f);
}

/// <summary>
/// Creates the faceted spike shared by stone and ice visual scenes: a wavering six-sided base, a shoulder ring and a
/// point. Its UVs wrap the sides (U around, V up to the tip) for shaders that vein the facets.
/// </summary>
public static class FacetedSpikeMesh
{
	public static Mesh Create(Vector3 size, float seed, Material material, SpikeShape shape)
	{
		const int sides = 6;
		var lower = new Vector3[sides]; var shoulder = new Vector3[sides]; var shoulderV = new float[sides];
		for (int i = 0; i < sides; i++)
		{
			float a = Mathf.Tau * i / sides, variation = 1 - shape.Waver * (1 - Mathf.Sin(i * 4.7f + seed));
			shoulderV[i] = shape.ShoulderHeight + .13f * Mathf.Sin(i * 3 + seed);
			float width = variation * shape.ShoulderWidth;
			lower[i] = new Vector3(Mathf.Cos(a) * size.X * variation, 0, Mathf.Sin(a) * size.Z * variation);
			shoulder[i] = new Vector3(Mathf.Cos(a + .1f) * size.X * width, size.Y * shoulderV[i], Mathf.Sin(a + .1f) * size.Z * width);
		}
		var tip = new Vector3(0, size.Y, 0);
		var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); st.SetSmoothGroup(uint.MaxValue);
		for (int i = 0; i < sides; i++)
		{
			int j = (i + 1) % sides;
			float ui = (float)i / sides, uj = (float)(i + 1) / sides;
			st.SetUV(new Vector2(ui, 0)); st.AddVertex(lower[i]);
			st.SetUV(new Vector2(uj, 0)); st.AddVertex(lower[j]);
			st.SetUV(new Vector2(ui, shoulderV[i])); st.AddVertex(shoulder[i]);
			st.SetUV(new Vector2(uj, 0)); st.AddVertex(lower[j]);
			st.SetUV(new Vector2(uj, shoulderV[j])); st.AddVertex(shoulder[j]);
			st.SetUV(new Vector2(ui, shoulderV[i])); st.AddVertex(shoulder[i]);
			st.SetUV(new Vector2(ui, shoulderV[i])); st.AddVertex(shoulder[i]);
			st.SetUV(new Vector2(uj, shoulderV[j])); st.AddVertex(shoulder[j]);
			st.SetUV(new Vector2((ui + uj) * .5f, 1)); st.AddVertex(tip);
		}
		st.GenerateNormals(); var mesh = st.Commit(); mesh.SurfaceSetMaterial(0, material); return mesh;
	}
}