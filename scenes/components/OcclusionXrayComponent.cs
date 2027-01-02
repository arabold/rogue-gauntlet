using Godot;
using System.Collections.Generic;

/// <summary>
/// Which global debug toggle governs an <see cref="OcclusionXrayComponent"/>.
/// </summary>
public enum XrayCategory
{
	Monster,
	Loot,
}

/// <summary>
/// Draws see-through-wall silhouettes for an actor's meshes: for every <see cref="MeshInstance3D"/>
/// under <see cref="TargetRoot"/> it builds two drawn-on-top duplicates — a stencil "mask" and the
/// visible x-ray. The mask marks the pixels where the actor is actually visible; the x-ray then
/// draws only where the actor is hidden (stencil != 1). Because the gate is per-pixel rather than
/// per-fragment, the actor never x-rays through its own body, regardless of how deep or complex
/// it is (see the two <c>occlusion_xray*.gdshader</c> files). Every actor's mask shares the stencil, so no x-ray draws
/// over another visible monster, loot, or the hero (<see cref="XrayOccluderComponent"/>).
///
/// Silhouettes are shown only when the category's global toggle is on (<see cref="GameDebug"/>)
/// AND the actor stands on a discovered tile (<see cref="ExplorationVisibility"/>), matching how
/// the door indicator is gated to revealed areas, and while its <see cref="Subject"/> is not hidden from the hero.
/// </summary>
[GlobalClass]
public partial class OcclusionXrayComponent : Node
{
	private const string MaskMaterialPath = "res://scenes/effects/shaders/occlusion_xray_mask.tres";
	private const string XrayShaderPath = "res://scenes/effects/shaders/occlusion_xray.gdshader";
	// Transparent draw order: every mask (priority 0) must write its stencil before any x-ray reads it, and the x-ray
	// draws above the fog so walls still under fog do not hide it; the discovery gate keeps it off unexplored tiles.
	private const int XrayRenderPriority = FloorDiscovery.AboveFogRenderPriority;
	private const double PollInterval = 0.3;

	/// <summary>Root whose <see cref="MeshInstance3D"/> descendants get silhouettes.</summary>
	[Export] public NodePath TargetRoot { get; set; }
	/// <summary>Optional actor whose silhouette hides while it is hidden from the hero; its owner assigns it.</summary>
	public IHideable Subject { get; set; }
	/// <summary>Optional ground plane anchor. Buried actor parts stay hidden while emerging; unassigned disables this clip.</summary>
	[Export]
	public Node3D GroundAnchor
	{
		get;
		set { field = value; if (IsNodeReady()) Evaluate(); }
	}
	private static readonly StringName GroundHeightParameter = "xray_ground_height";
	private static readonly StringName SensedParameter = "xray_sensed";
	/// <summary>
	/// Silhouette tint (alpha is honored; the shader fades it further with distance): a hostile's by default, an item's
	/// loot color when its owner sets one. Theme-owned (<see cref="GamePalette"/>), so no scene saves a copy; a component
	/// with an <see cref="OcclusionMaterial"/> draws in that material's own color.
	/// </summary>
	public Color XrayColor
	{
		get => _xrayColor ?? GamePalette.XrayHostile;
		set => _xrayColor = value;
	}
	private Color? _xrayColor;
	/// <summary>Which debug toggle enables this component.</summary>
	[Export] public XrayCategory Category { get; set; } = XrayCategory.Monster;

	/// <summary>Allows the owning prop to suppress its silhouette after it has been used.</summary>
	[Export]
	public bool IsEnabled
	{
		get;
		set
		{
			field = value;
			if (IsNodeReady()) Evaluate();
		}
	} = true;

	/// <summary>Whether the silhouettes are on; they still draw only where the actor is occluded.</summary>
	public bool IsShown { get; private set; }

	/// <summary>Optional authored occlusion material. Unassigned uses the shared actor stencil pair.</summary>
	[Export] public ShaderMaterial OcclusionMaterial { get; set; }

	private static Shader _xrayShader;
	private static Shader XrayShader => _xrayShader ??= GD.Load<Shader>(XrayShaderPath);

	// Shared with actors that only mask, such as the hero (XrayOccluderComponent).
	private static ShaderMaterial _maskMaterial;
	private static ShaderMaterial MaskMaterial => _maskMaterial ??= GD.Load<ShaderMaterial>(MaskMaterialPath);

	private readonly List<MeshInstance3D> _silhouettes = new();
	/// <summary>Per silhouette: whether it is an x-ray (the rest are masks).</summary>
	private readonly List<bool> _isXray = new();
	/// <summary>The Mind Vision flag last pushed to the x-rays; the shader starts at 0.</summary>
	private bool _sensedApplied;
	private Node3D _targetRoot;
	private ExplorationVisibility _exploration;
	private HealthComponent _health;
	private double _pollAccumulator;
	private bool _revealed;

	public override void _Ready()
	{
		if (Engine.IsEditorHint())
		{
			return;
		}

		// Authored components become ready before their parent; wait until it can accept
		// sibling mesh helpers. Runtime-added components can initialize immediately.
		if (GetParent()?.IsNodeReady() != true)
		{
			Callable.From(Initialize).CallDeferred();
			return;
		}
		Initialize();
	}

