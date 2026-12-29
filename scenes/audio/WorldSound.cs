using Godot;
using System;

/// <summary>
/// One positional voice, which the audio controller uses again and again.
/// </summary>
public partial class WorldSound : AudioStreamPlayer3D
{
	private Action<WorldSound> _finishedCallback;

	public override void _Ready()
	{
		Finished += OnFinished;
	}

	/// <summary>Configures and starts a world cue with values sampled by the audio controller.</summary>
	public void PlayCue(AudioStream stream, SoundCueProfile profile, Vector3 position, float pitch, Action<WorldSound> finishedCallback)
	{
		Stream = stream;
		VolumeDb = profile.GainDb;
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