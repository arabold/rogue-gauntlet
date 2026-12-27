using Godot;
using System;

/// <summary>
/// Reports an ended run (death or victory): its class and outcome, then its level, gold and time played. The gameplay
/// scene opens it when a run ends, and the menu opens it for a slot that holds an ended run, so both show the same record.
/// </summary>
public partial class DeathScreen : Control
{
	/// <summary>The player has read the record and pressed the dismiss button or cancel.</summary>
	[Signal] public delegate void DismissedEventHandler();

	[Export] public ColorRect Dim { get; set; }
	[Export] public PanelContainer Frame { get; set; }
	[Export] public Label TitleLabel { get; set; }
	/// <summary>Who fell and where: "Barbarian · Depth 3", or "Knight · World-Anchor Shattered".</summary>
	[Export] public Label EpitaphLabel { get; set; }
	[Export] public Label LevelLabel { get; set; }
	[Export] public Label GoldLabel { get; set; }
	[Export] public Label TimeLabel { get; set; }
	[Export] public Button DismissButton { get; set; }
	/// <summary>The dismiss button's text, set per host: the game returns to the menu, the menu goes back to its slots.</summary>
	[Export] public string DismissText { get; set; } = "Main Menu";
	[Export(PropertyHint.Range, "0,3,0.05")] public float FadeInSeconds { get; set; } = 0.8f;
	[Export] public Color DeathDimColor { get; set; } = new(0.08f, 0f, 0f, 0.72f);
	[Export] public Color VictoryDimColor { get; set; } = new(0.05f, 0.04f, 0.01f, 0.72f);

	private static readonly StringName CancelAction = "ui_cancel";
	private static readonly StringName DangerTitle = "DangerTitleLabel", HeaderTitle = "HeaderLabel";
	private static readonly StringName DangerPanel = "DangerPanel", VictoryPanel = "FramePanel";
	private Tween _fade;

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;
		DismissButton.Text = DismissText;
		DismissButton.Pressed += EmitSignalDismissed;
		Visible = false;
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (Visible && @event.IsActionReleased(CancelAction))
		{
			GetViewport().SetInputAsHandled();
			EmitSignalDismissed();
		}
	}

	/// <summary>
	/// Shows <paramref name="run"/>'s record, fading in over whatever is behind it. The host names the run's class, since
	/// it already knows it; without a <paramref name="className"/> the record names none.
	/// </summary>
	public void Open(SaveSlotMetadata run, string className)
	{
		bool won = run.Outcome == RunOutcome.Won;
		if (TitleLabel != null)
		{
			TitleLabel.Text = won ? "Victory" : "You Died";
			TitleLabel.ThemeTypeVariation = won ? HeaderTitle : DangerTitle;
		}
		if (Frame != null)
		{
			Frame.ThemeTypeVariation = won ? VictoryPanel : DangerPanel;
		}
		if (Dim != null)
		{
			Dim.Color = won ? VictoryDimColor : DeathDimColor;
		}

		EpitaphLabel.Text = won
			? (className != null ? $"{className} · World-Anchor Shattered" : "World-Anchor Shattered")
			: (className != null ? $"{className} · Depth {run.DungeonDepth}" : $"Depth {run.DungeonDepth}");
		LevelLabel.Text = run.XpLevel.ToString();
		GoldLabel.Text = run.Gold.ToString();
		TimeLabel.Text = FormatPlayTime(run.PlayTimeSeconds);

		_fade?.Kill();
		Modulate = Colors.Transparent;
		Visible = true;
		_fade = CreateTween();
		_fade.TweenProperty(this, "modulate:a", 1f, FadeInSeconds);
		DismissButton.GrabFocus();
	}

	public void Close()
	{
		_fade?.Kill();
		Visible = false;
	}

	/// <summary>Play time as the shortest clock that holds it: "4:07", or "1:04:07" from the first hour.</summary>
	public static string FormatPlayTime(double seconds)
	{
		TimeSpan time = TimeSpan.FromSeconds(seconds);
		return time.TotalHours >= 1 ? time.ToString(@"h\:mm\:ss") : time.ToString(@"m\:ss");
	}
}
