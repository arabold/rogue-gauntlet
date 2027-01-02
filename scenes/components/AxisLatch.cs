using Godot;

/// <summary>
/// Makes one pull of a stick or trigger one press: an axis reports every step of its way, and each past the deadzone reads
/// as pressed. Once a pull has acted (<see cref="Hold"/>), the rest of it is swallowed until the axis is nearly back.
/// </summary>
public struct AxisLatch
{
	private const float Released = 0.3f;
	private JoyAxis? _held;

	/// <summary>Whether <paramref name="input"/> belongs to a pull that already acted.</summary>
	public bool Swallows(InputEvent input)
	{
		if (input is not InputEventJoypadMotion motion || motion.Axis != _held) return false;
		if (Mathf.Abs(motion.AxisValue) < Released) _held = null;
		return true;
	}

	/// <summary>Takes the pull <paramref name="input"/> is part of as acted on; keys and buttons need no latch.</summary>
	public void Hold(InputEvent input) => _held = (input as InputEventJoypadMotion)?.Axis;
}
