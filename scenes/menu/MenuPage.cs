using Godot;

/// <summary>
/// A full-screen page of the title, over its stage: the veil, the header band with the page's title, the content the
/// owning scene adds as children, and Back. Back and cancel both leave; a dialog over the page answers cancel first.
/// </summary>
public partial class MenuPage : Control
{
	/// <summary>The player backed out of the page.</summary>
	[Signal] public delegate void LeftEventHandler();

	[Export] public Label TitleLabel { get; set; }
	[Export] public Button BackButton { get; set; }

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
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (!IsVisibleInTree() || !@event.IsActionReleased(Cancel)) return;
		GetViewport().SetInputAsHandled();
		EmitSignalLeft();
	}
}