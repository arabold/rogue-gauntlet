using Godot;

/// <summary>
/// Debug: a translucent overlay of a floor's clearance grid, drawn in world space. Each cell a body of the drawn
/// radius can stand in is tinted from orange (tight, routes avoid it) to blue (open); closed door gates show red.
/// Built from the current door states, so the debug menu rebuilds it each time it is shown; it lives in the level's
/// runtime world and goes away with regeneration.
/// </summary>
public partial class NavigationDebugOverlay : MeshInstance3D
{
	private const string OverlayShaderPath = "res://scenes/effects/shaders/ground_overlay.gdshader";
	private static readonly StringName ColorParameter = "color";
	private const float FloorPlane = .05f;
	private static readonly Color Tight = new(1f, .55f, .1f, .45f);
	private static readonly Color Open = new(.1f, .6f, 1f, .3f);
	private static readonly Color ClosedGate = new(1f, .1f, .1f, .55f);
	private static ShaderMaterial _overlayMaterial;

	/// <summary>
	/// Builds the overlay for bodies of <paramref name="radius"/> (by default the largest ordinary body); null without
	/// navigation or traversable cells.
	/// </summary>
	public static NavigationDebugOverlay Build(FloorNavigation navigation, float radius = RoomAssembler.ActorRadius)
	{
		if (navigation == null) return null;
		var grid = navigation.Grid;
		var openGates = navigation.CurrentOpenGates();
		float size = FloorNavigation.SizeClass(radius);
		var surfaceTool = new SurfaceTool();
		surfaceTool.Begin(Mesh.PrimitiveType.Triangles);
		bool hasGeometry = false;
		float half = grid.CellSize * .45f;
		for (int x = 0; x < grid.Size.X; x++)
		for (int z = 0; z < grid.Size.Y; z++)
		{
			var cell = new Vector2I(x, z);
			if (!grid.IsTraversable(cell, radius, null)) continue;
			var center = grid.CellCenter(cell);
			bool closed = !grid.IsTraversable(cell, size, openGates);
			var color = closed ? ClosedGate : Open.Lerp(Tight, navigation.Profile.Costs.Tightness(grid.ClearanceAt(cell), radius));
			var a = new Vector3(center.X - half, FloorPlane, center.Y - half);
			var b = new Vector3(center.X + half, FloorPlane, center.Y - half);
			var c = new Vector3(center.X + half, FloorPlane, center.Y + half);
			var d = new Vector3(center.X - half, FloorPlane, center.Y + half);
			surfaceTool.SetColor(color);
			surfaceTool.AddVertex(a);
			surfaceTool.AddVertex(b);
			surfaceTool.AddVertex(c);
			surfaceTool.AddVertex(a);
			surfaceTool.AddVertex(c);
			surfaceTool.AddVertex(d);
			hasGeometry = true;
		}
		if (!hasGeometry) return null;
		if (_overlayMaterial == null)
		{
			_overlayMaterial = new ShaderMaterial { Shader = GD.Load<Shader>(OverlayShaderPath) };
			_overlayMaterial.SetShaderParameter(ColorParameter, Colors.White);
		}
		return new NavigationDebugOverlay
		{
			Name = "NavigationDebugOverlay",
			Mesh = surfaceTool.Commit(),
			MaterialOverride = _overlayMaterial,
			// Vertices are in world space, so ignore the parent transform.
			TopLevel = true,
		};
	}
}