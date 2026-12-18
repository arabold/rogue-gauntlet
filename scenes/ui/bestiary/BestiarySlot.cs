using Godot;

/// <summary>
/// One niche of the bestiary: the kit's slot around a portrait that shows the monster's still, its silhouette while
/// undiscovered, or the live preview, with a glow while selected and a star while unread.
/// </summary>
public partial class BestiarySlot : PanelContainer
{
	/// <summary>Takes focus and presses; the niche itself only frames.</summary>
	[Export] public Button Button { get; set; }
	[Export] public TextureRect Portrait { get; set; }
	[Export] public Control Glow { get; set; }
	[Export] public Control Star { get; set; }
	[Export] public ShaderMaterial Still { get; set; }
	[Export] public ShaderMaterial Silhouette { get; set; }
	[Export] public ShaderMaterial Live { get; set; }

	public bool Highlighted { get => Glow.Visible; set => Glow.Visible = value; }
	public bool Unread { get => Star.Visible; set => Star.Visible = value; }

	/// <summary>The still portrait, or its silhouette while the monster is undiscovered; null releases the texture.</summary>
	public void ShowStill(Texture2D portrait, bool known)
	{
		Portrait.Texture = portrait;
		Portrait.Material = known ? Still : Silhouette;
	}

	/// <summary>The preview's viewport in place of the still.</summary>
	public void ShowLive(Texture2D viewport)
	{
		Portrait.Texture = viewport;
		Portrait.Material = Live;
	}
}