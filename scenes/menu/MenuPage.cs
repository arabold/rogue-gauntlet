using Godot;

/// <summary>
/// A full-screen page of the title, over its stage: the veil, the header band with the page's title and Back where the run
/// menu has it, and the content the owning scene adds as children. Back and cancel both leave; a dialog over the page
/// answers cancel first.
/// </summary>
public partial class MenuPage : Control
{
	/// <summary>The player backed out of the page.</summary>
	[Signal] public delegate void LeftEventHandler();

	[Export] public Label TitleLabel { get; set; }
	[Export] public ShortcutButton BackButton { get; set; }

	/// <summary>The page's title in the header band.</summary>
	[Export]
	public string Title
	{
		get;
		set
		{
			field = value;
			if (IsNodeReady()) TitleLabel.Text = value;
		}
	} = "";

	private static readonly StringName Cancel = "ui_cancel";

	public override void _Ready()
	{
		TitleLabel.Text = Title;
		BackButton.Pressed += EmitSignalLeft;
		VisibilityChanged += ShowBackKey;
	}

	/// <summary>
	/// Follows the input device, so Back shows the key that presses it. A hidden page follows it too, since nothing else on
	/// the title does: a page a controller opens shows the controller's button at once. Each page compares its own hint,
	/// so the other page tracking the same input first cannot hide the change from it.
	/// </summary>
	public override void _Input(InputEvent @event)
	{
		KeyBinding.TrackInput(@event);
		if (IsVisibleInTree() && BackButton.Hint.UseGamepad != KeyBinding.GamepadActive) ShowBackKey();
	}

	private void ShowBackKey() => BackButton.ShowShortcut(KeyBinding.BackAction);

	public override void _UnhandledInput(InputEvent @event)
	{
		if (!IsVisibleInTree() || !@event.IsActionReleased(Cancel)) return;
		GetViewport().SetInputAsHandled();
		EmitSignalLeft();
	}
}