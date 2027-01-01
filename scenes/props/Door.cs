using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// A hinged door composed in its scene: optional <see cref="DoorLockComponent"/> and <see cref="SecretDoorComponent"/>
/// own access state and announce changes, while the door turns that state into its offer, prompt, marker and indicator.
/// The frame is ordinary solid collision; the leaf's collider closes the doorway while the door is shut. An open leaf, and
/// one mid-swing, lets actors walk through it, so a door standing open is never in the way.
/// </summary>
[Tool]
public partial class Door : Node3D
{
	[Export] public DoorLockComponent Lock { get; set; }
	[Export] public InteriorDoorComponent Interior { get; set; }
	[Export] public SecretDoorComponent Secret { get; set; }
	[Export] public InteractiveComponent Interactive { get; set; }
	[Export] public DoorKeyMarker KeyMarker { get; set; }
	[Export] public Node3D DoorVisual { get; set; }
	[Export] public SoundCueProfile OpenCue { get; set; }
	[Export] public SoundCueProfile CloseCue { get; set; }
	/// <summary>The lock giving way to a key or a lockpick, just before the door swings open.</summary>
	[Export] public SoundCueProfile UnlockCue { get; set; }
	/// <summary>The hinged leaf that swings open and carries the x-ray indicator.</summary>
	[Export] public MeshInstance3D Leaf { get; set; }
	/// <summary>The other half of a double door, hinged across from <see cref="Leaf"/>; it swings the opposite way.</summary>
	[Export] public MeshInstance3D SecondLeaf { get; set; }
	/// <summary>Its one leaf, or both of a double door.</summary>
	public IEnumerable<MeshInstance3D> Leaves => new[] { Leaf, SecondLeaf }.Where(leaf => leaf != null);
	/// <summary>What stands for the door when it is pointed at: its leaf, or all of a double door, as neither leaf does.</summary>
	public Node3D HighlightRoot => (SecondLeaf != null ? DoorVisual : Leaf ?? DoorVisual) ?? this;
	/// <summary>What visibly holds the door while it is sealed.</summary>
	[Export] public DoorSeal SealVisual { get; set; }
	/// <summary>How tall the door stands. One taller than the walls hides more ground, so its leaves come down with its
	/// frame when it hides the hero (<see cref="WallCutaway"/>).</summary>
	[Export(PropertyHint.Range, "3,10,0.5,suffix:m")] public float Height { get; set; } = WallHeight;
	[Export(PropertyHint.Range, "0.1,4,0.1,suffix:s")] public float SwingSeconds { get; set; } = .5f;
	/// <summary>The collider that closes the doorway, over both leaves of a double door, authored in its shut pose.</summary>
	[Export] public CollisionShape3D Collision { get; set; }
	public bool IsTallerThanWalls => Height > WallHeight;
	public string ConnectionId { get; set; } = "";
	public bool IsDiscovered => Secret?.IsDiscovered ?? true;
	/// <summary>A sealed door opens for nobody, whatever they carry; whoever sealed it lifts the seal. Never saved.</summary>
	public bool IsSealed => _sealLabel != null;
	/// <summary>Whether it keeps out a hero without its key, or one who has not found it.</summary>
	public bool IsBarred => IsSealed || Lock?.IsLocked == true || !IsDiscovered;
	// What the prompt says while sealed; null when not.
	private string _sealLabel;

	[Export]
	public bool IsOpen
	{
		get;
		set
		{
			field = value;
			if (!IsNodeReady()) return;
			if (!_isAnimating) { Update(); }
			RefreshLight();
		}
	} = false;

	/// <summary>How tall the walls and ordinary doors stand.</summary>
	public const float WallHeight = 4f;
	private const float OpenRotationDegrees = 90f;
	private const float InteractionRange = 2.5f;
	/// <summary>How fast a door that is being sealed slams.</summary>
	private const float SlamSeconds = .2f;

