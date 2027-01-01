using Godot;
using System;

public enum SoundCueCategory
{
	World,
	Ui,
	/// <summary>The soundtrack of a whole story: unpositioned, one at a time, following the story's own clock.</summary>
	Story
}

/// <summary>
/// Immutable authored playback settings for one semantic sound cue.
/// </summary>
[Tool, GlobalClass]
public partial class SoundCueProfile : Resource
{
	[Export] public AudioStream[] Variants { get; set; } = [];
	/// <summary>How often the cue is heard at all, for a flourish that would wear out if it came every time.</summary>
	[Export(PropertyHint.Range, "0,1,0.05")] public float Chance { get; set; } = 1f;
	[Export] public SoundCueCategory Category { get; set; } = SoundCueCategory.World;
	[Export(PropertyHint.Range, "-48,12,0.5")] public float GainDb { get; set; } = -6f;
	/// <summary>The most a world cue reaches close up. A low one with a large <see cref="UnitSize"/> carries across a room without booming beside the hero.</summary>
	[Export(PropertyHint.Range, "-24,6,0.5,suffix:dB")] public float LoudestDb { get; set; } = 3f;
	[Export(PropertyHint.Range, "0.5,1.5,0.01")] public float PitchMinimum { get; set; } = 0.96f;
	[Export(PropertyHint.Range, "0.5,1.5,0.01")] public float PitchMaximum { get; set; } = 1.04f;
	[Export(PropertyHint.Range, "0,1,0.05")] public float PanningStrength { get; set; } = 0.5f;
	[Export(PropertyHint.Range, "0.1,20,0.1")] public float UnitSize { get; set; } = 3f;
	[Export(PropertyHint.Range, "1,100,1")] public float MaxDistance { get; set; } = 24f;
	[Export(PropertyHint.Range, "0,10,1")] public int Priority { get; set; }
	[Export(PropertyHint.Range, "1,16,1")] public int MaxVoicesPerSource { get; set; } = 2;
	[Export(PropertyHint.Range, "1,32,1")] public int MaxVoicesGlobal { get; set; } = 6;
	[Export(PropertyHint.Range, "0,1,0.01")] public float MinIntervalSeconds { get; set; } = 0.06f;
	/// <summary>The same wait across every source together, so a pack patters instead of rattling; 0 leaves sources independent.</summary>
	[Export(PropertyHint.Range, "0,1,0.01,suffix:s")] public float MinIntervalGlobalSeconds { get; set; }
	/// <summary>How much quieter this cue starts for each of its voices still sounding, so the first leads and the rest recede.</summary>
	[Export(PropertyHint.Range, "0,12,0.5,suffix:dB")] public float CrowdDropDb { get; set; }

	/// <summary>
	/// Asks for this cue at <paramref name="position"/>, or centered when its category is not <see cref="SoundCueCategory.World"/>.
	/// <paramref name="volume"/> plays a world cue at a share of its loudness, for one that grows with what it shows.
	/// </summary>
	public void EmitAt(Node source, Vector3 position, float volume = 1f)
	{
		if (Category == SoundCueCategory.Ui) SignalBus.EmitUiSoundEmitted(this, source);
		else if (Category == SoundCueCategory.Story) SignalBus.EmitStorySoundEmitted(this, source);
		else SignalBus.EmitWorldSoundEmitted(this, source, position, volume);
	}

	/// <summary>Asks for this cue where <paramref name="source"/> stands; a source that is gone or outside the tree stays silent.</summary>
	public void EmitFrom(Node source)
	{
		if (IsInstanceValid(source) && source.IsInsideTree()) EmitAt(source, (source as Node3D)?.GlobalPosition ?? Vector3.Zero);
	}

	/// <summary>Checks the authored values before the controller admits playback.</summary>
	public bool Validate(out string error)
	{
		if (Variants == null || Variants.Length == 0)
		{
			error = "At least one audio stream variant is required.";
			return false;
		}

		foreach (AudioStream stream in Variants)
		{
			if (stream == null)
			{
				error = "Audio stream variants cannot contain null entries.";
				return false;
			}

			if (stream.Loops())
			{
				error = "One-shot cue variants cannot loop.";
				return false;
			}
		}

		if (!Enum.IsDefined(Category)
			|| !float.IsFinite(GainDb)
			|| !float.IsFinite(LoudestDb)
			|| !float.IsFinite(PitchMinimum)
			|| !float.IsFinite(PitchMaximum)
			|| PitchMinimum <= 0f
			|| PitchMaximum < PitchMinimum
			|| !float.IsFinite(PanningStrength)
			|| PanningStrength < 0f
			|| PanningStrength > 1f
			|| !float.IsFinite(UnitSize)
			|| UnitSize <= 0f
			|| !float.IsFinite(MaxDistance)
			|| MaxDistance <= 0f
			|| Priority < 0
			|| MaxVoicesPerSource <= 0
			|| MaxVoicesGlobal <= 0
			|| !float.IsFinite(MinIntervalSeconds)
			|| MinIntervalSeconds < 0f
			|| !float.IsFinite(MinIntervalGlobalSeconds)
			|| MinIntervalGlobalSeconds < 0f
			|| !float.IsFinite(CrowdDropDb)
			|| CrowdDropDb < 0f)
		{
			error = "Cue gain, pitch, panning, distance, priority, voice limits, intervals or crowd drop are invalid.";
			return false;
		}

		error = null;
		return true;
	}
}