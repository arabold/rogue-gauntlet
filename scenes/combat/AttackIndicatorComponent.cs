using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// Optional actor capability that renders attack footprints and projectile aim cues. Each frame names its shape. Circles,
/// cones and lanes draw unit meshes shared by every indicator, posed by the node's transform and sized by the shader's lane
/// uniforms, so a warning that follows aim or grows never rebuilds a mesh; only a new footprint outline or spread builds one.
/// </summary>
[Tool, GlobalClass]
public partial class AttackIndicatorComponent : MeshInstance3D
{
	private static readonly StringName ColorParameter = "color";
	private static readonly StringName FillProgressParameter = "fill_progress";
	private static readonly StringName StageParameter = "stage";
	private static readonly StringName ShapeModeParameter = "shape_mode";
	private static readonly StringName LaneWidthParameter = "lane_width";
	private static readonly StringName LaneFarWidthParameter = "lane_far_width";
	private static readonly StringName LaneLengthParameter = "lane_length";
	private static readonly StringName ThreatLevelParameter = "threat_level";
	private static readonly StringName NoiseParameter = "plasma_noise";
	/// <summary>Spread lanes this close in angle (radians) are the same spread, so float noise in a turning aim keeps its mesh.</summary>
	private const float SpreadAngleTolerance = 0.001f;
	private static Shader _shader;
	private static Texture3D _noise;
	private static ArrayMesh _circleMesh;
	private static ArrayMesh _laneMesh;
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
	private ArrayMesh _footprintMesh;
	private Vector2[] _footprint = [];
	private ArrayMesh _spreadMesh;
	private float[] _spreadAngles = [];
	private readonly List<float> _laneAngles = [];
	private float _boundsReach;
	private Rect2 _footprintArea;
	private Rect2 _coveredArea;

	public bool IsCommitted => _lastStage is AttackIndicatorStage.Committed or AttackIndicatorStage.Released;

	/// <summary>
	/// The ground the shown warning covers, in meters around its origin: X across its aim, Y along it (forward is -Y).
	/// Empty while nothing is shown.
	/// </summary>
	public Rect2 CoveredArea => _coveredArea;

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
	[Export] public AttackIndicatorShape PreviewShape { get; set; } = AttackIndicatorShape.Footprint;
	/// <summary>The preview's reach: a footprint's or shot's length, a circle's radius.</summary>
	[Export] public float PreviewReach { get; set; } = 1.5f;
	[Export] public float PreviewWidth { get; set; } = 0.8f;
	[Export] public AttackThreatTier PreviewThreat { get; set; } = AttackThreatTier.Normal;
	[Export(PropertyHint.Range, "0,1,0.01")] public float PreviewAimProgress { get; set; }
	[Export(PropertyHint.Range, "0,80,1")] public float PreviewAimHalfAngleDegrees { get; set; } = 35;

	public override void _Ready()
	{
		EnsureMaterial();
		Visible = false;
		ApplyProfile();
		SetProcess(Engine.IsEditorHint());
	}

	/// <summary>
	/// The mesh, its bounds and its material are drawn here, in the editor too, so they are never saved: a scene opened in
	/// the editor would otherwise store the indicator's generated material and preview mesh.
	/// </summary>
	public override void _ValidateProperty(Godot.Collections.Dictionary property)
	{
		StringName name = property["name"].AsStringName();
		if (name != PropertyName.MaterialOverride && name != PropertyName.Mesh && name != PropertyName.CustomAabb) return;
		property["usage"] = (long)((PropertyUsageFlags)property["usage"].AsInt64() & ~PropertyUsageFlags.Storage);
	}

