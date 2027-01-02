using Godot;

/// <summary>Health or mana in the menus: "493 / 672" over its bar.</summary>
public partial class VitalReadout : VBoxContainer
{
	[Export] public Label ValueLabel { get; set; }
	[Export] public ProgressBar Bar { get; set; }

	public void Show(float current, float maximum)
	{
		ValueLabel.Text = $"{Mathf.CeilToInt(current)} / {Mathf.RoundToInt(maximum)}";
		Bar.MaxValue = Mathf.Max(1, maximum);
		Bar.Value = current;
	}

	/// <summary>A full bar with its one number, for a hero yet to set out.</summary>
	public void ShowFull(float maximum)
	{
		Show(maximum, maximum);
		ValueLabel.Text = $"{Mathf.RoundToInt(maximum)}";
	}
}