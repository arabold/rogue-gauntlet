using System.Collections.Generic;
using Godot;

/// <summary>
/// Renders ground click ripples via <c>ground_overlay.gdshader</c>, colored 3D hover outlines via
/// <c>hover_outline.gdshader</c>, drives hovered enemy nameplates, and updates the OS pointer cursor shape.
/// </summary>
[GlobalClass]
public partial class PointerFeedbackComponent : Node
{
	private static readonly StringName ColorParam = "color";
	private static readonly StringName OutlineColorParam = "outline_color";
	private static readonly StringName OutlineWidthParam = "outline_width";
	private const int OutlineMaskRenderPriority = FloorDiscovery.AboveFogRenderPriority + 1;
	private const int OutlineShellRenderPriority = FloorDiscovery.AboveFogRenderPriority + 2;
	private const int RingSegments = 28;
	private const float RingInnerRadius = 0.82f;
	private const float RingOuterRadius = 1.0f;

	private static ArrayMesh _ringMesh;

	[Export] public PlayerPointerController PointerController { get; set; }
	[Export] public Player Player { get; set; }
	[Export] public Shader GroundOverlayShader { get; set; }
	[Export] public Shader HoverOutlineMaskShader { get; set; }
	[Export] public Shader HoverOutlineShader { get; set; }
	[Export(PropertyHint.Range, "0.1,1.5,0.05")] public float MovePulseDuration { get; set; } = 0.35f;
	[Export(PropertyHint.Range, "0.5,8.0,0.25")] public float OutlineWidth { get; set; } = 3.0f;

	public int ActiveOutlineCount => _outlineHelpers.Count;
	public Color ActiveOutlineColor { get; private set; }

	private MeshInstance3D _moveRing;
	private ShaderMaterial _moveMaterial;
	private ShaderMaterial _outlineMaskMaterial;
	private ShaderMaterial _outlineMaterial;
	private readonly List<MeshInstance3D> _outlineSources = [];
	private readonly List<(MeshInstance3D Source, MeshInstance3D Outline, bool IsSkinned)> _outlineHelpers = [];

	private float _movePulseElapsed;
	private bool _movePulseActive;
	private EnemyBase _hoveredEnemy;
	private bool _isHeadless;
	private Input.CursorShape _currentCursor = Input.CursorShape.Arrow;

	public override void _Ready()
	{
		_isHeadless = DisplayServer.GetName() == "headless";
		Player ??= GetOwner<Player>();
		PointerController ??= Player?.PointerController;

		if (HoverOutlineMaskShader != null && HoverOutlineShader != null)
		{
			_outlineMaterial = new ShaderMaterial
			{
				Shader = HoverOutlineShader,
				RenderPriority = OutlineShellRenderPriority,
			};
			_outlineMaskMaterial = new ShaderMaterial
			{
				Shader = HoverOutlineMaskShader,
				RenderPriority = OutlineMaskRenderPriority,
				NextPass = _outlineMaterial,
			};
		}

		if (!_isHeadless)
		{
			EnsureMoveRing();
		}

		SetProcess(false);

		if (PointerController != null)
		{
			this.SubscribeUntilExit(
				PointerController,
				pc =>
				{
					pc.MoveDestinationIssued += OnMoveDestinationIssued;
					pc.HoverTargetChanged += OnHoverTargetChanged;
				},
				pc =>
				{
					pc.MoveDestinationIssued -= OnMoveDestinationIssued;
					pc.HoverTargetChanged -= OnHoverTargetChanged;
				});
		}
	}

	public override void _Notification(int what)
	{
		if (what == NotificationPaused || what == NotificationWMWindowFocusOut)
		{
			ClearFeedback();
		}
	}

	public override void _Process(double delta)
	{
		if (Player == null || Player.IsDead || GetTree()?.Paused == true)
		{
			ClearFeedback();
			return;
		}

		if (_movePulseActive && _moveRing != null)
		{
			_movePulseElapsed += (float)delta;
			float duration = Mathf.Max(0.05f, MovePulseDuration);
			float t = Mathf.Clamp(_movePulseElapsed / duration, 0f, 1f);
			if (t >= 1f)
			{
				_movePulseActive = false;
				_moveRing.Visible = false;
			}
			else
			{
				float scale = Mathf.Lerp(0.55f, 0.22f, t);
				_moveRing.Scale = new Vector3(scale, 1f, scale);
				Color color = GamePalette.MapHero with { A = 0.75f * (1f - t) };
				_moveMaterial.SetShaderParameter(ColorParam, color);
			}
		}

		SyncOutlineHelpers();
		UpdateProcessState();
	}

