using Godot;

/// <summary>
/// A full-screen page of the title, over its stage: a veil, the page title and Back above a divider,
/// and the content the owning scene adds as children. Back and cancel both leave; a dialog over the page
/// answers cancel first.
/// </summary>
public partial class MenuPage : Control
{
	/// <summary>The player backed out of the page.</summary>
	[Signal] public delegate void LeftEventHandler();

	[Export] public Label TitleLabel { get; set; }
	[Export] public BackButton BackButton { get; set; }

	/// <summary>The heading above the page content.</summary>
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