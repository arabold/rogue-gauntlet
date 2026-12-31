using Godot;

/// <summary>
/// A full stop for a decision that cannot be undone: a short question, one line naming what is at stake, and two
/// buttons. It covers the screen, takes the focus and reports the answer; the asker acts on it.
/// </summary>
public partial class ConfirmDialog : Control
{
	[Signal] public delegate void ConfirmedEventHandler();
	[Signal] public delegate void CanceledEventHandler();

	[Export] public Label QuestionLabel { get; set; }
	[Export] public Label DetailLabel { get; set; }
	[Export] public Button ConfirmButton { get; set; }
	[Export] public Button CancelButton { get; set; }

	private static readonly StringName Cancel = "ui_cancel";
	/// <summary>The cancel key went down while the dialog was up. A release alone may belong to the press that opened it.</summary>
	private bool _canceling;

	public override void _Ready()
	{
		ConfirmButton.Pressed += () => Answer(SignalName.Confirmed);
		CancelButton.Pressed += () => Answer(SignalName.Canceled);
		Visible = false;
		KeepFocusBetween(ConfirmButton, CancelButton);
		KeepFocusBetween(CancelButton, ConfirmButton);
	}

	/// <summary>Every direction from <paramref name="button"/> stays in the dialog, never reaching what it covers.</summary>
	private static void KeepFocusBetween(Button button, Button other)
	{
		NodePath self = button.GetPathTo(button), next = button.GetPathTo(other);
		button.FocusNeighborTop = button.FocusNeighborBottom = self;
		button.FocusNeighborLeft = button.FocusNeighborRight = button.FocusNext = button.FocusPrevious = next;
	}

	/// <summary>Asks <paramref name="question"/> about <paramref name="detail"/>; the safe answer holds the focus.</summary>
	public void Ask(string question, string detail, string confirm, string cancel = "Cancel")
	{
		_canceling = false;
		QuestionLabel.Text = question;
		DetailLabel.Text = detail;
		DetailLabel.Visible = !string.IsNullOrEmpty(detail);
		ConfirmButton.Text = confirm;
		CancelButton.Text = cancel;
		Visible = true;
		CancelButton.GrabFocus();
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (!Visible) return;
		if (@event.IsActionPressed(Cancel)) _canceling = true;
		else if (!@event.IsActionReleased(Cancel)) return;
		else if (_canceling) Answer(SignalName.Canceled);
		GetViewport().SetInputAsHandled();
	}

	private void Answer(StringName signal)
	{
		Visible = false;
		EmitSignal(signal);
	}
}
