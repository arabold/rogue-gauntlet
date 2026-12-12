using Godot;

/// <summary>Read-only shortcut hint for the selected menu item.</summary>
public partial class MenuPromptView : HBoxContainer
{
	[Export] public KeyBinding FirstKey { get; set; }
	/// <summary>The dash and last key of a range of actions ("1–4").</summary>
	[Export] public Label Dash { get; set; }
	[Export] public KeyBinding LastKey { get; set; }
	[Export] public Label Label { get; set; }

	public void Display(MenuPrompt prompt, bool gamepad)
	{
		FirstKey.UseGamepad = LastKey.UseGamepad = gamepad;
		bool isRange = prompt.Actions.Length > 1;
		FirstKey.ActionBinding = prompt.Actions[0];
		Dash.Visible = isRange;
		LastKey.Visible = isRange;
		LastKey.ActionBinding = prompt.Actions[^1];
		Label.Text = prompt.Label;
	}
}