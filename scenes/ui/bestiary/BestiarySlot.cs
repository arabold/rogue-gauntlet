using Godot;

/// <summary>
/// One niche of the bestiary: the kit's slot around a portrait that shows the monster's still, its shape blurred in a
/// drifting fog while undiscovered, or the live preview, which starts on the still's own frame, with a glow while selected and a star while
/// unread.
/// </summary>
public partial class BestiarySlot : PanelContainer
{
	/// <summary>Takes focus and presses; the niche itself only frames.</summary>
	[Export] public Button Button { get; set; }
	[Export] public TextureRect Portrait { get; set; }
	[Export] public Control Glow { get; set; }
	[Export] public Control Star { get; set; }
	[Export] public ShaderMaterial Known { get; set; }
	/// <summary>The unknown look; each niche has its own copy, seeded by its place, so neighbouring fogs differ.</summary>
	[Export] public ShaderMaterial Silhouette { get; set; }

	private static readonly StringName Seed = "seed";

	public bool Highlighted { get => Glow.Visible; set => Glow.Visible = value; }
	public bool Unread { get => Star.Visible; set => Star.Visible = value; }

	public override void _Ready() => Silhouette.SetShaderParameter(Seed, GetIndex());

	/// <summary>The still portrait, or its fogged shape while the monster is undiscovered; null releases the texture.</summary>
	public void ShowStill(Texture2D portrait, bool known)
	{
		Portrait.Texture = portrait;
		Portrait.Material = known ? Known : Silhouette;
	}

	/// <summary>The preview's viewport in place of the still.</summary>
	public void ShowLive(Texture2D viewport)
	{
		Portrait.Texture = viewport;
		Portrait.Material = Known;
	}
}