	public override void _ExitTree() => ClearFeedback();

	private void OnMoveDestinationIssued(Vector3 worldPosition)
	{
		if (_isHeadless || _moveRing == null) return;
		_moveRing.GlobalPosition = worldPosition;
		_moveRing.ResetPhysicsInterpolation();
		_moveRing.Scale = new Vector3(0.55f, 1f, 0.55f);
		_moveMaterial.SetShaderParameter(ColorParam, GamePalette.MapHero with { A = 0.75f });
		_moveRing.Visible = true;
		_movePulseElapsed = 0f;
		_movePulseActive = true;
		SetProcess(true);
	}

	private void OnHoverTargetChanged(Node3D enemy, Node3D interactive, Node3D stairs)
	{
		SetHoveredEnemyNameplate(enemy as EnemyBase);
		ClearHoverOutline();

		if (enemy != null)
		{
			ApplyCursor(Input.CursorShape.Cross);
			ApplyHoverOutline(ResolveEnemyVisualRoot(enemy), skipBranch: null, GamePalette.WarningUnblockable);
		}
		else if (interactive != null)
		{
			ApplyCursor(Input.CursorShape.PointingHand);
			(Node3D root, Node skip) = ResolveInteractiveVisualRoot(interactive);
			ApplyHoverOutline(root, skip, GamePalette.FeedKeyword);
		}
		else if (stairs != null)
		{
			ApplyCursor(Input.CursorShape.PointingHand);
			ApplyHoverOutline(ResolveStairsVisualRoot(stairs), skipBranch: null, GamePalette.FeedKeyword);
		}
		else
		{
			ApplyCursor(Input.CursorShape.Arrow);
		}
	}

	private void SyncOutlineHelpers()
	{
		for (int i = _outlineHelpers.Count - 1; i >= 0; i--)
		{
			(MeshInstance3D source, MeshInstance3D outline, bool isSkinned) = _outlineHelpers[i];
			if (!GodotObject.IsInstanceValid(source) || !GodotObject.IsInstanceValid(outline))
			{
				if (GodotObject.IsInstanceValid(outline))
				{
					outline.GetParent()?.RemoveChild(outline);
					outline.QueueFree();
				}
				_outlineHelpers.RemoveAt(i);
				continue;
			}

			if (isSkinned)
			{
				outline.Visible = source.Visible;
			}
		}
	}

	private static Node3D ResolveEnemyVisualRoot(Node3D enemy) =>
		enemy is EnemyBase eb && eb.Pivot != null ? eb.Pivot : enemy;

	private static (Node3D Root, Node SkipBranch) ResolveInteractiveVisualRoot(Node3D interactiveNode)
	{
		Node owner = interactiveNode is InteractiveComponent ? interactiveNode.GetParent() : interactiveNode;
		return owner switch
		{
			// A double door as a whole, as neither leaf stands for it.
			Door { SecondLeaf: not null, DoorVisual: { } whole } => (whole, null),
			Door door => (door.Leaf ?? door.DoorVisual ?? door, null),
			Shopkeeper keeper => (keeper.Appearance ?? keeper, null),
			Fountain fountain => (fountain, fountain.Liquid),
			Node3D parent3D => (parent3D, null),
			_ => (interactiveNode, null),
		};
	}

	private static Node3D ResolveStairsVisualRoot(Node3D stairsTrigger) =>
		StairsTrigger.FindStairRoot(stairsTrigger) ?? stairsTrigger.GetParent() as Node3D ?? stairsTrigger;

	private void ApplyHoverOutline(Node3D visualRoot, Node skipBranch, Color color)
	{
		if (visualRoot == null || !GodotObject.IsInstanceValid(visualRoot) || _outlineMaskMaterial == null || _outlineMaterial == null)
		{
			return;
		}

		_outlineSources.Clear();
		CollectOutlineMeshes(visualRoot, skipBranch, _outlineSources);
		if (_outlineSources.Count == 0)
		{
			return;
		}

		ActiveOutlineColor = color;
		_outlineMaterial.SetShaderParameter(OutlineColorParam, color);
		_outlineMaterial.SetShaderParameter(OutlineWidthParam, OutlineWidth);

		foreach (MeshInstance3D src in _outlineSources)
		{
			bool attachAsSibling = src.Skin != null && src.GetParent() != null;
			MeshInstance3D outline = VisualHelper.CreateMeshDuplicate(src, _outlineMaskMaterial, "_HoverOutline", attachAsSibling);
			_outlineHelpers.Add((src, outline, attachAsSibling));
		}

		UpdateProcessState();
	}

