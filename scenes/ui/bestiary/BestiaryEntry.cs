using Godot;

/// <summary>
/// One page of the bestiary: the monster it describes, its field notes and portrait, and how the preview stages it. Pages
/// live only in the <see cref="BestiaryRoster"/>, which loads while the bestiary is open, so play never holds a portrait.
/// </summary>
[Tool]
[GlobalClass]
public partial class BestiaryEntry : Resource
{
	/// <summary>Name, resistances (shown as matchups) and the journal's ID. Forms sharing a definition share a page.</summary>
	[Export] public MonsterDefinition Monster { get; set; }
	/// <summary>Habitat, behavior and a useful tell; the page derives the elements, so the prose leaves them out.</summary>
	[Export(PropertyHint.MultilineText)] public string Description { get; set; } = "";
	/// <summary>A tightly cropped, transparent still of the equipped, awake monster.</summary>
	[Export] public Texture2D Portrait { get; set; }
	/// <summary>The equipped, awake monster the preview animates, loaded only while its page is selected.</summary>
	[Export(PropertyHint.File, "*.tscn")] public string Scene { get; set; } = "";
	/// <summary>What the preview's camera sees of the idle's start, in meters from the monster's own floor point, up
	/// positive. Measured by <c>asset-studio/godot/render_bestiary_portraits.gd</c>, never by hand.</summary>
	[Export] public Rect2 Body { get; set; } = new(-0.5f, 0, 1, 2);
	/// <summary>The middle of the body's mass across <see cref="Body"/>, which a long weapon barely shifts. Measured too.</summary>
	[Export] public float Axis { get; set; }

	/// <summary>How much of <see cref="Body"/>'s width a round footprint reaches below the floor point from this camera.</summary>
	private const float FootprintDip = 0.12f;
	/// <summary>A low, sprawling monster counts as this share of its width instead of its height.</summary>
	private const float SprawlShare = 0.6f;
	/// <summary>The still's pixels.</summary>
	public static readonly Vector2I StillPixels = new(448, 360);
	/// <summary>The air around the still's body, and the size that fills it.</summary>
	private const float StillAir = 1.06f, FullSize = 4.5f, StillExponent = 0.4f;

	/// <summary>The point that stands on the ground: the monster's own floor point, or, for one that reaches far down through
	/// the floor, the end of what is seen of it.</summary>
	public Vector2 Foot => new(Axis, -Body.Position.Y > Body.Size.X / 2 ? Body.Position.Y + FootprintDip * Body.Size.X : 0);

	/// <summary>How big the monster is, in meters.</summary>
	public float Size => Mathf.Max(Body.End.Y - Foot.Y, SprawlShare * Body.Size.X);

	/// <summary>The still's center (X, Y) and height (Z), in the space of <see cref="Body"/>: the whole body, feet near the
	/// lower edge, and more air around smaller monsters.</summary>
	public Vector3 Still
	{
		get
		{
			float fill = Mathf.Min(1, Mathf.Pow(Size / FullSize, StillExponent));
			float height = StillAir * Mathf.Max(Body.Size.Y / fill, Body.Size.X * StillPixels.Y / StillPixels.X);
			return new(Body.GetCenter().X, Body.Position.Y + height / 2 - (StillAir - 1) / 2 * height, height);
		}
	}
}