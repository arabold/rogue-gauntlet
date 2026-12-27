using Godot;
using System.Linq;

/// <summary>
/// The game camera: a Phantom Camera follow rig that centres the hero at the <see cref="Profile"/>'s angle, turns with the
/// camera rotate actions and zooms the orthographic view with the zoom actions. It follows whichever hero spawns, so the
/// game and the combat arena show the hero the same way. Its camera feedback controller shakes it on resolved hits.
/// </summary>
[GlobalClass]
public partial class GameCameraRig : Node
{
	[Export] public GameCameraProfile Profile { get; set; }

	/// <summary>The orthographic camera the Phantom Camera host drives.</summary>
	[Export] public Camera3D Camera { get; set; }

	/// <summary>The Phantom Camera node (GDScript, so it is addressed as a plain node) the rig positions every frame.</summary>
	[Export] public Node3D PhantomCamera { get; set; }

	private static readonly StringName RotateLeft = "camera_rotate_left", RotateRight = "camera_rotate_right";
	private static readonly StringName ZoomIn = "camera_zoom_in", ZoomOut = "camera_zoom_out";

	private Player _player;
	private bool _isMouseRotating;
	private bool _overrideActive;
	private Tween _overrideTween;
	private float _overrideDistance;
	private float _preOverrideSize;
	/// <summary>The view to come back to once a staged shot ends; null while the rig simply follows the hero.</summary>
	private (Basis Basis, float Size)? _own;

	public bool HasOverride => _overrideActive;

	/// <summary>The rig behind the camera <paramref name="node"/> is seen through, or null in a scene without one.</summary>
	public static GameCameraRig Of(Node node) => node.GetViewport().GetCamera3D()?.GetParent() as GameCameraRig;

	public override void _Ready()
	{
		if (Profile == null || Camera == null || PhantomCamera == null)
		{
			GD.PushError($"{Name}: assign the camera profile, Camera and PhantomCamera.");
			SetProcess(false);
			return;
		}

		SetZoom(UiScale.TouchEnabled ? Profile.TouchSize : Profile.Size);
		_preOverrideSize = Camera.Size;
		Basis basis = Profile.ViewBasis;
		PhantomCamera.GlobalTransform = new Transform3D(basis, Profile.ViewPosition(Vector3.Zero, basis));
		Camera.GlobalTransform = PhantomCamera.GlobalTransform;
		this.SubscribeUntilExit(SignalBus.Instance,
			signalBus => signalBus.PlayerSpawned += Follow,
			signalBus => signalBus.PlayerSpawned -= Follow);
		if (GetTree().GetNodesInGroup("player").OfType<Player>().FirstOrDefault() is { } player)
		{
			Follow(player);
		}
	}

	/// <summary>Follows <paramref name="player"/>, snapping to it without the follow easing.</summary>
	public void Follow(Player player)
	{
		// Spawning can report the same player more than once; following it again only recentres.
		_player = player;
		CenterOnPlayer();
		PhantomCamera.ResetPhysicsInterpolation();
	}

