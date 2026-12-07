using Godot;
using System;

/// <summary>Optional actor capability that renders attack footprints and projectile aim cues.</summary>
[Tool, GlobalClass]
public partial class AttackIndicatorComponent : MeshInstance3D
{
	private static readonly StringName ColorParameter = "color";
	private static readonly StringName FillProgressParameter = "fill_progress";
	private static readonly StringName StageParameter = "stage";
	private static readonly StringName ShapeModeParameter = "shape_mode";
	private static readonly StringName LaneWidthParameter = "lane_width";
	private static readonly StringName ThreatLevelParameter = "threat_level";
	private static Shader _shader;
	private AttackIndicatorProfile _profile;
	/// <summary>A floor overlay, so the warning reads on every tile, rug and stair; see ground_overlay.gdshaderinc.</summary>
	private ShaderMaterial _material;
	private Color _color;
	private AttackIdentity _execution;
	private AttackIndicatorStage _lastStage;
	private float _releaseRemaining;
	private bool _shown;
	private bool _enabled = true;
	private bool _editorPreview;
	private ArrayMesh _geometryMesh;
	private AttackIndicatorFrame _geometry;
	private (float Width, float StartLength, float Growth) _geometryProfile;

	/// <summary>The shader's <c>shape_mode</c>; its mode 4, a lob's inward landing ring, is set by that ring's own scene.</summary>
	private enum ShapeMode { DirectionalMelee, RadialOutward, ProjectileCone, ProjectileLane }
	public bool IsCommitted => _lastStage is AttackIndicatorStage.Committed or AttackIndicatorStage.Attacking or AttackIndicatorStage.Released;

	[Export]
	public AttackIndicatorProfile Profile
	{
		get => _profile;
		set { _profile = value; if (IsNodeReady()) ApplyProfile(); }
	}
	[Export]
	public bool Enabled
	{
		get => _enabled;
		set { _enabled = value; if (!value && IsNodeReady()) Clear(); }
	}
	[Export]
	public bool EditorPreview
	{
		get => _editorPreview;
		set
		{
			_editorPreview = value;
			if (IsNodeReady() && !value) Clear();
		}
	}
	[Export] public float PreviewReach { get; set; } = 1.5f;
	[Export] public float PreviewWidth { get; set; } = 0.8f;
	[Export] public AttackThreatTier PreviewThreat { get; set; } = AttackThreatTier.Normal;
	[Export] public bool PreviewProjectileAiming { get; set; }
	[Export(PropertyHint.Range, "0,1,0.01")] public float PreviewAimProgress { get; set; }
	[Export(PropertyHint.Range, "0,80,1")] public float PreviewAimHalfAngleDegrees { get; set; } = 35;

	public override void _Ready()
	{
		EnsureMaterial();
		Visible = false;
		ApplyProfile();
		SetProcess(Engine.IsEditorHint());
	}

	public override void _Process(double delta)
	{
		if (Engine.IsEditorHint())
		{
			if (EditorPreview && PreviewProjectileAiming)
				Present(new(default, AttackIndicatorStage.Aiming, PreviewThreat, true,
					GlobalPosition, -GlobalBasis.Z, PreviewReach, [], AimProgress: PreviewAimProgress,
					AimHalfAngleDegrees: PreviewAimHalfAngleDegrees));
			else if (EditorPreview) Present(new(default, AttackIndicatorStage.Aiming, PreviewThreat, false,
				GlobalPosition, -GlobalBasis.Z, PreviewReach, CreatePreviewFootprint()));
			else Clear();
			return;
		}
		if (_releaseRemaining <= 0 || !_shown || _profile == null) return;
		_releaseRemaining = Mathf.Max(0, _releaseRemaining - (float)delta);
		if (_releaseRemaining <= 0) Clear();
		else SetOpacity(_profile.AttackingOpacity * Mathf.Clamp(_releaseRemaining / Mathf.Max(0.001f, _profile.ReleaseFadeDuration), 0, 1));
	}

