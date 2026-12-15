using Godot;

/// <summary>The hero's resistance to one element: the element's icon in its color, then the share of it the hero resists.</summary>
public partial class ResistanceReadout : HBoxContainer
{
	[Export] public DamageElement Element { get; set; }
	[Export] public TextureRect Icon { get; set; }
	[Export] public Label ValueLabel { get; set; }

	public override void _Ready() => Icon.SelfModulate = GamePalette.Element(Element);

	public void Display(PlayerStats stats) => ValueLabel.Text = $"{Mathf.RoundToInt(stats.Resistance(Element) * 100)}%";
}