	/// <summary>
	/// <summary>
	/// Smoothly frames an in-scene dramatic moment (such as shattering the World-Anchor), suspending manual orbit, zoom,
	/// and player follow until <see cref="ReleaseOverride"/> is called.
	/// </summary>
	public void TransitionToPose(Vector3 focus, float pitchDegrees, float size, float durationSeconds, float? yawDegrees = null)
	{
		if (Profile == null || Camera == null || PhantomCamera == null)
		{
			return;
		}

		if (!_overrideActive)
		{
			_preOverrideSize = Camera.Size;
		}

		Basis currentBasis = PhantomCamera.GlobalBasis.Orthonormalized();
		Vector3 forward = -currentBasis.Z;
		float startYaw = Mathf.Atan2(-forward.X, -forward.Z);
		float startPitch = Mathf.Asin(Mathf.Clamp(-forward.Y, -1f, 1f));
		float startDist = _overrideActive && _overrideDistance > 0f ? _overrideDistance : Profile.Distance;
		Vector3 startFocus = PhantomCamera.GlobalPosition - currentBasis.Z * startDist;
		float startSize = Camera.Size;

		float targetYaw = yawDegrees.HasValue ? Mathf.DegToRad(yawDegrees.Value) : startYaw;
		float targetPitch = Mathf.DegToRad(Mathf.Clamp(pitchDegrees, 10f, 89f));
		float targetSize = Mathf.Clamp(size, 4f, Profile.MaxSize);
		float targetDist = Mathf.Max(Profile.Distance, targetSize * 1.5f);

		_overrideActive = true;
		_overrideTween?.Kill();
		Camera.Projection = Camera3D.ProjectionType.Orthogonal;
		if (durationSeconds <= 0f)
		{
			ApplyOverridePose(focus, targetYaw, targetPitch, targetSize, targetDist);
			PhantomCamera.ResetPhysicsInterpolation();
			return;
		}

		_overrideTween = CreateTween().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
		_overrideTween.TweenMethod(Callable.From<float>(t =>
		{
			Vector3 f = startFocus.Lerp(focus, t);
			float yaw = Mathf.LerpAngle(startYaw, targetYaw, t);
			float pitch = Mathf.Lerp(startPitch, targetPitch, t);
			float sz = Mathf.Lerp(startSize, targetSize, t);
			float dist = Mathf.Lerp(startDist, targetDist, t);
			ApplyOverridePose(f, yaw, pitch, sz, dist);
		}), 0f, 1f, durationSeconds);
	}

	/// <summary>
	/// Switches to a sweeping perspective camera pose for cinematic climax beats until <see cref="ReleaseOverride"/>.
	/// </summary>
	public void TransitionToCinematicPerspective(
		Vector3 startPos,
		Vector3 endPos,
		Vector3 startLookAt,
		Vector3 endLookAt,
		float startFov,
		float endFov,
		float durationSeconds)
	{
		if (Profile == null || Camera == null || PhantomCamera == null)
		{
			return;
		}

		if (!_overrideActive)
		{
			_preOverrideSize = Camera.Size;
		}

		_overrideActive = true;
		_overrideTween?.Kill();
		Camera.Projection = Camera3D.ProjectionType.Perspective;

		if (durationSeconds <= 0f)
		{
			ApplyPerspectivePose(endPos, endLookAt, endFov);
			PhantomCamera.ResetPhysicsInterpolation();
			return;
		}

		ApplyPerspectivePose(startPos, startLookAt, startFov);
		PhantomCamera.ResetPhysicsInterpolation();

		_overrideTween = CreateTween().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
		_overrideTween.TweenMethod(Callable.From<float>(t =>
		{
			ApplyPerspectivePose(
				startPos.Lerp(endPos, t),
				startLookAt.Lerp(endLookAt, t),
				Mathf.Lerp(startFov, endFov, t));
		}), 0f, 1f, durationSeconds);
	}

	private void ApplyPerspectivePose(Vector3 pos, Vector3 lookAt, float fov)
	{
		Vector3 dir = lookAt - pos;
		if (dir.LengthSquared() < 0.0001f)
		{
			dir = Vector3.Forward;
		}

		Basis basis = Transform3D.Identity.LookingAt(dir.Normalized(), Vector3.Up).Basis;
		Camera.Fov = Mathf.Clamp(fov, 15f, 100f);
		PhantomCamera.GlobalTransform = new Transform3D(basis, pos);
	}

	/// <summary>Restores normal player follow, orthogonal projection, and manual camera controls.</summary>
	public void ReleaseOverride()
	{
		_overrideTween?.Kill();
		_overrideActive = false;
		_overrideDistance = 0f;
		if (Camera != null)
		{
			Camera.Projection = Camera3D.ProjectionType.Orthogonal;
			if (Profile != null)
			{
				Camera.Size = Mathf.Clamp(_preOverrideSize > 0f ? _preOverrideSize : Profile.Size, Profile.MinSize, Profile.MaxSize);
			}
		}
		if (GodotObject.IsInstanceValid(_player))
		{
			CenterOnPlayer();
			PhantomCamera.ResetPhysicsInterpolation();
		}
	}

	private void ApplyOverridePose(Vector3 focus, float yawRadians, float pitchRadians, float size, float distance)
	{
		_overrideDistance = distance;
		Basis basis = (new Basis(Vector3.Up, yawRadians) * new Basis(Vector3.Right, -pitchRadians)).Orthonormalized();
		Camera.Size = size;
		PhantomCamera.GlobalTransform = new Transform3D(basis, focus + basis.Z * distance);
	}

