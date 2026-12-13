using Godot;

/// <summary>
/// Hides the OS mouse cursor while the player plays on keyboard or gamepad, and shows it again the moment the mouse
/// moves or clicks. The cursor hides <see cref="HideDelay"/> seconds after a key or gamepad input takes over from the
/// mouse, so a mouse player resting on a tooltip keeps theirs. Inert where there is no cursor to hide: headless runs and
/// touch screens, whose emulated mouse events are ignored too.
/// </summary>
public partial class MouseCursor : Node
{
	/// <summary>Seconds from the first key or gamepad input after the mouse was last used until the cursor hides.</summary>
	[Export(PropertyHint.Range, "0.5,10,0.5")] public float HideDelay { get; set; } = 3f;

	/// <summary>
	/// Whether the cursor is on screen. World hover feedback follows it, so nothing lights up under a hidden cursor as
	/// the camera scrolls the world beneath it.
	/// </summary>
	public static bool IsShown { get; private set; } = true;

	// Gamepad sticks rest slightly off center; only a deliberate push counts as play.
	private const float StickPush = .5f;

	private double _idle;
	private bool _otherInputSinceMouse;

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;
		SetProcess(false);
		if (DisplayServer.GetName() == "headless" || UiScale.TouchEnabled) SetProcessInput(false);
	}

	public override void _Input(InputEvent @event)
	{
		switch (@event)
		{
			case InputEventMouseMotion or InputEventMouseButton when @event.Device != InputEvent.DeviceIdEmulation:
				Show();
				break;
			case InputEventKey { Pressed: true, Echo: false }:
			case InputEventJoypadButton { Pressed: true }:
			case InputEventJoypadMotion motion when Mathf.Abs(motion.AxisValue) >= StickPush:
				if (!IsShown || _otherInputSinceMouse) break;
				_otherInputSinceMouse = true;
				SetProcess(true);
				break;
		}
	}

	public override void _Process(double delta)
	{
		_idle += delta;
		if (_idle >= HideDelay) Hide();
	}

	private void Show()
	{
		_idle = 0;
		_otherInputSinceMouse = false;
		SetProcess(false);
		if (IsShown) return;
		IsShown = true;
		if (Input.MouseMode == Input.MouseModeEnum.Hidden) Input.MouseMode = Input.MouseModeEnum.Visible;
	}

	private void Hide()
	{
		SetProcess(false);
		// Leave a captured or confined cursor to whoever set that mode.
		if (Input.MouseMode != Input.MouseModeEnum.Visible) return;
		IsShown = false;
		Input.MouseMode = Input.MouseModeEnum.Hidden;
	}
}