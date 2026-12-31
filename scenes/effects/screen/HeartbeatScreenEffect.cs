using Godot;

/// <summary>
/// A screen effect that throbs like a heart, such as near death. It counts the beat itself and hands it to the shader's
/// <c>beat_phase</c>, because shader time cannot be read back: this way each beat's sound falls on the pulse on screen.
/// The beat holds while the game is paused.
/// </summary>
[GlobalClass]
public partial class HeartbeatScreenEffect : ScreenEffect
{
	private static readonly StringName PhaseParameter = "beat_phase";

	private double _phase;

	/// <summary>Beats per second.</summary>
	[Export(PropertyHint.Range, "0.1,4,0.05")] public float Rate { get; set; } = 1.1f;

	/// <summary>One whole beat, both knocks included. Optional.</summary>
	[Export] public SoundCueProfile BeatCue { get; set; }

	public override void _Process(double delta)
	{
		if (Intensity <= 0) return;
		_phase += delta * Rate;
		bool beats = _phase >= 1;
		_phase %= 1;
		EffectMaterial?.SetShaderParameter(PhaseParameter, _phase);
		// Heard at the listener itself, so it stays centered, and as strongly as it shows: the red both spreads and deepens
		// with intensity, so the pulse grows with its square. A stopping heart falls silent at once.
		if (beats && BeatCue != null && Motion >= 1 && GetViewport().GetAudioListener3D() is { } listener)
			BeatCue.EmitAt(this, listener.GlobalPosition, Intensity * Intensity);
	}
}
