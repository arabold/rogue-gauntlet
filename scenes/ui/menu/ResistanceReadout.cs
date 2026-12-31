using Godot;

/// <summary>
/// The hero's resistance to one element: the element's icon in its color, the share the hero resists and the element's
/// name. They stand on top of each other, or on a low screen beside the icon.
/// </summary>
public partial class ResistanceReadout : BoxContainer
{
	[Export] public DamageElement Element { get; set; }
	[Export] public Texture2D Picture { get; set; }
	[Export] public TextureRect Icon { get; set; }
	[Export] public Label ValueLabel { get; set; }
	[Export] public Label NameLabel { get; set; }

	private static readonly StringName ValueLook = "PageValueLabel", WeakLook = "PageLossLabel";

	public override void _Ready()
	{
		Icon.Texture = Picture;
		Icon.SelfModulate = GamePalette.Element(Element);
		NameLabel.Text = Element.ToString();
	}

	public void Show(string share, bool weak)
	{
		ValueLabel.Text = share;
		ValueLabel.ThemeTypeVariation = weak ? WeakLook : ValueLook;
	}

	/// <summary>Stacks the parts, or lays them side by side.</summary>
	public void Stack(bool stacked)
	{
		Vertical = stacked;
		ValueLabel.HorizontalAlignment = NameLabel.HorizontalAlignment = stacked ? HorizontalAlignment.Center : HorizontalAlignment.Left;
	}
}