	private readonly List<MeshInstance3D> _xrays = [];
	private bool _indicatorAllowed;
	private bool _isAnimating;
	private Tween _activeTween;
	// The leaf collider's pose in door space with the leaf shut.
	private Transform3D? _closedLeafPose;

	public override void _Ready()
	{
		if (!HasRequiredParts)
		{
			GD.PushError($"{Name}: a door requires assigned Interactive, Leaf and Collision nodes.");
			return;
		}

		// Editor previews conceal generated secrets too, so access changes are observed in both modes. Both are the door's
		// own children, connected by method: SubscribeUntilExit's closures would not survive the editor's assembly reload.
		if (Lock != null) Lock.Changed += RefreshAccessPresentation;
		if (Secret != null) Secret.Changed += RefreshAccessPresentation;
		if (!Engine.IsEditorHint())
		{
			Interactive.OfferProvider = GetDoorOffer;
			Interactive.CommitHandler = OnCommitInteraction;
			CreateIndicator();

			this.SubscribeUntilExit(
				SignalBus.Instance,
				bus => bus.XraySettingsChanged += RefreshIndicator,
				bus => bus.XraySettingsChanged -= RefreshIndicator);
		}

		CaptureClosedLeaf();
		Update();
		RefreshAccessPresentation();
	}

	/// <summary>Records the leaf collider's current placement as its shut pose; call after changing the leaf's geometry.</summary>
	public void CaptureClosedLeaf()
	{
		if (HasRequiredParts) _closedLeafPose = DoorSpace(Collision);
	}