	/// <summary>Display one immutable attack frame without consulting or changing gameplay state.</summary>
	public void Present(in AttackIndicatorFrame frame)
	{
		if (!Enabled || _profile == null || !IsInsideTree()) { Clear(); return; }
		_execution = frame.Execution;
		_lastStage = frame.Stage;
		_releaseRemaining = 0;
		_shown = true;
		var direction = frame.Direction; direction.Y = 0;
		if (direction.LengthSquared() < 0.0001f) direction = Vector3.Forward;
		Basis basis = Basis.LookingAt(direction.Normalized(), Vector3.Up);
		GlobalTransform = new Transform3D(basis, frame.Origin + Vector3.Up * _profile.GroundOffset);
		EnsureMaterial();
		if (!HasSameGeometry(frame))
		{
			_geometryMesh ??= new ArrayMesh();
			_geometryMesh.ClearSurfaces();
			_material.SetShaderParameter(ShapeModeParameter, (int)BuildMesh(_geometryMesh, frame));
			_material.SetShaderParameter(LaneWidthParameter, _profile.ProjectileWidth);
			_geometry = frame with
			{
				Execution = default,
				Footprint = frame.Footprint is { Length: > 0 } ? (Vector2[])frame.Footprint.Clone() : [],
				Directions = frame.Directions is { Length: > 0 } ? (Vector3[])frame.Directions.Clone() : []
			};
			_geometryProfile = (_profile.ProjectileWidth, _profile.AimConeStartLengthScale, _profile.AimConeGrowthExponent);
		}
		Mesh = _geometryMesh;
		SetProcess(Engine.IsEditorHint());
		float easedAimProgress = Mathf.Pow(Mathf.Clamp(frame.AimProgress, 0, 1), Mathf.Max(0.01f, _profile.AimConeGrowthExponent));
		float opacity = frame.Stage switch
		{
			AttackIndicatorStage.Aiming => Mathf.Lerp(_profile.AimingStartOpacity, _profile.AimingOpacity, easedAimProgress),
			AttackIndicatorStage.Committed => _profile.CommittedOpacity,
			_ => _profile.AttackingOpacity
		};
		SetColor(GamePalette.Warning(frame.ThreatTier) with { A = Mathf.Clamp(opacity, 0, 1) });
		_material.SetShaderParameter(FillProgressParameter, frame.Stage == AttackIndicatorStage.Aiming ? easedAimProgress : 1f);
		_material.SetShaderParameter(StageParameter, (int)frame.Stage);
		_material.SetShaderParameter(ThreatLevelParameter, (float)(int)frame.ThreatTier);
		Visible = true;
	}

	/// <summary>End only the execution that owns the current cue; a released projectile may leave a short tail.</summary>
	public void End(AttackIdentity execution, bool interrupted)
	{
		if (_execution != execution) return;
		if (!interrupted && _lastStage == AttackIndicatorStage.Released && _profile != null && _profile.ReleaseFadeDuration > 0)
		{
			_releaseRemaining = _profile.ReleaseFadeDuration;
			SetProcess(true);
			return;
		}
		Clear();
	}

	public void Clear()
	{
		_execution = default;
		_lastStage = default;
		_releaseRemaining = 0;
		_shown = false;
		Visible = false;
		Mesh = null;
		SetProcess(Engine.IsEditorHint());
	}

	public override void _ExitTree()
	{
		Mesh = null;
		_geometryMesh?.Dispose();
		_geometryMesh = null;
		_geometry = default;
	}

	public override string[] _GetConfigurationWarnings()
	{
		return Profile == null ? ["Assign an AttackIndicatorProfile to render attack warnings."] : [];
	}

	private void ApplyProfile()
	{
		if (_profile == null) { Clear(); return; }
		if (_material != null) SetColor(GamePalette.Warning(AttackThreatTier.Normal));
	}