	private static void CollectOutlineMeshes(Node node, Node skipBranch, List<MeshInstance3D> results)
	{
		if (node == null || node == skipBranch || VisualHelper.IsHelper(node) || node is InteractiveComponent or DebugVolumeVisualizer)
		{
			return;
		}
		if (node is Node3D { Visible: false })
		{
			return;
		}
		if (node is MeshInstance3D { Mesh: not null } mesh)
		{
			results.Add(mesh);
		}
		int childCount = node.GetChildCount();
		for (int i = 0; i < childCount; i++)
		{
			CollectOutlineMeshes(node.GetChild(i), skipBranch, results);
		}
	}

	private void ClearHoverOutline()
	{
		foreach ((_, MeshInstance3D outline, _) in _outlineHelpers)
		{
			if (GodotObject.IsInstanceValid(outline))
			{
				outline.GetParent()?.RemoveChild(outline);
				outline.QueueFree();
			}
		}
		_outlineHelpers.Clear();
		UpdateProcessState();
	}

	private void SetHoveredEnemyNameplate(EnemyBase enemy)
	{
		if (ReferenceEquals(_hoveredEnemy, enemy)) return;
		if (GodotObject.IsInstanceValid(_hoveredEnemy) && GodotObject.IsInstanceValid(_hoveredEnemy.Nameplate))
		{
			_hoveredEnemy.Nameplate.ForceShown = false;
		}
		_hoveredEnemy = enemy;
		if (GodotObject.IsInstanceValid(_hoveredEnemy) && GodotObject.IsInstanceValid(_hoveredEnemy.Nameplate))
		{
			_hoveredEnemy.Nameplate.ForceShown = true;
		}
	}

	private void ClearFeedback()
	{
		SetHoveredEnemyNameplate(null);
		ClearHoverOutline();
		_movePulseActive = false;
		if (_moveRing != null) _moveRing.Visible = false;
		ApplyCursor(Input.CursorShape.Arrow);
		UpdateProcessState();
	}

	private void UpdateProcessState() => SetProcess(_movePulseActive || _outlineHelpers.Count > 0);

	private void ApplyCursor(Input.CursorShape shape)
	{
		if (_isHeadless || _currentCursor == shape) return;
		_currentCursor = shape;
		Input.SetDefaultCursorShape(shape);
	}

	private void EnsureMoveRing()
	{
		if (GroundOverlayShader == null) return;
		_ringMesh ??= BuildRingMesh();

		_moveMaterial = new ShaderMaterial { Shader = GroundOverlayShader };
		_moveRing = new MeshInstance3D
		{
			Name = "MovePulseRing",
			TopLevel = true,
			Visible = false,
			Mesh = _ringMesh,
			MaterialOverride = _moveMaterial,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
		};
		AddChild(_moveRing);
	}

	private static ArrayMesh BuildRingMesh()
	{
		var vertices = new Vector3[RingSegments * 6];
		var colors = new Color[RingSegments * 6];
		int idx = 0;
		for (int i = 0; i < RingSegments; i++)
		{
			float a0 = Mathf.Tau * i / RingSegments;
			float a1 = Mathf.Tau * (i + 1) / RingSegments;
			Vector3 in0 = new(Mathf.Sin(a0) * RingInnerRadius, 0f, -Mathf.Cos(a0) * RingInnerRadius);
			Vector3 out0 = new(Mathf.Sin(a0) * RingOuterRadius, 0f, -Mathf.Cos(a0) * RingOuterRadius);
			Vector3 in1 = new(Mathf.Sin(a1) * RingInnerRadius, 0f, -Mathf.Cos(a1) * RingInnerRadius);
			Vector3 out1 = new(Mathf.Sin(a1) * RingOuterRadius, 0f, -Mathf.Cos(a1) * RingOuterRadius);

			vertices[idx] = in0; colors[idx++] = Colors.White;
			vertices[idx] = out0; colors[idx++] = Colors.White;
			vertices[idx] = out1; colors[idx++] = Colors.White;

			vertices[idx] = in0; colors[idx++] = Colors.White;
			vertices[idx] = out1; colors[idx++] = Colors.White;
			vertices[idx] = in1; colors[idx++] = Colors.White;
		}

		var arrays = new Godot.Collections.Array();
		arrays.Resize((int)Mesh.ArrayType.Max);
		arrays[(int)Mesh.ArrayType.Vertex] = vertices;
		arrays[(int)Mesh.ArrayType.Color] = colors;

		var mesh = new ArrayMesh();
		mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
		return mesh;
	}
}