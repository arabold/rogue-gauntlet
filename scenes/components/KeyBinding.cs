using Godot;
using Godot.Collections;

[Tool]
[GlobalClass]
public partial class KeyBinding : TextureRect
{
	/// <summary>
	/// The action name associated with this key binding
	/// </summary>
	[Export]
	public string ActionBinding
	{
		get;
		set
		{
			if (field == value) return;
			field = value;
			if (IsNodeReady()) Update();
		}
	}

	[Export]
	public bool IsDisabled
	{
		get;
		set
		{
			if (field == value) return;
			field = value;
			UpdateTint();
		}
	}

	[Export] public Dictionary<string, Texture2D> KeyboardDict { get; set; } = [];
	[Export] public Dictionary<string, Texture2D> XboxDict { get; set; } = [];

	/// <summary>HUD slots draw a compact keycap. Other prompts keep their existing artwork.</summary>
	[Export] public bool ActionBadge { get; set; }
	/// <summary>Back the cutout letters on controller face buttons in the menu footer.</summary>
	[Export] public bool RoundGamepadBadge { get; set; }
	private const float NamedKeyPadding = 16;
	private string _keyText;
	private Texture2D _padGlyph;
	private Vector2 _padDirection;

	/// <summary>An arrow pointing up, in shares of the key's size from its middle.</summary>
	private static readonly Vector2[] Arrow = [new(0, -.27f), new(.27f, .03f), new(.1f, .03f), new(.1f, .25f), new(-.1f, .25f),
		new(-.1f, .03f), new(-.27f, .03f), new(0, -.27f)];

	public bool Recharging
	{
		get;
		set
		{
			if (field == value) return;
			field = value;
			UpdateTint();
		}
	}

	private void UpdateTint() => Modulate = IsDisabled || Recharging ? Colors.White.Darkened(0.45f) : Colors.White;

	public override void _Draw()
	{
		if (_padGlyph != null)
		{
			// The controller artwork uses cutouts for the letters.
			DrawCircle(Size / 2, Size.X * .415f, Colors.Black, true, -1, true);
			DrawTextureRect(_padGlyph, new Rect2(Vector2.Zero, Size), false);
			return;
		}

		if (_keyText == null && _padDirection == Vector2.Zero) return;
		DrawStyleBox(GetThemeStylebox("key", "ActionShortcut"), new Rect2(Vector2.Zero, Size));
		if (_padDirection != Vector2.Zero)
		{
			Vector2[] arrow = new Transform2D(Vector2.Up.AngleTo(_padDirection), Size / 2) * System.Array.ConvertAll(Arrow, point => point * Size.X);
			Color color = GetThemeColor("font_color", "CountLabel");
			DrawColoredPolygon(arrow[..^1], color);
			DrawPolyline(arrow, color, 1, true);
			return;
		}
		Font font = GetThemeFont("font", "CountLabel");
		int size = GetThemeFontSize("font_size", "CountLabel");
		float baseline = (Size.Y + font.GetAscent(size) - font.GetDescent(size)) / 2;
		DrawString(font, new Vector2(0, baseline), _keyText, HorizontalAlignment.Center, Size.X, size,
			GetThemeColor("font_color", "CountLabel"));
	}

	/// <summary>Retain the active input across floor changes and while gameplay is paused.</summary>
	public static bool GamepadActive { get; private set; }
	/// <summary>Whether the last press was a key's, which also a device with a touchscreen can have.</summary>
	public static bool KeyboardActive { get; private set; }
	/// <summary>Whether key and button hints show: always for a controller, and for keys unless the screen is for touch.</summary>
	public static bool HintsShown => GamepadActive || !UiScale.TouchEnabled;
	/// <summary>The input that backs out of a menu on the active device: the controller's cancel button, else Esc (pause).</summary>
	public static StringName BackAction => GamepadActive ? CancelAction : PauseAction;
	private static readonly StringName CancelAction = "ui_cancel", PauseAction = "pause";

	/// <summary>Ignore stick drift and releases when switching shortcut artwork.</summary>
	public static void TrackInput(InputEvent input)
	{
		(GamepadActive, KeyboardActive) = input switch
		{
			InputEventJoypadButton { Pressed: true } => (true, false),
			InputEventJoypadMotion motion when Mathf.Abs(motion.AxisValue) > 0.5f => (true, false),
			InputEventKey { Pressed: true } => (false, true),
			InputEventMouseButton { Pressed: true } or InputEventScreenTouch { Pressed: true } => (false, false),
			_ => (GamepadActive, KeyboardActive),
		};
	}

	/// <summary>Prefer the matching controller glyph where the action has one.</summary>
	public bool UseGamepad
	{
		get;
		set
		{
			if (field == value) return;
			field = value;
			if (IsNodeReady()) Update();
		}
	}

	/// <summary>Shows the active device's glyph, or nothing where hints are off.</summary>
	public void FollowDevice()
	{
		UseGamepad = GamepadActive;
		Visible = HintsShown;
	}

	public override void _Ready()
	{
		Update();
	}

	private void Update()
	{
		string key = ActionBinding;
		_keyText = null;
		_padGlyph = null;
		_padDirection = Vector2.Zero;
		Texture = null;
		UpdateTint();
		QueueRedraw();
		if (ActionBadge) CustomMinimumSize = new Vector2(CustomMinimumSize.Y, CustomMinimumSize.Y);
		if (string.IsNullOrEmpty(key)) return;
		// A drawn D-pad reads as a health cross on a slot, so its directions are arrows on the same key as the numbers.
		if (UseGamepad && ActionBadge && PadDirection(key) is { } direction)
		{
			_padDirection = direction;
			return;
		}
		if (UseGamepad && XboxDict.TryGetValue(key, out var button))
		{
			if (ActionBadge || RoundGamepadBadge) _padGlyph = button;
			else Texture = button;
			return;
		}
		if (ActionBadge && InputMap.HasAction(key))
		{
			foreach (var binding in InputMap.ActionGetEvents(key))
			{
				if (binding is not InputEventKey keyboard) continue;
				var code = keyboard.PhysicalKeycode == Key.None ? keyboard.Keycode : keyboard.PhysicalKeycode;
				string text = OS.GetKeycodeString(code);
				_keyText = text;
				// A named key, such as Space, is wider than a letter's.
				float height = CustomMinimumSize.Y;
				float width = GetThemeFont("font", "CountLabel")
					.GetStringSize(text, HorizontalAlignment.Left, -1, GetThemeFontSize("font_size", "CountLabel")).X + NamedKeyPadding;
				CustomMinimumSize = new Vector2(text.Length == 1 ? height : Mathf.Max(height, width), height);
				return;
			}
		}
		if (KeyboardDict.TryGetValue(key, out var icon)) Texture = icon;
	}

	/// <summary>The D-pad direction the action is bound to, if any.</summary>
	private static Vector2? PadDirection(string action)
	{
		if (!InputMap.HasAction(action)) return null;
		foreach (InputEvent binding in InputMap.ActionGetEvents(action))
		{
			Vector2? direction = (binding as InputEventJoypadButton)?.ButtonIndex switch
			{
				JoyButton.DpadUp => Vector2.Up,
				JoyButton.DpadRight => Vector2.Right,
				JoyButton.DpadDown => Vector2.Down,
				JoyButton.DpadLeft => Vector2.Left,
				_ => null,
			};
			if (direction != null) return direction;
		}
		return null;
	}
}