	private void EnsureMaterial()
	{
		_shader ??= GD.Load<Shader>("res://scenes/combat/attack_indicator.gdshader");
		_material ??= new ShaderMaterial { Shader = _shader };
		MaterialOverride = _material;
	}

	private void SetOpacity(float opacity)
	{
		if (_material == null) return;
		SetColor(_color with { A = Mathf.Clamp(opacity, 0, 1) });
	}

	private void SetColor(Color color)
	{
		_color = color;
		_material.SetShaderParameter(ColorParameter, color);
	}

	/// <summary>Only geometry inputs invalidate the single cached mesh; moving and tinting a warning do not.</summary>
	private bool HasSameGeometry(in AttackIndicatorFrame frame)
	{
		if (_geometryMesh == null || frame.IsProjectile != _geometry.IsProjectile) return false;
		if (!frame.IsProjectile) return frame.Footprint.AsSpan().SequenceEqual(_geometry.Footprint);
		if (frame.Length != _geometry.Length || _profile.ProjectileWidth != _geometryProfile.Width) return false;
		bool cone = frame.Stage == AttackIndicatorStage.Aiming && frame.AimHalfAngleDegrees > 0;
		bool previousCone = _geometry.Stage == AttackIndicatorStage.Aiming && _geometry.AimHalfAngleDegrees > 0;
		if (cone != previousCone) return false;
		if (cone) return frame.AimProgress == _geometry.AimProgress && frame.AimHalfAngleDegrees == _geometry.AimHalfAngleDegrees
			&& _profile.AimConeStartLengthScale == _geometryProfile.StartLength && _profile.AimConeGrowthExponent == _geometryProfile.Growth;
		return frame.Direction == _geometry.Direction && frame.Directions.AsSpan().SequenceEqual(_geometry.Directions);
	}

	private ShapeMode BuildMesh(ArrayMesh mesh, in AttackIndicatorFrame frame)
	{
		if (!frame.IsProjectile) return AddSurface(mesh, frame.Footprint) ? ShapeMode.RadialOutward : ShapeMode.DirectionalMelee;
		if (frame.Stage == AttackIndicatorStage.Aiming && frame.AimHalfAngleDegrees > 0)
		{
			AddSurface(mesh, BuildAimCone(frame.Length, _profile.ProjectileWidth,
				frame.AimHalfAngleDegrees, frame.AimProgress, _profile), isQuad: true);
			return ShapeMode.ProjectileCone;
		}
		var basis = Basis.LookingAt(frame.Direction.Normalized(), Vector3.Up);
		var directions = frame.Directions is { Length: > 0 } ? frame.Directions : [frame.Direction];
		foreach (var lane in directions)
		{
			Vector3 local = basis.Inverse() * lane; local.Y = 0;
			float angle = Mathf.Atan2(local.X, -local.Z);
			Vector2[] points = BuildBar(frame.Length, _profile.ProjectileWidth);
			for (int i = 0; i < points.Length; i++) points[i] = points[i].Rotated(angle);
			AddSurface(mesh, points, isQuad: true);
		}
		return ShapeMode.ProjectileLane;
	}

