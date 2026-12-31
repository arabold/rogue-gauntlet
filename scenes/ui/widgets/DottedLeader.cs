using Godot;

/// <summary>The dots that lead the eye from a row's name to its value, as in a table of contents.</summary>
[Tool]
public partial class DottedLeader : Control
{
	[Export(PropertyHint.Range, "2,16,0.5,suffix:px")] public float Spacing { get; set { field = value; QueueRedraw(); } } = 6;
	[Export(PropertyHint.Range, "1,8,0.5,suffix:px")] public float DotSize { get; set { field = value; QueueRedraw(); } } = 2;
	/// <summary>How far below the middle the dots run: on the letters' baseline.</summary>
	[Export] public float Drop { get; set { field = value; QueueRedraw(); } } = 9;

	private static readonly StringName FontColor = "font_color", LabelLook = "PageLabel";

	public override void _Draw()
	{
		Color color = GetThemeColor(FontColor, LabelLook) with { A = 0.45f };
		float y = Size.Y / 2 + Drop;
		for (float x = Spacing; x < Size.X; x += Spacing) DrawRect(new Rect2(x, y, DotSize, DotSize), color);
	}
}