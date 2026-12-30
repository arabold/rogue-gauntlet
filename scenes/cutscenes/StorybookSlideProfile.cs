using Godot;

public enum StorybookSlideMood
{
	AbyssalFall = 0,
	BuriedAges = 1,
	SurfaceAwakening = 2,
	DawnReturn = 3,
	PeacefulDaylight = 4,
	DyingDusk = 5,
	ReturningLight = 6,
	EndlessDark = 7,
}

/// <summary>
/// Authored visual presentation parameters for one illustrated storybook chronicle beat in <see cref="CutscenePlayer"/>.
/// </summary>
[Tool]
[GlobalClass]
public partial class StorybookSlideProfile : Resource
{
	[Export] public Texture2D Plate { get; set; }
	[Export] public StorybookSlideMood Mood { get; set; } = StorybookSlideMood.AbyssalFall;
	[Export] public string Heading { get; set; } = "";

	[ExportGroup("Motion")]
	[Export(PropertyHint.Range, "1.0,1.4,0.01")] public float StartZoom { get; set; } = 1.06f;
	[Export(PropertyHint.Range, "1.0,1.4,0.01")] public float EndZoom { get; set; } = 1.16f;
	[Export] public Vector2 StartPan { get; set; } = Vector2.Zero;
	[Export] public Vector2 EndPan { get; set; } = Vector2.Zero;

	[ExportGroup("Timing")]
	[Export(PropertyHint.Range, "0,3,0.05,suffix:s")] public float CrossfadeSeconds { get; set; } = 0.75f;
	[Export(PropertyHint.Range, "0,1.5,0.02,suffix:s")] public float DipToBlackSeconds { get; set; } = 0f;
	[Export(PropertyHint.Range, "0,3,0.05,suffix:s")] public float TextDelaySeconds { get; set; } = 0.35f;
}