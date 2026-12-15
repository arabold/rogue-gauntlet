using Godot;

/// <summary>A menu action with an inset hint. The button owns all input, including taps on the key.</summary>
public partial class ShortcutButton : Button
{
	[Export] public KeyBinding Hint { get; set; }

	public void ShowShortcut(StringName action)
	{
		Hint.ActionBinding = action;
		Hint.UseGamepad = KeyBinding.GamepadActive;
		Hint.Visible = KeyBinding.GamepadActive || !UiScale.TouchEnabled;
	}
}