	/// <summary>The leaf collider's pose in door space, shut or swung open about the leaf's hinge.</summary>
	public Transform3D LeafPose(bool open)
	{
		if (_closedLeafPose == null) CaptureClosedLeaf();
		var shut = _closedLeafPose ?? Transform3D.Identity;
		if (!open) return shut;
		var hinge = DoorSpace(Leaf.GetParentNode3D()) * Leaf.Position;
		var swing = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(OpenRotationDegrees)), Vector3.Zero);
		return Transform3D.Identity.Translated(hinge) * swing * Transform3D.Identity.Translated(-hinge) * shut;
	}

	/// <summary>The leaf's collision outline, shut or open, mapped by <paramref name="doorToSpace"/> from door space.</summary>
	public SolidOutline LeafOutline(bool open, Transform3D doorToSpace) =>
		CollisionOutlines.FromShape(Collision.Shape, doorToSpace * LeafPose(open));

	/// <summary>The shut leaf's navigation footprint. A leaf without collision keeps an empty gate slot.</summary>
	internal Vector2[] NavigationFootprint(Transform3D doorToSpace) =>
		Collision?.Shape == null ? [] : LeafOutline(open: false, doorToSpace).Polygon;

	/// <summary>A descendant's transform relative to this door.</summary>
	private Transform3D DoorSpace(Node3D node)
	{
		var transform = Transform3D.Identity;
		for (Node current = node; current != null && current != this; current = current.GetParent())
			if (current is Node3D spatial) transform = spatial.Transform * transform;
		return transform;
	}

	private bool HasRequiredParts => Interactive != null && Leaf != null && Collision != null;

	public void RefreshAccessPresentation()
	{
		if (DoorVisual != null) DoorVisual.Visible = IsDiscovered;
		if (Interactive != null) Interactive.IsInteractive = IsDiscovered && !_isAnimating;
		if (KeyMarker != null)
		{
			var key = Lock?.Definition?.RequiredKey;
			KeyMarker.Visible = IsDiscovered && _indicatorAllowed && Lock?.IsLocked == true && key != null;
			if (key != null && !Engine.IsEditorHint()) KeyMarker.SetTint(key.MarkerColor);
		}
		RefreshIndicator();
		RefreshLight();
	}

	/// <summary>Lets the <see cref="WorldLighting.InteractiveLight"/> reach a door that waits to be opened: not one still
	/// hidden, which it would give away, nor one that is open or sealed.</summary>
	private void RefreshLight()
	{
		if (Engine.IsEditorHint()) return;
		foreach (var leaf in Leaves)
			VisualHelper.SetRenderLayer(leaf, VisualHelper.InteractiveLightRenderLayer, IsDiscovered && !IsOpen && !IsSealed);
	}

	/// <summary>The access state a save records; the inverse of <see cref="RestoreAccess"/>.</summary>
	public DoorAccessSaveData CaptureAccess() => new()
	{
		ConnectionId = ConnectionId, IsDiscovered = IsDiscovered, IsLocked = Lock?.IsLocked ?? false, IsOpen = IsOpen,
	};

	public void RestoreAccess(DoorAccessSaveData state)
	{
		state.Validate();
		_activeTween?.Kill();
		_isAnimating = false;
		Lock?.Restore(state.IsLocked);
		Secret?.Restore(state.IsDiscovered);
		IsOpen = state.IsOpen;
		Update(); RefreshAccessPresentation();
	}

	/// <summary>
	/// Builds an x-ray silhouette of the door. Its shader only draws where the door
	/// is occluded by scene geometry (a wall or the black fog cap) or its visible
	/// surface is still unexplored, and fades with distance, so a hidden door reads
	/// from any camera angle without showing when it is already in plain view. It draws above the fog, so walls still under fog
	/// do not hide it; <see cref="SetIndicatorVisible"/> keeps undiscovered doors dark.
	/// </summary>
	private void CreateIndicator()
	{
		var material = new ShaderMaterial
		{
			Shader = GD.Load<Shader>("res://scenes/props/door_xray.gdshader"),
			RenderPriority = FloorDiscovery.AboveFogRenderPriority,
		};

		foreach (var leaf in Leaves)
		{
			var xray = new MeshInstance3D
			{
				Mesh = leaf.Mesh,
				MaterialOverride = material,
				CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
				Visible = false, // Stays hidden until an adjacent tile is revealed.
			};
			VisualHelper.Mark(xray);
			leaf.AddChild(xray);
			_xrays.Add(xray);
		}
	}

	/// <summary>
	/// Allows the x-ray indicator to show (it still only renders when the door is
	/// closed). Driven by whether the area next to the door has been discovered.
	/// </summary>
	public void SetIndicatorVisible(bool allowed)
	{
		_indicatorAllowed = allowed;
		RefreshAccessPresentation();
	}

	/// <summary>
	/// Applies the current indicator visibility: shown only when the area is discovered,
	/// the door is closed, and the door x-ray toggle is enabled. The shader still decides
	/// when it actually renders (only where occluded).
	/// </summary>
	private void RefreshIndicator()
	{
		foreach (var xray in _xrays) xray.Visible = IsDiscovered && _indicatorAllowed && !IsOpen && GameDebug.DoorXrayEnabled;
	}

	private void Update()
	{
		if (!HasRequiredParts) return;
		Turn(IsOpen ? OpenRotationDegrees : 0);
		// The editor previews the leaf only; moving the collider there would save the open pose into the scene.
		if (!Engine.IsEditorHint()) PlaceCollider();
	}

	private void PlaceCollider()
	{
		Collision.Transform = DoorSpace(Collision.GetParentNode3D()).AffineInverse() * LeafPose(IsOpen);
		Collision.Disabled = IsOpen;
	}

	/// <summary>Slams the door and keeps it shut; <paramref name="label"/> tells whoever tries it why. It bars the doorway at
	/// once, not only when the leaf has swung shut, so nobody slips through behind it.</summary>
	public void Seal(string label)
	{
		_sealLabel = label;
		RefreshLight();
		SealVisual?.Appear();
		if (!IsOpen && !_isAnimating) return;
		CloseDoor(SlamSeconds);
		PlaceCollider();
	}

	public void Unseal()
	{
		if (IsSealed) SealVisual?.Break();
		_sealLabel = null;
		RefreshLight();
	}

	/// <summary>Swings an open door shut without anybody's hand on it.</summary>
	public void Shut()
	{
		if (IsOpen) CloseDoor(SwingSeconds);
	}

	/// <summary>Swings a shut door open without anybody's hand on it.</summary>
	public void Open()
	{
		if (!IsOpen) OpenDoor();
	}

	private void OpenDoor()
	{
		GD.Print("Opening door");
		_isAnimating = true;
		Collision.Disabled = true;
		IsOpen = true;
		RefreshAccessPresentation(); // Blocks interaction and hides the indicator while the leaf swings.
		SignalBus.EmitDoorOpened(this);
		OpenCue?.EmitFrom(this);
		Swing(OpenRotationDegrees, SwingSeconds);
	}

	private void CloseDoor(float seconds)
	{
		GD.Print("Closing door");
		_isAnimating = true;
		Collision.Disabled = true;
		IsOpen = false;
		RefreshAccessPresentation(); // The shader decides when the indicator actually appears.
		SignalBus.EmitDoorClosed(this);
		CloseCue?.EmitFrom(this);
		Swing(0, seconds);
	}

	private void Swing(float degrees, float seconds)
	{
		_activeTween?.Kill();
		_activeTween = CreateTween();
		_activeTween.TweenMethod(Callable.From<float>(Turn), Leaf.RotationDegrees.Y, degrees, seconds)
			.SetTrans(Tween.TransitionType.Sine)
			.SetEase(Tween.EaseType.Out);
		_activeTween.Finished += () =>
		{
			_isAnimating = false;
			Update();
			RefreshAccessPresentation();
		};
	}

	/// <summary>Turns the leaf by <paramref name="degrees"/> from shut, and a second one the other way.</summary>
	private void Turn(float degrees)
	{
		Leaf.RotationDegrees = new Vector3(0, degrees, 0);
		if (SecondLeaf != null) SecondLeaf.RotationDegrees = new Vector3(0, -degrees, 0);
	}

	/// <summary>Reached only while <see cref="Interactive"/> is interactive, i.e. discovered and not swinging.</summary>
	private InteractionOffer GetDoorOffer(ActorInteractionContext actor)
	{
		if (IsSealed) return Offer(DoorOperation.Locked, _sealLabel, 1, blocked: true);
		if (IsOpen) return Offer(DoorOperation.Close, "Close Door", 1);
		if (Lock?.IsLocked != true) return Offer(DoorOperation.Open, "Open Door", 0.5f);
		var method = Lock.SelectMethod(actor);
		return method == null
			? Offer(DoorOperation.Locked, Lock.MissingLabel, 1, blocked: true)
			: Offer(method.OperationId, method.Label, method.Duration, method.Permission);
	}

	private InteractionOffer Offer(string operation, string label, float duration,
		InteractionPermission permission = InteractionPermission.OpenDoors, bool blocked = false) =>
		new(Interactive, operation, label, duration, InteractionRange, permission, Interactive.StateRevision, blocked);

	/// <summary>The interaction layer has already checked the offer's permission and this target's interactivity.</summary>
	private InteractionCommitResult OnCommitInteraction(InteractionReservation reservation, ActorInteractionContext actor)
	{
		using var update = actor.Inventory?.DeferChanges();
		if (reservation.OperationId == DoorOperation.Close)
		{
			if (!IsOpen) return InteractionCommitResult.TargetInvalidated;
			CloseDoor(SwingSeconds);
			return InteractionCommitResult.Success;
		}
		if (IsOpen || IsSealed) return InteractionCommitResult.TargetInvalidated;
		if (Lock?.IsLocked == true)
		{
			if (!Lock.TryUnlock(actor, reservation.OperationId)) return InteractionCommitResult.PrerequisitesFailed;
			UnlockCue?.EmitFrom(this);
		}
		OpenDoor();
		return InteractionCommitResult.Success;
	}
}
