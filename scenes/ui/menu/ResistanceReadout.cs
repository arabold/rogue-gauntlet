using Godot;

/// <summary>The hero's resistance to one element: the element's icon in its color, then the share of it the hero resists.</summary>
public partial class ResistanceReadout : HBoxContainer
{
	[Export] public DamageElement Element { get; set; }
	[Export] public TextureRect Icon { get; set; }
	[Export] public Label ValueLabel { get; set; }

	public override void _Ready() => Icon.SelfModulate = GamePalette.Element(Element);

	/// <summary>Shows the share <paramref name="stats"/> resists, "(+?)" after it while worn gear hides a number that adds to it.</summary>
	public void Display(PlayerStats stats, bool hidden = false)
	{
		float points = stats.Resistance(Element) * 100;
		ValueLabel.Text = $"{points:+0.##;-0.##;0}%{(hidden ? " (+?)" : "")}";
	}
}