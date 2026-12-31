using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

/// <summary>
/// Shows everything the run has recorded about itself, the floor in play beside the whole run, or copies it as JSON. It
/// also starts and stops a <see cref="PlaytestRecorder"/>, which logs a whole run across floors for the balance model's
/// <c>simulate.py playtest</c> report; launching the game with <c>-- --playtest-log[=PATH]</c> starts one too. None of
/// this counts as changing the run. Needs a generated <see cref="Level"/>; harnesses record nothing.
/// </summary>
[GlobalClass]
public partial class StatisticsTool : DebugTool
{
	private static readonly Vector2I PageSize = new(1100, 860);

	private static bool _commandLineHandled;
	private AcceptDialog _page;
	private GridContainer _table;
	private int _copyPathId;

	public override bool IsAvailable => Menu?.Level != null;

	/// <summary>Whether a playtest is being recorded.</summary>
	public bool Recording
	{
		get => PlaytestRecorder.Current != null;
		set
		{
			if (value == Recording) return;
			if (value) PlaytestRecorder.Start(GetTree(), Menu.Level);
			else PlaytestRecorder.Stop();
		}
	}

	public override void _Ready()
	{
		// Once per launch, so a playtest stopped from the menu stays stopped on the next floor.
		if (_commandLineHandled || !OS.IsDebugBuild()) return;
		_commandLineHandled = true;
		// The menu hands its tools their world in its own _Ready, after theirs, so start once it has.
		Callable.From(StartFromCommandLine).CallDeferred();
	}

	private void StartFromCommandLine()
	{
		foreach (string arg in OS.GetCmdlineUserArgs())
		{
			if (arg == "--playtest-log" || arg.StartsWith("--playtest-log="))
				PlaytestRecorder.Start(GetTree(), Menu?.Level, arg.Contains('=') ? arg.Split('=', 2)[1] : "");
		}
	}

	protected override void BuildMenu(PopupMenu menu)
	{
		AddAction(menu, "Show statistics", ShowPage);
		AddAction(menu, "Copy as JSON", () => DisplayServer.ClipboardSet(JsonSerializer.Serialize(Menu.Level.Run.CaptureStatistics())));
		AddToggle(menu, "Record playtest", () => Recording, value => Recording = value);
		_copyPathId = AddAction(menu, "Copy playtest log path", () => DisplayServer.ClipboardSet(PlaytestRecorder.Current?.OutputPath ?? ""));
	}

	protected override void OnRefresh() => SetDisabled(Popup, _copyPathId, !Recording);

	/// <summary>Opens the page on the statistics as they are now.</summary>
	public void ShowPage()
	{
		if (_page == null) BuildPage();
		foreach (Node cell in _table.GetChildren()) cell.QueueFree();
		foreach (var (name, floor, run) in Rows())
		{
			AddCell(name, HorizontalAlignment.Left);
			AddCell(floor, HorizontalAlignment.Right);
			AddCell(run, HorizontalAlignment.Right);
		}
		_page.PopupCentered(PageSize);
	}

