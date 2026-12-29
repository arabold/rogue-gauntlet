using Godot;

/// <summary>One line of the end screen's record: what is counted on the left, the number on the right.</summary>
public partial class StatisticRow : HBoxContainer
{
	[Export] public Label Caption { get; set; }
	[Export] public Label Value { get; set; }

	public void Show(StatisticLine line)
	{
		Caption.Text = line.Caption;
		Value.Text = line.Value;
	}
}