	private static bool AddSurface(ArrayMesh mesh, Vector2[] points, bool isQuad = false)
	{
		if (points == null || points.Length < 3) return false;
		int count = points.Length;
		var vertices = new Vector3[count + 1];
		var uvs = new Vector2[count + 1];
		var uv2s = new Vector2[count + 1];
		Vector2 center = Vector2.Zero;
		float minX = points[0].X, maxX = points[0].X, minY = points[0].Y, maxY = points[0].Y;
		for (int i = 0; i < count; i++)
		{
			Vector2 pt = points[i];
			vertices[i] = new Vector3(pt.X, 0, pt.Y);
			center += pt;
			if (pt.X < minX) minX = pt.X;
			if (pt.X > maxX) maxX = pt.X;
			if (pt.Y < minY) minY = pt.Y;
			if (pt.Y > maxY) maxY = pt.Y;
		}
		center /= count;
		vertices[count] = new Vector3(center.X, 0, center.Y);

		float length = isQuad && count == 4
			? Mathf.Max(0.05f, points[0].Lerp(points[1], 0.5f).DistanceTo(points[2].Lerp(points[3], 0.5f)))
			: Mathf.Max(0.05f, maxY - minY);
		float width = Mathf.Max(0.05f, maxX - minX);
		bool isRadial = !isQuad && minY < -0.1f && maxY > 0.1f && center.Length() < 0.2f * Mathf.Max(width, length);

		if (isQuad && count == 4)
		{
			uvs[0] = new Vector2(0f, 0f);
			uvs[1] = new Vector2(1f, 0f);
			uvs[2] = new Vector2(1f, 1f);
			uvs[3] = new Vector2(0f, 1f);
			uvs[4] = new Vector2(0.5f, 0.5f);
		}
		else if (isRadial)
		{
			float halfWidth = width * 0.5f;
			float halfLength = length * 0.5f;
			for (int i = 0; i < count; i++)
				uvs[i] = new Vector2((points[i].X - center.X) / halfWidth, (points[i].Y - center.Y) / halfLength);
			uvs[count] = Vector2.Zero;
		}
		else
		{
			for (int i = 0; i < count; i++)
				uvs[i] = new Vector2(Mathf.Clamp((points[i].X - minX) / width, 0f, 1f), Mathf.Clamp((maxY - points[i].Y) / length, 0f, 1f));
			uvs[count] = new Vector2(Mathf.Clamp((center.X - minX) / width, 0f, 1f), Mathf.Clamp((maxY - center.Y) / length, 0f, 1f));
		}

		for (int i = 0; i < count; i++) uv2s[i] = new Vector2(1f, length);
		uv2s[count] = new Vector2(0f, length);

		var indices = new int[count * 3];
		for (int i = 0; i < count; i++)
		{
			int at = i * 3;
			indices[at] = count;
			indices[at + 1] = i;
			indices[at + 2] = (i + 1) % count;
		}
		using var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max);
		arrays[(int)Mesh.ArrayType.Vertex] = vertices;
		arrays[(int)Mesh.ArrayType.TexUV] = uvs;
		arrays[(int)Mesh.ArrayType.TexUV2] = uv2s;
		arrays[(int)Mesh.ArrayType.Index] = indices;
		mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
		return isRadial;
	}

	private static Vector2[] BuildBar(float length, float width) =>
		[new(-width / 2, 0), new(width / 2, 0), new(width / 2, -length), new(-width / 2, -length)];

	/// <summary>Start with the attack's authored aim cone and taper its far edge to the projectile lane at lock.</summary>
	private static Vector2[] BuildAimCone(float length, float laneWidth, float halfAngleDegrees, float progress,
		AttackIndicatorProfile profile)
	{
		float normalizedProgress = Mathf.Clamp(progress, 0, 1);
		float growth = Mathf.Pow(normalizedProgress, Mathf.Max(0.01f, profile.AimConeGrowthExponent));
		float shownLength = Mathf.Lerp(length * Mathf.Clamp(profile.AimConeStartLengthScale, 0.1f, 1), length, growth);
		float angle = Mathf.DegToRad(Mathf.Clamp(halfAngleDegrees, 0, 80));
		float coneWidth = 2 * Mathf.Max(0, shownLength) * Mathf.Tan(angle);
		float endWidth = Mathf.Lerp(Mathf.Max(laneWidth, coneWidth), laneWidth, normalizedProgress);
		return [new(-laneWidth / 2, 0), new(laneWidth / 2, 0), new(endWidth / 2, -shownLength), new(-endWidth / 2, -shownLength)];
	}

	private Vector2[] CreatePreviewFootprint() => BuildBar(PreviewReach, PreviewWidth);
}