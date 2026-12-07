using Godot;

/// <summary>Creates the faceted pointed mesh shared by stone and ice visual scenes.</summary>
public static class FacetedSpikeMesh
{
	public static Mesh Create(Vector3 size, float seed, Material material)
	{
		const int sides = 6;
		var lower = new Vector3[sides]; var shoulder = new Vector3[sides];
		for (int i = 0; i < sides; i++)
		{
			float a = Mathf.Tau * i / sides, variation = .65f + .32f * Mathf.Sin(i * 4.7f + seed);
			lower[i] = new Vector3(Mathf.Cos(a) * size.X * variation, 0, Mathf.Sin(a) * size.Z * variation);
			shoulder[i] = new Vector3(Mathf.Cos(a + .13f) * size.X * variation * .56f, size.Y * (.32f + .12f * Mathf.Sin(i * 3 + seed)), Mathf.Sin(a + .13f) * size.Z * variation * .56f);
		}
		var tip = new Vector3(0, size.Y, 0);
		var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); st.SetSmoothGroup(uint.MaxValue);
		for (int i = 0; i < sides; i++)
		{
			int j = (i + 1) % sides;
			st.AddVertex(lower[i]); st.AddVertex(lower[j]); st.AddVertex(shoulder[i]);
			st.AddVertex(lower[j]); st.AddVertex(shoulder[j]); st.AddVertex(shoulder[i]);
			st.AddVertex(shoulder[i]); st.AddVertex(shoulder[j]); st.AddVertex(tip);
		}
		st.GenerateNormals(); var mesh = st.Commit(); mesh.SurfaceSetMaterial(0, material); return mesh;
	}

	/// <summary>Slender, high-shouldered hexagonal quartz crystal with clean UVs for internal fracture shading.</summary>
	public static Mesh CreateCrystal(Vector3 size, float seed, Material material)
	{
		const int sides = 6;
		var lower = new Vector3[sides]; var shoulder = new Vector3[sides];
		var shV = new float[sides];
		for (int i = 0; i < sides; i++)
		{
			float a = Mathf.Tau * i / sides, variation = .78f + .18f * Mathf.Sin(i * 3.9f + seed);
			float taper = .78f + .12f * Mathf.Cos(i * 2.1f + seed);
			shV[i] = .58f + .14f * Mathf.Sin(i * 2.7f + seed);
			lower[i] = new Vector3(Mathf.Cos(a) * size.X * variation, 0, Mathf.Sin(a) * size.Z * variation);
			shoulder[i] = new Vector3(Mathf.Cos(a + .05f) * size.X * variation * taper, size.Y * shV[i], Mathf.Sin(a + .05f) * size.Z * variation * taper);
		}
		var tip = new Vector3(0, size.Y, 0);
		var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); st.SetSmoothGroup(uint.MaxValue);
		for (int i = 0; i < sides; i++)
		{
			int j = (i + 1) % sides;
			float ui = (float)i / sides, uj = (float)(i + 1) / sides;
			st.SetUV(new Vector2(ui, 0)); st.AddVertex(lower[i]);
			st.SetUV(new Vector2(uj, 0)); st.AddVertex(lower[j]);
			st.SetUV(new Vector2(ui, shV[i])); st.AddVertex(shoulder[i]);
			st.SetUV(new Vector2(uj, 0)); st.AddVertex(lower[j]);
			st.SetUV(new Vector2(uj, shV[j])); st.AddVertex(shoulder[j]);
			st.SetUV(new Vector2(ui, shV[i])); st.AddVertex(shoulder[i]);
			st.SetUV(new Vector2(ui, shV[i])); st.AddVertex(shoulder[i]);
			st.SetUV(new Vector2(uj, shV[j])); st.AddVertex(shoulder[j]);
			st.SetUV(new Vector2((ui + uj) * .5f, 1)); st.AddVertex(tip);
		}
		st.GenerateNormals(); var mesh = st.Commit(); mesh.SurfaceSetMaterial(0, material); return mesh;
	}
}