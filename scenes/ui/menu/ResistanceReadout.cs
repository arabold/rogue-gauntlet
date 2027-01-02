using Godot;

/// <summary>
/// The hero's resistance to one element, from top to bottom: the element's icon in its color, the share the hero resists
/// and the element's name.
/// </summary>
public partial class ResistanceReadout : VBoxContainer
{
	[Export] public DamageElement Element { get; set; }
	[Export] public TextureRect Icon { get; set; }
	[Export] public Label ValueLabel { get; set; }
	[Export] public Label NameLabel { get; set; }

	private static readonly StringName ValueLook = "PageValueLabel", WeakLook = "PageLossLabel";

	public override void _Ready()
	{
		Icon.Texture = ElementBadges.Of(Element);
		Icon.SelfModulate = GamePalette.Element(Element);
		NameLabel.Text = Element.ToString();
	}

	public void Show(string share, bool weak)
	{
		ValueLabel.Text = share;
		ValueLabel.ThemeTypeVariation = weak ? WeakLook : ValueLook;
	}
}