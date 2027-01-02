using Godot;

/// <summary>
/// A scrolling text area that moves on its own once its content is taller than itself, for players without a hand free to
/// scroll it: the arrows and the D-pad walk the page's niches. The wheel, the bar or a swipe takes over until the
/// next <see cref="ResetScroll"/>. While the player uses touch it waits for the swipe.
/// </summary>
[GlobalClass]
public partial class AutoScrollViewport : ScrollContainer
{
	[Export(PropertyHint.Range, "0,5,0.1,suffix:s")] public float EdgePauseSeconds { get; set; } = 1.2f;
	[Export(PropertyHint.Range, "5,200,1,suffix:px/s")] public float ScrollSpeed { get; set; } = 48f;

	private float _elapsed;
	/// <summary>Whether the player scrolled: the text stays where they put it.</summary>
	private bool _takenOver;

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;
		ScrollStarted += () => _takenOver = true;
		GuiInput += TakeOver;
		GetVScrollBar().GuiInput += TakeOver;
	}

	/// <summary>Back to the top, and moving on its own again.</summary>
	public void ResetScroll()
	{
		_elapsed = 0;
		_takenOver = false;
		ScrollVertical = 0;
	}

	public override void _Process(double delta)
	{
		if (_takenOver || !IsVisibleInTree() || UiScale.TouchEnabled && !KeyBinding.GamepadActive && !KeyBinding.KeyboardActive) return;
		float overflow = (float)(GetVScrollBar().MaxValue - GetVScrollBar().Page);
		if (overflow <= 1) return;
		_elapsed += (float)delta;
		// Down and back up, with a rest at both ends.
		float travel = overflow / Mathf.Max(1, ScrollSpeed), half = EdgePauseSeconds + travel, time = _elapsed % (half * 2);
		float progress = Mathf.Clamp((time % half - EdgePauseSeconds) / travel, 0, 1);
		ScrollVertical = Mathf.RoundToInt(overflow * (time < half ? progress : 1 - progress));
	}

	private void TakeOver(InputEvent input)
	{
		if (input is InputEventMouseButton { Pressed: true } or InputEventPanGesture) _takenOver = true;
	}
}