using Godot;

/// <summary>Questions about a stream that Godot only answers per format.</summary>
public static class AudioStreamExtensions
{
	/// <summary>Whether the stream repeats by itself; a missing stream does not.</summary>
	public static bool Loops(this AudioStream stream) => stream switch
	{
		AudioStreamOggVorbis ogg => ogg.Loop,
		AudioStreamMP3 mp3 => mp3.Loop,
		AudioStreamWav wav => wav.LoopMode != AudioStreamWav.LoopModeEnum.Disabled,
		_ => false
	};
}
