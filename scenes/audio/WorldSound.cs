using Godot;
using System;

/// <summary>
/// One positional voice, which the audio controller uses again and again.
/// </summary>
public partial class WorldSound : AudioStreamPlayer3D
{
	private Action<WorldSound> _finishedCallback;
	private float _loudest;

	public override void _Ready()
	{
		_loudest = MaxDb;
		Finished += OnFinished;
	}

	/// <summary>Configures and starts a world cue with values sampled by the audio controller.</summary>
	public void PlayCue(AudioStream stream, SoundCueProfile profile, Vector3 position, float pitch, float volume, Action<WorldSound> finishedCallback)
	{
		Stream = stream;
		// Close to the listener Godot raises a sound up to MaxDb whatever its volume, so a quieter one needs a lower limit too.
		float share = Mathf.LinearToDb(Mathf.Clamp(volume, 0.001f, 1f));
		VolumeDb = profile.GainDb + share;
		MaxDb = _loudest + share;
		PitchScale = pitch;
		PanningStrength = profile.PanningStrength;
		UnitSize = profile.UnitSize;
		MaxDistance = profile.MaxDistance;
		GlobalPosition = position;
		_finishedCallback = finishedCallback;
		Play();
	}

	/// <summary>Silences the voice for its next use; a pause holds it again.</summary>
	public void Reset()
	{
		Stop();
		Stream = null;
		_finishedCallback = null;
		ProcessMode = ProcessModeEnum.Inherit;
	}

	private void OnFinished()
	{
		_finishedCallback?.Invoke(this);
	}
}