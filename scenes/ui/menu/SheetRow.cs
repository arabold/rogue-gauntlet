using Godot;

/// <summary>A line of the Hero page: a name, dots, and what it comes to, with an icon and a bonus where it has them.</summary>
public partial class SheetRow : HBoxContainer
{
	[Export] public Texture2D Picture { get; set; }
	[Export] public string Title { get; set; } = "";
	/// <summary>Keeps a column for the bonus, so the values of rows with and without one line up.</summary>
	[Export] public bool HasBonus { get; set; }

	[ExportGroup("Parts")]
	[Export] public TextureRect Icon { get; set; }
	[Export] public Label Caption { get; set; }
	[Export] public Label Value { get; set; }
	[Export] public Label Bonus { get; set; }

	private static readonly StringName GainLook = "PageBonusLabel", LossLook = "PageNoteHarmLabel",
		ReachedLook = "PageStateValueLabel", AheadLook = "PageLabel";

	public override void _Ready()
	{
		Icon.Texture = Picture;
		Icon.Visible = Picture != null;
		if (Title.Length > 0) Caption.Text = Title;
		Bonus.Visible = HasBonus;
	}

	public void Show(string value, string bonus = "")
	{
		Value.Text = value;
		Bonus.Text = bonus;
		Bonus.ThemeTypeVariation = bonus.StartsWith('−') ? LossLook : GainLook;
	}

	/// <summary>A step of a path: lit once <paramref name="reached"/>, dim before.</summary>
	public void ShowStep(Texture2D marker, string title, string when, bool reached)
	{
		Icon.Texture = marker;
		Icon.Visible = true;
		Icon.SelfModulate = new Color(1, 1, 1, reached ? 1 : 0.3f);
		Caption.Text = title;
		Caption.ThemeTypeVariation = reached ? ReachedLook : AheadLook;
		Show(when);
		Value.ThemeTypeVariation = reached ? ReachedLook : AheadLook;
	}

	public void Show(StatisticLine line)
	{
		Caption.Text = line.Caption;
		Show(line.Value);
	}
}