	private void Initialize()
	{
		if (!IsInsideTree()) return;
		_targetRoot = TargetRoot != null && !TargetRoot.IsEmpty
			? GetNodeOrNull<Node3D>(TargetRoot)
			: GetParentOrNull<Node3D>();
		if (_targetRoot == null)
		{
			GD.PrintErr($"{Name}: OcclusionXrayComponent has no valid TargetRoot or 3D parent.");
			return;
		}

		_exploration = new ExplorationVisibility(this);
		_health = GetParent()?.GetNodeOrNull<HealthComponent>("HealthComponent");

		BuildSilhouettes(_targetRoot);

		if (_health != null)
		{
			this.SubscribeUntilExit(
				_health,
				h => h.Died += OnDied,
				h => h.Died -= OnDied);
		}

		this.SubscribeUntilExit(
			SignalBus.Instance,
			bus => bus.RoomEntered += OnRoomEntered,
			bus => bus.RoomEntered -= OnRoomEntered);
		this.SubscribeUntilExit(
			SignalBus.Instance,
			bus => bus.DoorOpened += OnDoorOpened,
			bus => bus.DoorOpened -= OnDoorOpened);
		this.SubscribeUntilExit(
			SignalBus.Instance,
			bus => bus.XraySettingsChanged += OnXraySettingsChanged,
			bus => bus.XraySettingsChanged -= OnXraySettingsChanged);

		if (Category == XrayCategory.Loot && _exploration.Discovery is { } discovery)
			this.SubscribeUntilExit(discovery, d => d.GroundForgotten += OnGroundForgotten, d => d.GroundForgotten -= OnGroundForgotten);
		if (Subject != null) this.SubscribeUntilExit(Subject, s => s.HiddenChanged += Evaluate, s => s.HiddenChanged -= Evaluate);
		Evaluate();
	}

	public override void _Process(double delta)
	{
		// Re-check "is on a discovered tile" on a low-frequency poll: actors move, and line-of-sight
		// discovery raises no event. Loot is static, so it stops once revealed;
		// its remaining inputs (toggle, opening, the hero forgetting the tile) are event-driven.
		if (_silhouettes.Count == 0)
		{
			return;
		}

		_pollAccumulator += delta;
		if (_pollAccumulator >= PollInterval)
		{
			_pollAccumulator = 0;
			Evaluate();
			if (_revealed && Category == XrayCategory.Loot) SetProcess(false);
		}
	}

	/// <summary>
	/// Creates an occlusion silhouette (or the default mask + x-ray pair) for each mesh under <paramref name="node"/>. Each
	/// duplicate is parented next to its source and inherits the source's local transform, skin,
	/// and skeleton binding, so skinned enemy meshes deform with their animation.
	/// </summary>
	private void BuildSilhouettes(Node node)
	{
		if (node is MeshInstance3D src && src.Mesh != null)
		{
			if (OcclusionMaterial != null)
			{
				AddDuplicate(src, OcclusionMaterial);
			}
			else
			{
				AddDuplicate(src, MaskMaterial);
				AddDuplicate(src, CreateXrayMaterial());
			}
		}

		foreach (Node child in node.GetChildren())
		{
			BuildSilhouettes(child);
		}
	}

	private void AddDuplicate(MeshInstance3D src, ShaderMaterial material)
	{
		MeshInstance3D duplicate = VisualHelper.CreateMeshDuplicate(src, material, "_Xray", attachAsSibling: true);
		duplicate.Visible = false;
		_silhouettes.Add(duplicate);
		_isXray.Add(material.Shader == XrayShader);
	}

	private ShaderMaterial CreateXrayMaterial()
	{
		var material = new ShaderMaterial
		{
			Shader = XrayShader,
			RenderPriority = XrayRenderPriority,
		};
		material.SetShaderParameter("xray_color", XrayColor);
		return material;
	}

	private bool GlobalFlagEnabled() => Category switch
	{
		XrayCategory.Loot => GameDebug.LootXrayEnabled,
		_ => GameDebug.MonsterXrayEnabled,
	};

	/// <summary>Recomputes and applies silhouette visibility from the toggle + reveal + alive state.</summary>
	private void Evaluate()
	{
		if (_silhouettes.Count == 0 || _targetRoot == null)
		{
			return;
		}

		bool explored = _exploration.IsRevealed(_targetRoot.GlobalPosition);
		// Sensed (Mind Vision) beyond the explored tiles: shown wherever it stands, fog or no wall in front of it.
		bool sensed = !explored && Category == XrayCategory.Monster && _exploration.SensesMonsters;
		_revealed = explored || sensed;
		bool alive = _health == null || !_health.IsDead;
		bool visible = IsEnabled && GlobalFlagEnabled() && _revealed && alive && Subject?.IsHiddenFromHero != true;
		IsShown = visible;

		bool pushSensed = sensed != _sensedApplied;
		_sensedApplied = sensed;
		for (int i = 0; i < _silhouettes.Count; i++)
		{
			MeshInstance3D silhouette = _silhouettes[i];
			bool xray = _isXray[i];
			// A sensed actor's masks would mark its fogged body as in plain view and gate its own silhouette away.
			silhouette.Visible = visible && (xray || !sensed || OcclusionMaterial != null);
			if (!xray) continue;
			silhouette.SetInstanceShaderParameter(GroundHeightParameter,
				IsInstanceValid(GroundAnchor) ? GroundAnchor.GlobalPosition.Y : -1e30f);
			if (pushSensed) silhouette.SetInstanceShaderParameter(SensedParameter, sensed ? 1f : 0f);
		}
	}

	private void OnRoomEntered(int roomId) => Evaluate();

	private void OnDoorOpened(Node3D door) => Evaluate();

	private void OnXraySettingsChanged() => Evaluate();

	private void OnGroundForgotten()
	{
		Evaluate();
		SetProcess(!_revealed);
	}

	private void OnDied()
	{
		SetProcess(false);
		Evaluate();
	}
}