	/// <summary>
	/// Takes the view from the hero (<paramref name="weight"/> 0) to <paramref name="shot"/> (1), even while the game is
	/// paused, and turns no further than it must to see the subject's front. The player's own zoom and angle return with <see cref="EndShot"/>.
	/// </summary>
	public void Stage(in CameraShot shot, float weight)
	{
		if (!IsInstanceValid(_player)) return;
		if (_own == null)
		{
			_own = (PhantomCamera.GlobalBasis.Orthonormalized(), Camera.Size);
			ReleaseGestures();
			ProcessMode = ProcessModeEnum.Always;
		}
		var (basis, own) = _own.Value;
		// How far the view stands off the subject's front, beyond what still shows its face.
		float off = basis.Z.Horizontal().SignedAngleTo(shot.Front.Horizontal(), Vector3.Up);
		float turn = Mathf.Sign(off) * Mathf.Max(0, Mathf.Abs(off) - Mathf.DegToRad(shot.MaxAngle));
		basis = new Basis(Vector3.Up, turn * weight) * basis;
		Camera.Size = Mathf.Lerp(own, shot.Size, weight);
		PhantomCamera.GlobalTransform = new Transform3D(basis, Profile.ViewPosition(_player.GlobalPosition.Lerp(shot.Center, weight), basis));
	}

	/// <summary>Gives the view back to the player as they left it.</summary>
	public void EndShot()
	{
		if (_own is not { } own) return;
		_own = null;
		ProcessMode = ProcessModeEnum.Inherit;
		Camera.Size = own.Size;
		PhantomCamera.GlobalBasis = own.Basis;
		if (IsInstanceValid(_player)) CenterOnPlayer();
	}

	public override void _Process(double delta)
	{
		if (_overrideActive || _own != null || !GodotObject.IsInstanceValid(_player))
		{
			return;
		}

		float rotation = Input.GetAxis(RotateLeft, RotateRight);
		if (!Mathf.IsZeroApprox(rotation))
		{
			Orbit(Mathf.DegToRad(rotation * Profile.RotationDegreesPerSecond * (float)delta));
		}

		// Orthographic zoom changes the visible area; moving the camera would not change scale.
		float zoom = Input.GetAxis(ZoomIn, ZoomOut);
		if (!Mathf.IsZeroApprox(zoom))
		{
			SetZoom(Camera.Size + zoom * Profile.ZoomPerSecond * (float)delta);
		}

		CenterOnPlayer();
	}

	private void SetZoom(float size) => Camera.Size = Mathf.Clamp(size, Profile.MinSize, Profile.MaxSize);

	private void Orbit(float radians) =>
		PhantomCamera.GlobalBasis = (new Basis(Vector3.Up, radians) * PhantomCamera.GlobalBasis).Orthonormalized();

	/// <summary>Adjusts the orthographic zoom by <paramref name="steps"/> mouse-wheel notches, clamped to the profile range.</summary>
	public void ApplyZoomSteps(float steps)
	{
		if (Profile == null || Camera == null) return;
		SetZoom(Camera.Size + steps * Profile.MouseZoomStep);
	}

	private bool CanGesture => !_overrideActive && _own == null && IsInstanceValid(_player) && !_player.IsDead && LoadingScreen.Instance?.IsCovering != true;

	private int _first = -1, _second = -1;
	private Vector2 _firstPoint, _secondPoint, _startSpan;
	private bool _pinching, _twisting;

