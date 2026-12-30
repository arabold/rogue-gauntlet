using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Reports an ended run (death or victory): how it ended, then a summary with class, depth, level,
/// gold and time played, and behind a toggle button what the run recorded about itself (<see cref="RunSummary"/>), which
/// scrolls where the screen is too low for it. The gameplay scene opens it when a run ends, and the menu opens it for a
/// slot that holds an ended run, so both show the same record.
/// </summary>
public partial class DeathScreen : Control
{
	/// <summary>The player has read the record and pressed the dismiss button or cancel.</summary>
	[Signal] public delegate void DismissedEventHandler();

	[Export] public ColorRect Dim { get; set; }
	[Export] public PanelContainer Frame { get; set; }
	[Export] public Label TitleLabel { get; set; }
	/// <summary>Whose run it was and how deep they came: "Barbarian · Depth 3".</summary>
	[Export] public Label EpitaphLabel { get; set; }
	/// <summary>How the run ended, under the title: what killed the hero (hidden when unknown), or the deed that won it.</summary>
	[Export] public Label CauseLabel { get; set; }
	[Export] public Label LevelLabel { get; set; }
	[Export] public Label GoldLabel { get; set; }
	[Export] public Label TimeLabel { get; set; }
	[Export] public Control Summary { get; set; }
	/// <summary>Both columns of statistics, shown in place of the <see cref="Summary"/>.</summary>
	[Export] public ScrollContainer Statistics { get; set; }
	[Export] public Container CombatRows { get; set; }
	[Export] public Container JourneyRows { get; set; }
	[Export] public PackedScene RowScene { get; set; }
	/// <summary>Held down while the statistics show; hidden for a record without any.</summary>
	[Export] public Button StatisticsButton { get; set; }
	[Export] public Button DismissButton { get; set; }
	/// <summary>The dismiss button's text, set per host: the game returns to the menu, the menu goes back to its slots.</summary>
	[Export] public string DismissText { get; set; } = "Main Menu";
	/// <summary>The frame's size, the same on both pages; a lower screen makes it lower.</summary>
	[Export] public Vector2 FrameSize { get; set; } = new(1360, 800);
	[Export(PropertyHint.Range, "0,3,0.05")] public float FadeInSeconds { get; set; } = 0.8f;
	[Export] public Color DeathDimColor { get; set; } = new(0.08f, 0f, 0f, 0.72f);
	[Export] public Color VictoryDimColor { get; set; } = new(0.05f, 0.04f, 0.01f, 0.72f);

	private static readonly StringName CancelAction = "ui_cancel", UpAction = "ui_up", DownAction = "ui_down";
	private static readonly StringName DangerTitle = "DangerTitleLabel", HeaderTitle = "HeaderLabel";
	private static readonly StringName DangerPanel = "DangerPanel", VictoryPanel = "FramePanel";
	/// <summary>Kept free around the frame, whose ornaments reach past its edge.</summary>
	private const float ScreenMargin = 32;
	/// <summary>How far one press scrolls the statistics: about two lines.</summary>
	private const int ScrollStep = 88;
	private Tween _fade;

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;
		DismissButton.Text = DismissText;
		DismissButton.Pressed += EmitSignalDismissed;
		StatisticsButton.Toggled += ShowPage;
		Resized += Fit;
		Fit();
		Visible = false;
	}

	/// <summary>Up and down scroll the statistics; the buttons stand side by side, so left and right move between them.</summary>
	public override void _Input(InputEvent input)
	{
		if (!Visible) return;
		if (input.IsActionPressed(UpAction, allowEcho: true)) Statistics.ScrollVertical -= ScrollStep;
		else if (input.IsActionPressed(DownAction, allowEcho: true)) Statistics.ScrollVertical += ScrollStep;
		else return;
		GetViewport().SetInputAsHandled();
	}

	private void ShowPage(bool statistics)
	{
		Summary.Visible = !statistics;
		Statistics.Visible = statistics;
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
		TitleLabel.Text = won ? "Victory" : "You Died";
		TitleLabel.ThemeTypeVariation = won ? HeaderTitle : DangerTitle;
		Frame.ThemeTypeVariation = won ? VictoryPanel : DangerPanel;
		Dim.Color = won ? VictoryDimColor : DeathDimColor;
		EpitaphLabel.Text = className != null ? $"{className} · Depth {run.DungeonDepth}" : $"Depth {run.DungeonDepth}";
		LevelLabel.Text = run.XpLevel.ToString();
		GoldLabel.Text = run.Gold.ToString();
		TimeLabel.Text = RunSummary.Clock(run.Statistics?.TotalSeconds() ?? 0);
		// A run that ended before a floor was played has nothing to tell.
		RunSummary summary = run.Statistics?.Floors.Count > 0 ? RunSummary.Of(run.Statistics) : new RunSummary();
		CauseLabel.Text = won ? "World-Anchor Shattered" : summary.Cause;
		CauseLabel.Visible = CauseLabel.Text.Length > 0;
		StatisticsButton.Visible = summary.Combat.Count > 0;
		Fill(CombatRows, summary.Combat);
		Fill(JourneyRows, summary.Journey);
		StatisticsButton.ButtonPressed = false;
		Statistics.ScrollVertical = 0;

		_fade?.Kill();
		Modulate = Colors.Transparent;
		Visible = true;
		_fade = CreateTween();
		_fade.TweenProperty(this, "modulate:a", 1f, FadeInSeconds);
		DismissButton.GrabFocus();
	}

	/// <summary>Keeps the frame and its corner ornaments on the screen; the statistics scroll in what is left.</summary>
	private void Fit()
	{
		Frame.CustomMinimumSize = FrameSize.Min(Size - Vector2.One * 2 * ScreenMargin);
		// A frame that has been taller does not shrink by itself.
		Frame.SetAnchorsAndOffsetsPreset(LayoutPreset.Center);
	}

	public void Close()
	{
		_fade?.Kill();
		Visible = false;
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