	public override void _Process(double delta)
	{
		if (Engine.IsEditorHint())
		{
			if (EditorPreview) Present(new(default, AttackIndicatorStage.Aiming, PreviewThreat, PreviewShape, GlobalPosition,
				-GlobalBasis.Z, PreviewReach, BuildBar(PreviewReach, PreviewWidth), AimProgress: PreviewAimProgress,
				AimHalfAngleDegrees: PreviewAimHalfAngleDegrees));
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
		EnsureMaterial();
		float easedAimProgress = Mathf.Pow(Mathf.Clamp(frame.AimProgress, 0, 1), Mathf.Max(0.01f, _profile.AimConeGrowthExponent));
		Vector3 direction = frame.Shape == AttackIndicatorShape.Line && frame.Directions is { Length: 1 } ? frame.Directions[0] : frame.Direction;
		direction.Y = 0;
		if (direction.LengthSquared() < 0.0001f) direction = Vector3.Forward;
		Basis basis = Basis.LookingAt(direction.Normalized(), Vector3.Up);
		switch (frame.Shape)
		{
			case AttackIndicatorShape.Circle:
				float radius = Mathf.Max(0.05f, frame.Length);
				basis = basis.Scaled(new Vector3(radius, 1, radius));
				UseMesh(CircleMesh, 0);
				_coveredArea = new Rect2(-radius, -radius, 2 * radius, 2 * radius);
				break;
			case AttackIndicatorShape.Cone:
				PoseCone(frame, easedAimProgress);
				break;
			case AttackIndicatorShape.Line:
				PoseLanes(frame, basis);
				break;
			default:
				UseMesh(FootprintMesh(frame.Footprint), 0);
				_coveredArea = Mesh != null ? _footprintArea : default;
				break;
		}
		GlobalTransform = new Transform3D(basis, frame.Origin);
		SetProcess(Engine.IsEditorHint());
		float opacity = frame.Stage switch
		{
			AttackIndicatorStage.Aiming => Mathf.Lerp(_profile.AimingStartOpacity, _profile.AimingOpacity, easedAimProgress),
			AttackIndicatorStage.Committed => _profile.CommittedOpacity,
			_ => _profile.AttackingOpacity
		};
		SetColor(GamePalette.Warning(frame.ThreatTier) with { A = Mathf.Clamp(opacity, 0, 1) });
		_material.SetShaderParameter(ShapeModeParameter, (int)frame.Shape);
		_material.SetShaderParameter(FillProgressParameter, frame.Stage == AttackIndicatorStage.Aiming ? easedAimProgress : 1f);
		_material.SetShaderParameter(StageParameter, (int)frame.Stage);
		_material.SetShaderParameter(ThreatLevelParameter, (float)(int)frame.ThreatTier);
		Visible = true;
	}

	/// <summary>End only the execution that owns the current cue; an area spell can fade briefly into its burst.</summary>
	public void End(AttackIdentity execution, bool interrupted)
	{
		if (_execution != execution) return;
		if (!interrupted && _lastStage == AttackIndicatorStage.Released && _profile != null && _profile.ReleaseFadeDuration > 0)
		{
			if (_releaseRemaining > 0) return; // Finishing recovery must not restart a release fade.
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
		_coveredArea = default;
		Visible = false;
		Mesh = null;
		SetProcess(Engine.IsEditorHint());
	}

	public override void _ExitTree()
	{
		Mesh = null;
		_footprintMesh?.Dispose();
		_footprintMesh = null;
		_footprint = [];
		_spreadMesh?.Dispose();
		_spreadMesh = null;
		_spreadAngles = [];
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
		if (_material != null) return;
		_shader ??= GD.Load<Shader>("res://scenes/combat/attack_indicator.gdshader");
		_noise ??= GD.Load<Texture3D>("res://scenes/combat/attack_indicator_noise.tres");
		_material = new ShaderMaterial { Shader = _shader };
		_material.SetShaderParameter(NoiseParameter, _noise);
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

	/// <summary>
	/// Draws <paramref name="mesh"/>. A lane's vertices are placed by the shader, so its culling bounds come from
	/// <paramref name="reach"/>, the farthest it can extend; 0 keeps the mesh's own bounds.
	/// </summary>
	private void UseMesh(ArrayMesh mesh, float reach)
	{
		if (Mesh != mesh) Mesh = mesh;
		if (reach == _boundsReach) return;
		_boundsReach = reach;
		CustomAabb = reach > 0 ? new Aabb(new Vector3(-reach, -0.5f, -reach), new Vector3(2 * reach, 1, 2 * reach)) : default;
	}

	/// <summary>Start with the attack's authored aim cone and taper its far edge to the projectile lane at lock.</summary>
	private void PoseCone(in AttackIndicatorFrame frame, float easedAimProgress)
	{
		float laneWidth = _profile.ProjectileWidth;
		float tangent = Mathf.Tan(Mathf.DegToRad(Mathf.Clamp(frame.AimHalfAngleDegrees, 0, 80)));
		float length = Mathf.Max(0, frame.Length);
		float shownLength = Mathf.Lerp(length * Mathf.Clamp(_profile.AimConeStartLengthScale, 0.1f, 1), length, easedAimProgress);
		float farWidth = Mathf.Lerp(Mathf.Max(laneWidth, 2 * shownLength * tangent), laneWidth, Mathf.Clamp(frame.AimProgress, 0, 1));
		// The cone only narrows and lengthens as it aims, so the cone at full length bounds every frame of it.
		UseMesh(LaneMesh, length + Mathf.Max(laneWidth, 2 * length * tangent));
		SetLane(laneWidth, farWidth, shownLength);
		_coveredArea = LaneArea(0, laneWidth, farWidth, shownLength);
	}

	/// <summary>One lane per direction, turned relative to <paramref name="basis"/>; a spread keeps its mesh while it turns.</summary>
	private void PoseLanes(in AttackIndicatorFrame frame, Basis basis)
	{
		float width = _profile.ProjectileWidth;
		float length = Mathf.Max(0, frame.Length);
		float reach = length + width;
		if (frame.Directions is not { Length: > 1 })
		{
			UseMesh(LaneMesh, reach);
			_coveredArea = LaneArea(0, width, width, length);
		}
		else
		{
			Basis inverse = basis.Inverse();
			_laneAngles.Clear();
			foreach (Vector3 lane in frame.Directions)
			{
				Vector3 local = inverse * lane;
				_laneAngles.Add(Mathf.Atan2(local.X, -local.Z));
			}
			UseMesh(SpreadMesh(_laneAngles), reach);
			_coveredArea = LaneArea(_laneAngles[0], width, width, length);
			foreach (float angle in _laneAngles) _coveredArea = _coveredArea.Merge(LaneArea(angle, width, width, length));
		}
		SetLane(width, width, length);
	}

	/// <summary>The ground one lane turned by <paramref name="angle"/> from the aim covers.</summary>
	private static Rect2 LaneArea(float angle, float width, float farWidth, float length) =>
		new Rect2(new Vector2(-width / 2, 0).Rotated(angle), Vector2.Zero)
			.Expand(new Vector2(width / 2, 0).Rotated(angle))
			.Expand(new Vector2(farWidth / 2, -length).Rotated(angle))
			.Expand(new Vector2(-farWidth / 2, -length).Rotated(angle));

	private void SetLane(float width, float farWidth, float length)
	{
		_material.SetShaderParameter(LaneWidthParameter, width);
		_material.SetShaderParameter(LaneFarWidthParameter, farWidth);
		_material.SetShaderParameter(LaneLengthParameter, length);
	}

	/// <summary>The footprint's mesh, rebuilt in place only when its outline changes; moving or tinting it does not.</summary>
	private ArrayMesh FootprintMesh(Vector2[] outline)
	{
		if (outline is not { Length: >= 3 }) return null;
		_footprintMesh ??= new ArrayMesh();
		if (outline.AsSpan().SequenceEqual(_footprint)) return _footprintMesh;
		_footprint = (Vector2[])outline.Clone();
		float minX = outline[0].X, maxX = minX, minY = outline[0].Y, maxY = minY;
		foreach (Vector2 point in outline)
		{
			minX = Mathf.Min(minX, point.X); maxX = Mathf.Max(maxX, point.X);
			minY = Mathf.Min(minY, point.Y); maxY = Mathf.Max(maxY, point.Y);
		}
		_footprintArea = new Rect2(minX, minY, maxX - minX, maxY - minY);
		float width = Mathf.Max(0.05f, maxX - minX), length = Mathf.Max(0.05f, maxY - minY);
		// UV runs across the outline's bounds and along it from the actor (y = 0) to its far end, as the shader expects.
		Vector2 Uv(Vector2 point) => new(Mathf.Clamp((point.X - minX) / width, 0, 1), Mathf.Clamp((maxY - point.Y) / length, 0, 1));
		var fans = new FanMesh();
		fans.Add(outline, Uv);
		_footprintMesh.ClearSurfaces();
		fans.CommitTo(_footprintMesh);
		return _footprintMesh;
	}

	/// <summary>A spread's lanes, rebuilt only when their angles relative to the aim change.</summary>
	private ArrayMesh SpreadMesh(List<float> angles)
	{
		_spreadMesh ??= new ArrayMesh();
		if (SameAngles(angles, _spreadAngles)) return _spreadMesh;
		_spreadAngles = angles.ToArray();
		var fans = new FanMesh();
		foreach (float angle in _spreadAngles) fans.AddLane(angle);
		_spreadMesh.ClearSurfaces();
		fans.CommitTo(_spreadMesh);
		return _spreadMesh;
	}

	private static bool SameAngles(List<float> angles, float[] built)
	{
		if (angles.Count != built.Length) return false;
		for (int i = 0; i < built.Length; i++)
			if (Mathf.Abs(angles[i] - built[i]) > SpreadAngleTolerance) return false;
		return true;
	}

	/// <summary>A unit circle around the origin; the node's scale makes it any radius.</summary>
	private static ArrayMesh CircleMesh => _circleMesh ??= BuildCircleMesh();

	/// <summary>One unit lane along -Z, sized and tapered into any cone or lane by the shader.</summary>
	private static ArrayMesh LaneMesh => _laneMesh ??= BuildLaneMesh();

	private static ArrayMesh BuildCircleMesh()
	{
		var fans = new FanMesh();
		fans.Add(MeleeAttackProfile.RadialOutline(1), point => point);
		return fans.CommitTo(new ArrayMesh());
	}

	private static ArrayMesh BuildLaneMesh()
	{
		var fans = new FanMesh();
		fans.AddLane(0);
		return fans.CommitTo(new ArrayMesh());
	}

	private static Vector2[] BuildBar(float length, float width) =>
		[new(-width / 2, 0), new(width / 2, 0), new(width / 2, -length), new(-width / 2, -length)];

	/// <summary>
	/// Triangle fans around each outline's centroid, in one surface. UV2.x is 1 on an outline and 0 at its centre, the
	/// shader's distance to the edge; UV2.y is a lane's turn from the aim, which the shader applies.
	/// </summary>
	private sealed class FanMesh
	{
		private static readonly Vector2[] LaneCorners = [new(0, 0), new(1, 0), new(1, 1), new(0, 1)];
		private readonly List<Vector3> _vertices = [];
		private readonly List<Vector2> _uvs = [];
		private readonly List<Vector2> _uv2s = [];
		private readonly List<int> _indices = [];

		public void Add(ReadOnlySpan<Vector2> outline, Func<Vector2, Vector2> uv, float laneAngle = 0)
		{
			int start = _vertices.Count;
			Vector2 center = Vector2.Zero;
			foreach (Vector2 point in outline)
			{
				_vertices.Add(new Vector3(point.X, 0, point.Y));
				_uvs.Add(uv(point));
				_uv2s.Add(new Vector2(1, laneAngle));
				center += point;
			}
			center /= outline.Length;
			_vertices.Add(new Vector3(center.X, 0, center.Y));
			_uvs.Add(uv(center));
			_uv2s.Add(new Vector2(0, laneAngle));
			for (int i = 0; i < outline.Length; i++)
				_indices.AddRange([start + outline.Length, start + i, start + (i + 1) % outline.Length]);
		}

		/// <summary>A unit lane (UV across and along it) turned by <paramref name="angle"/>; the shader sizes it.</summary>
		public void AddLane(float angle)
		{
			Span<Vector2> outline = stackalloc Vector2[LaneCorners.Length];
			for (int i = 0; i < outline.Length; i++)
				outline[i] = new Vector2(LaneCorners[i].X - 0.5f, -LaneCorners[i].Y).Rotated(angle);
			Add(outline, point => UnitLaneUv(point, angle), angle);
		}

		private static Vector2 UnitLaneUv(Vector2 point, float angle)
		{
			Vector2 local = point.Rotated(-angle);
			return new Vector2(local.X + 0.5f, -local.Y);
		}

		public ArrayMesh CommitTo(ArrayMesh mesh)
		{
			using var arrays = new Godot.Collections.Array();
			arrays.Resize((int)Mesh.ArrayType.Max);
			arrays[(int)Mesh.ArrayType.Vertex] = _vertices.ToArray();
			arrays[(int)Mesh.ArrayType.TexUV] = _uvs.ToArray();
			arrays[(int)Mesh.ArrayType.TexUV2] = _uv2s.ToArray();
			arrays[(int)Mesh.ArrayType.Index] = _indices.ToArray();
			mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
			return mesh;
		}
	}
}
