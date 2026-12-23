using Godot;

/// <summary>
/// The effective hero attribute followed by the net change from gear and buffs, as far as the player knows it: worn gear
/// with hidden numbers marks the change "(+?)" instead of giving its number away.
/// </summary>
public partial class AttributeReadout : HBoxContainer
{
	[Export] public string Caption { get; set { field = value; if (IsNodeReady()) { CaptionLabel.Text = value; } } } = "";
	[Export] public Label CaptionLabel { get; set; }
	[Export] public Label ValueLabel { get; set; }
	[Export] public Label BonusLabel { get; set; }

	public override void _Ready() => CaptionLabel.Text = Caption;

	public void Display(float own, float total, bool hidden = false)
	{
		int effective = PlayerStats.WholeAttribute(total);
		int bonus = effective - PlayerStats.WholeAttribute(own);
		ValueLabel.Text = effective.ToString();
		BonusLabel.ThemeTypeVariation = bonus < 0 && !hidden ? "PenaltyLabel" : "BonusLabel";
		BonusLabel.Text = hidden ? (bonus == 0 ? "(+?)" : bonus.ToString("(+0 +?);(−0 +?)")) : bonus.ToString("(+0);(−0)");
		BonusLabel.Visible = bonus != 0 || hidden;
	}
}