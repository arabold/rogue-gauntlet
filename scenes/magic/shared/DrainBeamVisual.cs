using Godot;

/// <summary>
/// Dynamic curved twin-strand beam linking caster and drained target, rebuilding camera-facing ribbon geometry as either moves.
/// </summary>
public partial class DrainBeamVisual : Node3D, IPooledNode
{
	[Export] public MeshInstance3D BeamMesh { get; set; }
	[Export] public MeshInstance3D TargetOrb { get; set; }
	[Export] public OmniLight3D Light { get; set; }
	[Export] public VisualEffectTimeline Timeline { get; set; }
	[Export] public float Width { get; set; } = 0.22f;

	private const int Steps = 16;
	private Vector3 _start;
	private Vector3 _target;
	private Vector3 _end = Vector3.Forward * 3f;
	private float _age;
	private readonly SurfaceTool _surface = new();

	public void OnSpawnedFromPool()
	{
		_age = 0;
		Visible = true;
		SetProcess(true);
	}

	public void OnDespawnedToPool() => SetProcess(false);

	public void Configure(float duration, float width, int level = 1)
	{
		int tier = Mathf.Clamp(level, 1, SpellLevels.Max);
		Width = width;
		if (Timeline != null)
		{
			Timeline.Duration = duration;
			Timeline.SetLightMultiplier(1f + 0.14f * (tier - 1));
		}
	}

	public void UpdateEndpoints(Vector3 start, Vector3 end)
	{
		_start = start;
		_target = end;
		if (!IsInsideTree()) return;
		GlobalPosition = start;
		_end = ToLocal(end);
		if (_end.LengthSquared() < 0.001f) _end = Vector3.Forward * 3f;
		if (TargetOrb != null) TargetOrb.Position = _end;
		if (Light != null) Light.Position = _end * 0.5f;
	}

	public void EndEarly()
	{
		Visible = false;
		SetProcess(false);
		if (ScenePool.IsTracked(this)) ScenePool.Despawn(this);
		else QueueFree();
	}

	public override void _Ready()
	{
		UpdateEndpoints(_start, _target);
		Rebuild();
	}

	public override void _Process(double delta)
	{
		if (Timeline != null && !Timeline.Started) return;
		_age += (float)delta;
		Rebuild();
	}

	private void Rebuild()
	{
		if (BeamMesh == null) return;
		Vector3 view = GetViewport()?.GetCamera3D()?.GlobalTransform.Basis.Z ?? Vector3.Back;
		Vector3 direction = _end.Normalized();
		if (direction.LengthSquared() < 0.001f) direction = Vector3.Forward;
		Vector3 side = direction.Cross(view).Normalized();
		if (side.LengthSquared() < 0.001f) side = Vector3.Right;
		Vector3 up = direction.Cross(side).Normalized();

		_surface.Clear();
		_surface.Begin(Mesh.PrimitiveType.Triangles);
		AddStrand(side, up, Width, 0.24f, 0f);
		AddStrand(side, up, Width * 0.55f, 0.16f, Mathf.Pi);
		BeamMesh.Mesh = _surface.Commit();
	}

	private void AddStrand(Vector3 side, Vector3 up, float width, float swayAmplitude, float phaseOffset)
	{
		Vector3 previous = Vector3.Zero;
		float prevScale = 0.65f;
		for (int i = 1; i <= Steps; i++)
		{
			float t = i / (float)Steps;
			float envelope = Mathf.Sin(Mathf.Pi * t);
			float wave = Mathf.Sin(t * Mathf.Tau * 1.5f + _age * 7.5f + phaseOffset) * swayAmplitude * envelope;
			float lift = Mathf.Cos(t * Mathf.Tau + _age * 5.2f + phaseOffset) * (swayAmplitude * 0.5f) * envelope;
			Vector3 point = _end * t + side * wave + up * lift;
			float scale = 0.65f + 0.55f * envelope;
			LightningArc.AddSegment(_surface, previous, side * (width * prevScale), point, side * (width * scale), (i - 1f) / Steps, t);
			previous = point;
			prevScale = scale;
		}
	}
}
