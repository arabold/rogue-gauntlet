using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Reports an ended run (death or victory): its class and outcome, then its level, gold and time played,
/// what killed the hero and what the run recorded about itself (<see cref="RunSummary"/>). The gameplay scene opens it when a run ends, and the menu opens it for a slot that holds an ended run, so both show the same record.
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
	/// <summary>What killed the hero; hidden for a won run or an unknown cause.</summary>
	[Export] public Label CauseLabel { get; set; }
	/// <summary>What did most of the damage before, when that was something else.</summary>
	[Export] public Label ContributionLabel { get; set; }
	[Export] public Label LevelLabel { get; set; }
	[Export] public Label GoldLabel { get; set; }
	[Export] public Label TimeLabel { get; set; }
	/// <summary>Holds both columns of statistics; hidden for a record without any.</summary>
	[Export] public Control Statistics { get; set; }
	[Export] public Container CombatRows { get; set; }
	[Export] public Container JourneyRows { get; set; }
	[Export] public PackedScene RowScene { get; set; }
	[Export] public Button DismissButton { get; set; }
	/// <summary>The dismiss button's text, set per host: the game returns to the menu, the menu goes back to its slots.</summary>
	[Export] public string DismissText { get; set; } = "Main Menu";
	[Export(PropertyHint.Range, "0,3,0.05")] public float FadeInSeconds { get; set; } = 0.8f;
	[Export] public Color DeathDimColor { get; set; } = new(0.08f, 0f, 0f, 0.72f);
	[Export] public Color VictoryDimColor { get; set; } = new(0.05f, 0.04f, 0.01f, 0.72f);

	private static readonly StringName CancelAction = "ui_cancel";
	private static readonly StringName DangerTitle = "DangerTitleLabel", HeaderTitle = "HeaderLabel";
	private static readonly StringName DangerPanel = "DangerPanel", VictoryPanel = "FramePanel";
	/// <summary>Kept free around the frame, whose ornaments reach past its edge.</summary>
	private const float ScreenMargin = 28;
	private Tween _fade;

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;
		DismissButton.Text = DismissText;
		DismissButton.Pressed += EmitSignalDismissed;
		Resized += Fit;
		Frame.Resized += Fit;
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
		TimeLabel.Text = RunSummary.Clock(run.PlayTimeSeconds);
		ShowStatistics(run.Statistics);

		_fade?.Kill();
		Modulate = Colors.Transparent;
		Visible = true;
		_fade = CreateTween();
		_fade.TweenProperty(this, "modulate:a", 1f, FadeInSeconds);
		DismissButton.GrabFocus();
	}

	/// <summary>Shrinks the frame where its corner ornaments would leave the screen, as a full record's do on a phone.</summary>
	private void Fit()
	{
		Vector2 room = Size - Vector2.One * 2 * ScreenMargin;
		Frame.PivotOffset = Frame.Size / 2;
		Frame.Scale = Vector2.One * Mathf.Clamp(Mathf.Min(room.X / Frame.Size.X, room.Y / Frame.Size.Y), 0.5f, 1f);
	}

	public void Close()
	{
		_fade?.Kill();
		Visible = false;
	}

	private void ShowStatistics(RunStatistics statistics)
	{
		// A run that ended before a floor was played has nothing to tell.
		RunSummary summary = statistics?.Floors.Count > 0 ? RunSummary.Of(statistics) : new RunSummary();
		ShowText(CauseLabel, summary.Cause);
		ShowText(ContributionLabel, summary.Contribution);
		Statistics.Visible = summary.Combat.Count > 0;
		Fill(CombatRows, summary.Combat);
		Fill(JourneyRows, summary.Journey);
	}

	private static void ShowText(Label label, string text)
	{
		label.Text = text;
		label.Visible = text.Length > 0;
	}

	private void Fill(Container rows, IReadOnlyList<StatisticLine> lines)
	{
		// The menu opens the same screen for one ended run after another.
		foreach (var row in rows.GetChildren().OfType<StatisticRow>())
		{
			rows.RemoveChild(row);
			row.QueueFree();
		}
		foreach (var line in lines)
		{
			var row = RowScene.Instantiate<StatisticRow>();
			rows.AddChild(row);
			row.Show(line);
		}
	}
}
