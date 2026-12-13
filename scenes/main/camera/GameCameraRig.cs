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

	public override void _Ready()
	{
		if (Profile == null || Camera == null || PhantomCamera == null)
		{
			GD.PushError($"{Name}: assign the camera profile, Camera and PhantomCamera.");
			SetProcess(false);
			return;
		}

		SetZoom(UiScale.TouchEnabled ? Profile.TouchSize : Profile.Size);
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

	public override void _Process(double delta)
	{
		if (!GodotObject.IsInstanceValid(_player))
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

	private bool CanGesture => IsInstanceValid(_player) && !_player.IsDead && LoadingScreen.Instance?.IsCovering != true;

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

		if (Profile == null || Camera == null || PhantomCamera == null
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
			_first = _second = -1;
			_isMouseRotating = false;
		}
	}

	private void CenterOnPlayer()
	{
		Basis basis = PhantomCamera.GlobalBasis.Orthonormalized();
		PhantomCamera.GlobalTransform = new Transform3D(basis, Profile.ViewPosition(_player.GlobalPosition, basis));
	}
}
