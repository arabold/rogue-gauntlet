using Godot;

/// <summary>
/// One short jolt of the storybook picture, placed in time against a <see cref="CutsceneBeat"/>, so it can
/// strike before that beat's picture appears.
/// </summary>
[Tool]
[GlobalClass]
public partial class CutsceneShake : Resource
{
	/// <summary>Seconds from the moment the beat's picture appears; a negative time shakes the picture before it.</summary>
	[Export(PropertyHint.Range, "-5,20,0.05,suffix:s")] public float At { get; set; }
	/// <summary>How far the picture moves at first, as a share of its size. A heavy blow is about 0.01.</summary>
	[Export(PropertyHint.Range, "0,0.03,0.0005")] public float Strength { get; set; } = 0.01f;
	/// <summary>How long it takes to die away.</summary>
	[Export(PropertyHint.Range, "0.1,2,0.1,suffix:s")] public float Seconds { get; set; } = 1f;

	/// <summary>The picture's offset <paramref name="elapsed"/> seconds after the shake began; the same every time it plays.</summary>
	public Vector2 OffsetAt(float elapsed)
	{
		if (elapsed < 0f || elapsed >= Seconds) return Vector2.Zero;
		float left = 1f - elapsed / Seconds;
		return new Vector2(Mathf.Sin(elapsed * 71f) + 0.6f * Mathf.Sin(elapsed * 113f + 1f), Mathf.Sin(elapsed * 83f + 2f) + 0.6f * Mathf.Sin(elapsed * 127f))
			* (Strength * left / 1.6f);
	}
}
