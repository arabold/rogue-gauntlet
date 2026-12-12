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
			field = value;
			if (IsNodeReady()) { Update(); }
		}
	}

	[Export]
	public bool IsDisabled
	{
		get;
		set
		{
			field = value;
			if (IsNodeReady()) { Update(); }
		}
	}

	[Export] public Dictionary<string, Texture2D> KeyboardDict { get; set; } = [];
	[Export] public Dictionary<string, Texture2D> XboxDict { get; set; } = [];

	/// <summary>HUD slots draw a compact keycap. Other prompts keep their existing artwork.</summary>
	[Export] public bool ActionBadge { get; set; }
	private string _keyText;
	private Texture2D _padGlyph;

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
		if (!ActionBadge) return;
		if (_keyText == null)
		{
			if (_padGlyph == null) return;
			// The controller artwork uses cutouts for the letters.
			DrawCircle(Size / 2, Size.X * .415f, Colors.Black, true, -1, true);
			DrawTextureRect(_padGlyph, new Rect2(Vector2.Zero, Size), false);
			return;
		}

		DrawStyleBox(GetThemeStylebox("key", "ActionShortcut"), new Rect2(Vector2.Zero, Size));
		Font font = GetThemeFont("font", "CountLabel");
		int size = GetThemeFontSize("font_size", "CountLabel");
		float baseline = (Size.Y + font.GetAscent(size) - font.GetDescent(size)) / 2;
		DrawString(font, new Vector2(0, baseline), _keyText, HorizontalAlignment.Center, Size.X, size,
			GetThemeColor("font_color", "CountLabel"));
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

	public override void _Ready()
	{
		Update();
	}

	private void Update()
	{
		string key = ActionBinding;
		_keyText = null;
		_padGlyph = null;
		Texture = null;
		UpdateTint();
		QueueRedraw();
		if (string.IsNullOrEmpty(key)) return;
		if (UseGamepad && XboxDict.TryGetValue(key, out var button))
		{
			if (ActionBadge) _padGlyph = button;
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
				if (text.Length != 1) break;
				_keyText = text;
				return;
			}
		}
		if (KeyboardDict.TryGetValue(key, out var icon)) Texture = icon;
	}
}