	/// <summary>Only accept presses left over after the HUD buttons and joystick claim their fingers.</summary>
	public override void _UnhandledInput(InputEvent input)
	{
		if (input is InputEventScreenTouch { Pressed: true, Canceled: false } touch)
		{
			if (!CanGesture) return;
			if (_first < 0)
			{
				_first = touch.Index;
				_firstPoint = touch.Position;
			}
			else if (_second < 0 && touch.Index != _first)
			{
				_second = touch.Index;
				_secondPoint = touch.Position;
				_startSpan = _secondPoint - _firstPoint;
				_pinching = _twisting = false;
			}
			return;
		}

		if (_overrideActive || Profile == null || Camera == null || PhantomCamera == null
			|| !GodotObject.IsInstanceValid(_player) || GetTree()?.Paused == true
			|| _player.InputComponent?.DeviceEnabled == false)
		{
			return;
		}

		if (input is InputEventMouseButton { Pressed: true } mb && mb.Device != -1)
		{
			if (mb.ButtonIndex == MouseButton.WheelUp)
			{
				ApplyZoomSteps(-1f);
				GetViewport()?.SetInputAsHandled();
			}
			else if (mb.ButtonIndex == MouseButton.WheelDown)
			{
				ApplyZoomSteps(1f);
				GetViewport()?.SetInputAsHandled();
			}
			else if ((mb.ButtonIndex == MouseButton.Left || mb.ButtonIndex == MouseButton.Middle) && mb.AltPressed)
			{
				_isMouseRotating = true;
				GetViewport()?.SetInputAsHandled();
			}
		}
		else if (input is InputEventMouseMotion motion && motion.Device != -1 && _isMouseRotating)
		{
			Orbit(Mathf.DegToRad(-motion.Relative.X * Profile.MouseRotateDegreesPerPixel));
			CenterOnPlayer();
			GetViewport()?.SetInputAsHandled();
		}
	}

	/// <summary>Follow the original pair even if a finger crosses UI. Rebase when fingers meet
	/// so crossing over cannot flip the camera or jump straight to a zoom limit.</summary>
	public override void _Input(InputEvent input)
	{
		if (_isMouseRotating
			&& (input is InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.Left or MouseButton.Middle }
				|| input is InputEventKey { Pressed: false, Keycode: Key.Alt }))
		{
			_isMouseRotating = false;
		}

		if (_first < 0) return;
		if (input is InputEventScreenTouch touch)
		{
			if (touch.Index == _first)
			{
				_first = _second;
				_firstPoint = _secondPoint;
				_second = -1;
			}
			else if (touch.Index == _second) _second = -1;
			return;
		}
		if (input is not InputEventScreenDrag drag || !CanGesture) return;
		Vector2 previous = _secondPoint - _firstPoint;
		if (drag.Index == _first) _firstPoint = drag.Position;
		else if (drag.Index == _second) _secondPoint = drag.Position;
		else return;
		if (_second >= 0) ApplyGesture(previous, _secondPoint - _firstPoint);
	}

	private void ApplyGesture(Vector2 previous, Vector2 span)
	{
		const float minimumSpan = 48f;
		float distance = span.Length();
		float previousDistance = previous.Length();
		if (distance < minimumSpan || previousDistance < minimumSpan)
		{
			_startSpan = span;
			_pinching = _twisting = false;
			return;
		}

		// Independent thresholds let a pinch become a twist without lifting either finger.
		const float pinchThreshold = 8f;
		if (_pinching) SetZoom(Camera.Size * previousDistance / distance);
		else
		{
			float start = _startSpan.Length();
			float change = distance - start;
			if (Mathf.Abs(change) > pinchThreshold)
			{
				_pinching = true;
				SetZoom(Camera.Size * (start + Mathf.Sign(change) * pinchThreshold) / distance);
			}
		}

		if (_twisting) Orbit(previous.AngleTo(span));
		else
		{
			float twist = _startSpan.AngleTo(span);
			float threshold = Mathf.DegToRad(Profile.TwistThresholdDegrees);
			if (Mathf.Abs(twist) > threshold)
			{
				_twisting = true;
				Orbit(twist - Mathf.Sign(twist) * threshold);
			}
		}
		CenterOnPlayer();
	}

	public override void _Notification(int what)
	{
		if ((long)what is NotificationPaused or NotificationApplicationPaused or NotificationWMWindowFocusOut or NotificationExitTree)
		{
			ReleaseGestures();
		}
	}

	private void ReleaseGestures()
	{
		_first = _second = -1;
		_isMouseRotating = false;
	}

	private void CenterOnPlayer()
	{
		Basis basis = PhantomCamera.GlobalBasis.Orthonormalized();
		PhantomCamera.GlobalTransform = new Transform3D(basis, Profile.ViewPosition(_player.GlobalPosition, basis));
	}
}
