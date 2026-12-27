using System.Collections.Generic;
using Godot;

/// <summary>
/// "Hold to skip": fills a ring while the attack button or a finger is held during a <see cref="Cutscene"/>. It shows only while the
/// button is down, so a tap teaches how to skip, and a press from before the cutscene never counts, for heroes walk in
/// swinging. A finger counts anywhere on the screen, for the touch controls are gone with the HUD.
/// </summary>
[GlobalClass]
public partial class SkipPrompt : Control
{
	[Export] public RadialCooldown Ring { get; set; }
	[Export(PropertyHint.Range, "0.1,3,0.05,suffix:s")] public float HoldSeconds { get; set; } = 1f;

	private const float ShowSeconds = .1f, HideSeconds = .6f;
	private static readonly StringName SkipAction = "primary_action";
	private readonly HashSet<int> _fingers = [];
	private float _held;
	private bool _released;

	public override void _Ready() => Reset();

	/// <summary>Forgets every press so far.</summary>
	public void Reset()
	{
		_held = 0;
		_fingers.Clear();
		_released = false;
		Modulate = Colors.Transparent;
	}

	/// <summary>Collects the fingers put down since the last <see cref="Reset"/>.</summary>
	public override void _Input(InputEvent input)
	{
		if (input is not InputEventScreenTouch touch) return;
		if (touch.Pressed) _fingers.Add(touch.Index);
		else _fingers.Remove(touch.Index);
	}

	/// <summary>Follows the button for a frame; true once it has been held long enough. <paramref name="allowed"/> is off while there is nothing left to skip.</summary>
	public bool Advance(float delta, bool allowed)
	{
		bool pressed = Input.IsActionPressed(SkipAction);
		_released |= !pressed;
		bool holding = (pressed && _released || _fingers.Count > 0) && allowed;
		_held = holding ? _held + delta : 0;
		Modulate = Modulate with { A = Mathf.MoveToward(Modulate.A, holding ? 1 : 0, delta / (holding ? ShowSeconds : HideSeconds)) };
		Ring.UpdateTime(_held, HoldSeconds);
		if (_held < HoldSeconds) return false;
		// The button that skipped is still down and must not swing until it is pressed again.
		Input.ActionRelease(SkipAction);
		_fingers.Clear();
		return true;
	}
}