	/// <summary>Each statistic's name with its value on the floor in play and over the run, brought up to date first.</summary>
	public IReadOnlyList<(string Name, string Floor, string Run)> Rows() => ResourceCacheGuard.LoadProtected(() =>
	{
		RunStatistics statistics = Menu.Level.Run.CaptureStatistics();
		FloorStatistics floor = statistics.Floor(Menu.Level.Depth), run = statistics.Total();
		var rows = new List<(string, string, string)> { ("", $"Depth {Menu.Level.Depth}", "Run") };
		void Row(string name, Func<FloorStatistics, string> value) => rows.Add((name, value(floor), value(run)));
		void Table<T>(string title, Func<FloorStatistics, Dictionary<string, T>> tallies, Func<string, T, string> name, Func<T, string> value)
			where T : class
		{
			if (tallies(run).Count == 0) return;
			rows.Add((title, "", ""));
			foreach (var (id, tally) in tallies(run))
				rows.Add(($"    {name(id, tally)}", tallies(floor).GetValueOrDefault(id) is { } here ? value(here) : "–", value(tally)));
		}

		if (statistics.DebugChanged) rows.Add(("Changed by a debug tool", "", "yes"));
		Row("Time · in combat · held", s => $"{RunSummary.Clock(s.Seconds)} · {RunSummary.Clock(s.SecondsInCombat)} · {s.SecondsHeld:0.0} s");
		Row("Distance", s => $"{s.Distance:0} m");
		Row("Level on arrival · departure", s => $"{s.LevelOnArrival} · {s.LevelOnDeparture}");
		Row("Rooms entered", s => $"{s.RoomsEntered} of {s.Rooms}");
		Row("Secrets found · opened", s => $"{s.SecretsFound} · {s.SecretsOpened} of {s.Secrets}");
		Row("Chests opened", s => $"{s.ChestsOpened} of {s.Chests}");
		Row("Items acquired · identified", s => $"{s.ItemsAcquired} · {s.ItemsIdentified}");
		Row("Gold found · sold for · spent", s => $"{s.GoldFound} · {s.GoldSold} · {s.GoldSpent}");
		Row("Gold stolen · recovered", s => $"{s.GoldStolen} · {s.GoldRecovered}");
		Row("Attacks landed", s => $"{s.AttacksLanded} of {s.Attacks} · {RunSummary.Share(s.AttacksLanded, s.Attacks)}");
		Row("Critical hits", s => $"{s.CriticalHits}");
		Row("Dodges · perfect", s => $"{s.Dodges} · {s.DodgesPerfect}");
		Row("Threatened dodges that worked", s => $"{s.DodgesSuccessful} of {s.DodgesThreatened} · {RunSummary.Share(s.DodgesSuccessful, s.DodgesThreatened)}");
		Row("Hits blocked · parried · absorbed", s => $"{s.HitsBlocked} · {s.HitsParried} · {s.HitsAbsorbed}");
		Row("Lowest health · close calls", s => $"{s.LowestHealth:0%} · {s.CloseCalls}");
		Row("Health restored · healing items used", s => $"{s.HealthRestored:0} · {s.HealingItemsUsed}");
		Table("Damage to monsters (total · hits · largest · kills)", s => s.MonsterDealt, (id, _) => MonsterName(id), Describe);
		Table("Damage from monsters", s => s.MonsterTaken, (id, _) => MonsterName(id), Describe);
		Table("Other damage taken", s => s.OtherTaken, (id, _) => StatisticsNames.OfSource(id), Describe);
		Table("Weapons (damage · landed · uses · largest · kills)", s => s.Weapons, RunSummary.WeaponName, DescribeUse);
		Table("Spells", s => s.Spells, (id, _) => StatisticsNames.OfDefinition(id), DescribeUse);
		Table("Class moves", s => s.ClassMoves, (id, _) => StatisticsNames.OfDefinition(id), DescribeUse);
		Table("Items used", s => s.ItemsUsed.ToDictionary(pair => pair.Key, pair => $"{pair.Value}"), (id, _) => StatisticsNames.OfDefinition(id), count => count);
		return rows;
	});

	private static string Describe(DamageTally tally) => $"{tally.Total:0} · {tally.Hits} · {tally.Max:0} · {tally.Kills}";

	private static string DescribeUse(UseTally tally) => $"{tally.Total:0} · {tally.Landed} · {tally.Uses} · {tally.Max:0} · {tally.Kills}";

	/// <summary>The name for tools, which tells a summoned variant from its monster.</summary>
	private static string MonsterName(string id) => StatisticsNames.Monster(id)?.DebugName ?? StatisticsNames.OfMonster(id);

	private void AddCell(string text, HorizontalAlignment alignment) =>
		_table.AddChild(new Label { Text = text, HorizontalAlignment = alignment, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });

	private void BuildPage()
	{
		_table = new GridContainer { Columns = 3, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
		scroll.AddChild(_table);
		_page = new AcceptDialog { Name = "StatisticsPage", Title = "Run statistics", OkButtonText = "Close" };
		_page.AddChild(scroll);
		Menu.AddChild(_page);
	}
}
