using Godot;

/// <summary>Animated camera-facing lightning ribbon between two captured points.</summary>
public partial class LightningArc : MeshInstance3D
{
	[Export] public VisualEffectTimeline Timeline { get; set; }
	[Export] public MeshInstance3D Impact { get; set; }
	private const float DefaultWidth = .32f;
	[Export] public float Width { get; set; } = DefaultWidth;
	[Export] public float Jaggedness { get; set; } = .28f;
	private Vector3 _start, _target, _end;
	private ulong _seed;
	private float _age;
	private int _frame;
	private bool _built;
	private readonly RandomNumberGenerator _random = new();
	private readonly SurfaceTool _surface = new();
	private readonly Vector3[] _points = new Vector3[17];

	/// <summary>Sets the local endpoint and cosmetic seed before adding the arc to the tree.</summary>
	public void Configure(Vector3 start, Vector3 end, ulong seed)
	{
		_start = start;
		_target = end;
		_seed = seed;
	}
	public override void _Ready()
	{
		GlobalPosition = _start;
		_end = ToLocal(_target);
		if (Impact != null) Impact.Position = _end;
		// Wider (higher-level) bolts flash brighter.
		Timeline?.SetLightMultiplier(Mathf.Clamp(Width / DefaultWidth, .5f, 1.65f));
		if (Timeline?.StartDelay > 0) return;
		_built = true;
		Rebuild();
	}
	public override void _Process(double delta)
	{
		if (Timeline != null && !Timeline.Started) return;
		if (!_built) { _built = true; Rebuild(); return; }
		_age += (float)delta;
		if (_age < .07f) return;
		_age = 0; _frame++; Rebuild();
	}
	private void Rebuild()
	{
		const int steps = 16;
		_random.Seed = _seed + (ulong)_frame * 7919;
		var (direction, side, other) = GetCameraBasis(this, _end, Vector3.Right, Vector3.Up);
		_surface.Clear();
		_surface.Begin(Mesh.PrimitiveType.Triangles);
		float length = _end.Length();
		float tierBoost = Mathf.Max(1f, Width / DefaultWidth);
		float jagged = Mathf.Max(Jaggedness, length * .055f);
		float forkScale = Mathf.Max(1f, length / 5f) * tierBoost;

		AddStrand(steps, side, other, .55f, 1f, jagged, true);
		AddStrand(steps, side, other, .4f * Mathf.Min(1.35f, tierBoost), .45f, jagged * 1.35f * Mathf.Min(1.25f, tierBoost), false);
		for (int i = 2; i < steps - 2; i += 3)
		{
			float sign = _random.Randf() > .5f ? 1 : -1;
			Vector3 fork = _points[i] + direction * _random.RandfRange(.35f, .85f) * forkScale + side * sign * _random.RandfRange(.35f, .8f) * forkScale;
			Vector3 mid = _points[i].Lerp(fork, .55f) + side * sign * _random.RandfRange(-.16f, .16f) * forkScale;
			AddSegment(_surface, _points[i], side * (Width * .46f), mid, side * (Width * .26f), 0, .55f);
			AddSegment(_surface, mid, side * (Width * .26f), fork, side * (Width * .10f), .55f, 1);
		}
		Mesh = _surface.Commit();
	}

	/// <summary>Camera-facing orthonormal basis (direction, side, up) for dynamic beam and arc ribbons.</summary>
	public static (Vector3 Direction, Vector3 Side, Vector3 Up) GetCameraBasis(Node3D node, Vector3 span, Vector3 fallbackDirection, Vector3 fallbackSide)
	{
		Vector3 direction = span.Normalized();
		if (direction.LengthSquared() < .001f) direction = fallbackDirection;
		Vector3 view = node.GetViewport()?.GetCamera3D()?.GlobalTransform.Basis.Z ?? Vector3.Back;
		Vector3 side = direction.Cross(view).Normalized();
		if (side.LengthSquared() < .001f) side = fallbackSide;
		Vector3 up = direction.Cross(side).Normalized();
		return (direction, side, up);
	}

	private void AddStrand(int steps, Vector3 side, Vector3 other, float baseTaper, float widthScale, float jagged, bool recordPoints)
	{
		Vector3 previous = Vector3.Zero;
		float prevTaper = baseTaper;
		for (int i = 1; i <= steps; i++)
		{
			float t = i / (float)steps;
			float envelope = Mathf.Sin(Mathf.Pi * t);
			float taper = baseTaper + (1f - baseTaper) * envelope;
			Vector3 point = _end * t + (side * _random.RandfRange(-1, 1) + other * _random.RandfRange(-.5f, .5f)) * jagged * envelope;
			AddSegment(_surface, previous, side * (Width * widthScale * prevTaper), point, side * (Width * widthScale * taper), (i - 1f) / steps, t);
			previous = point;
			prevTaper = taper;
			if (recordPoints) _points[i] = point;
		}
	}

	public static void AddSegment(SurfaceTool surface, Vector3 a, Vector3 sideA, Vector3 b, Vector3 sideB, float u0, float u1)
	{
		AddVertex(surface, a - sideA, u0, 0);
		AddVertex(surface, a + sideA, u0, 1);
		AddVertex(surface, b - sideB, u1, 0);
		AddVertex(surface, b - sideB, u1, 0);
		AddVertex(surface, a + sideA, u0, 1);
		AddVertex(surface, b + sideB, u1, 1);
	}

	public static void AddSegment(ImmediateMesh mesh, Vector3 a, Vector3 sideA, Vector3 b, Vector3 sideB, float u0, float u1)
	{
		AddVertex(mesh, a - sideA, u0, 0);
		AddVertex(mesh, a + sideA, u0, 1);
		AddVertex(mesh, b - sideB, u1, 0);
		AddVertex(mesh, b - sideB, u1, 0);
		AddVertex(mesh, a + sideA, u0, 1);
		AddVertex(mesh, b + sideB, u1, 1);
	}

	private static void AddVertex(SurfaceTool surface, Vector3 point, float u, float v)
	{
		surface.SetUV(new Vector2(u, v)); surface.AddVertex(point);
	}

	private static void AddVertex(ImmediateMesh mesh, Vector3 point, float u, float v)
	{
		mesh.SurfaceSetUV(new Vector2(u, v));
		mesh.SurfaceAddVertex(point);
	}
}