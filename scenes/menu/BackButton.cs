using Godot;

/// <summary>
/// Back on a page of the title, showing the key that presses it on the active device. A hidden one follows the device
/// too, since nothing else on the title does: a page a controller opens shows the controller's button at once.
/// </summary>
public partial class BackButton : ShortcutButton
{
	public override void _Ready()
	{
		ShowKey();
		VisibilityChanged += ShowKey;
	}

	/// <summary>Compares its own hint, so another page tracking the same input first cannot hide the change from it.</summary>
	public override void _Input(InputEvent @event)
	{
		KeyBinding.TrackInput(@event);
		if (Hint.UseGamepad != KeyBinding.GamepadActive) ShowKey();
	}

	private void ShowKey() => ShowShortcut(KeyBinding.BackAction);
}