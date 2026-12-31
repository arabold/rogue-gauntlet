using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The run menu's Hero page: who the hero is, on a pedestal, beside a sheet with three pages: their attributes and what
/// acts on them, how they fight and what they resist, and what they did in this run.
/// </summary>
public partial class HeroTab : RunMenuTab
{
	[ExportGroup("Hero")]
	[Export] public Control Arch { get; set; }
	/// <summary>The carvings in the page's upper corners, left and right.</summary>
	[Export] public Control[] Corners { get; set; } = [];
	[Export] public HeroFigure Hero { get; set; }
	/// <summary>Name, level and vitals, under the pedestal.</summary>
	[Export] public Control Who { get; set; }
	[Export] public Label NameLabel { get; set; }
	[Export] public Label LevelLabel { get; set; }
	[Export] public VitalReadout Health { get; set; }
	[Export] public VitalReadout Mana { get; set; }

	[ExportGroup("Sheet")]
	/// <summary>One button per page, in the order of <see cref="Pages"/>.</summary>
	[Export] public Container PageButtons { get; set; }
	[Export] public Control Sheet { get; set; }
	[Export] public MarginContainer SheetMargin { get; set; }
	/// <summary>The sheet's pages; each scrolls when it has more to say than fits.</summary>
	[Export] public ScrollContainer[] Pages { get; set; } = [];

	[ExportGroup("Attributes")]
	[Export] public SheetRow Strength { get; set; }
	[Export] public SheetRow Dexterity { get; set; }
	[Export] public SheetRow Vitality { get; set; }
	[Export] public SheetRow Intelligence { get; set; }
	/// <summary>The ornaments between the parts of a page.</summary>
	[Export] public Control[] Dividers { get; set; } = [];
	[Export] public Control EffectsDivider { get; set; }
	[Export] public Container Effects { get; set; }
	[Export] public PackedScene EffectScene { get; set; }
	/// <summary>Stands for an effect that has no look of its own and changes no stat.</summary>
	[Export] public Texture2D OtherEffectIcon { get; set; }

	[ExportGroup("Combat")]
	[Export] public SheetRow Damage { get; set; }
	[Export] public SheetRow Crit { get; set; }
	[Export] public SheetRow Armor { get; set; }
	[Export] public SheetRow Movement { get; set; }
	[Export] public ResistanceReadout[] Resistances { get; set; } = [];

	[ExportGroup("This Run")]
	[Export] public Container CombatRows { get; set; }
	[Export] public Container JourneyRows { get; set; }
	[Export] public PackedScene RowScene { get; set; }

	private static readonly StringName Left = "ui_left", Right = "ui_right", Up = "ui_up", Down = "ui_down", Gold = "GoldPlaque", Wood = "WoodPlaque";
	private const int ScrollStep = 88;

	private float _rowHeight = 66;

	/// <summary>The page shown, from 0. It stays where the player left it.</summary>
	public int Page { get; private set; }

	private PlaqueButton[] Buttons => [.. PageButtons.GetChildren().OfType<PlaqueButton>()];

	public override void _Ready()
	{
		foreach ((PlaqueButton button, int index) in Buttons.Select((button, index) => (button, index))) button.Pressed += () => Turn(index);
		Resized += Arrange;
		Arrange();
	}

	public override void Open(Player player)
	{
		base.Open(player);
		Hero.Show(player);
		Watch(player.Stats, Refresh);
		player.BuffController.BuffsChanged += Refresh;
		Refresh();
		ShowRun();
		Turn(Page);
	}

	public override void Close()
	{
		if (Player != null) Player.BuffController.BuffsChanged -= Refresh;
		Hero.Clear();
		base.Close();
	}

	public override void FocusDefault() => GetViewport().GuiReleaseFocus();

	public override IEnumerable<MenuPrompt> Prompts => Player == null ? [] : [new MenuPrompt("Next Page", Alternate)];

	public override void Invoke(StringName action)
	{
		if (action == Alternate) Turn((Page + 1) % Pages.Length);
	}

	/// <summary>Left and right turn the page, up and down scroll it.</summary>
	public override void _UnhandledInput(InputEvent input)
	{
		if (Player == null) return;
		if (input.IsActionPressed(Left)) Turn(Math.Max(0, Page - 1));
		else if (input.IsActionPressed(Right)) Turn(Math.Min(Pages.Length - 1, Page + 1));
		else if (input.IsActionPressed(Up, true)) Pages[Page].ScrollVertical -= ScrollStep;
		else if (input.IsActionPressed(Down, true)) Pages[Page].ScrollVertical += ScrollStep;
		else return;
		GetViewport().SetInputAsHandled();
	}

	/// <summary>Shows page <paramref name="index"/>; the key that turns on stands on the next page's button.</summary>
	private void Turn(int index)
	{
		Page = index;
		for (int i = 0; i < Pages.Length; i++) Pages[i].Visible = i == index;
		ShowButtons();
	}

	public override void OnInputDeviceChanged() => ShowButtons();

	private void ShowButtons()
	{
		PlaqueButton[] buttons = Buttons;
		for (int i = 0; i < buttons.Length; i++)
		{
			buttons[i].Look(i == Page ? Gold : Wood);
			buttons[i].ShowShortcut(Alternate);
			buttons[i].Hint.Visible &= i == (Page + 1) % buttons.Length;
		}
	}

	private void Refresh()
	{
		if (Player == null) return;
		NameLabel.Text = Hero.ClassName;
		LevelLabel.Text = $"Level {Player.Stats.XpLevel}";
		Health.Show(Player.HealthComponent.CurrentHealth, Player.HealthComponent.MaxHealth);
		Mana.Show(Player.ManaComponent.CurrentMana, Player.ManaComponent.MaxMana);

		using var view = new HeroStatsView(Player);
		foreach ((SheetRow row, StatType attribute) in new[] { (Strength, StatType.Strength), (Dexterity, StatType.Dexterity),
			(Vitality, StatType.Vitality), (Intelligence, StatType.Intelligence) })
		{
			(string value, string bonus) = view.Attribute(attribute);
			row.Show(value, bonus);
		}
		Damage.Show(view.Damage);
		Crit.Show(view.Crit);
		Armor.Show(view.Armor);
		Movement.Show(view.Movement);
		foreach (ResistanceReadout resistance in Resistances)
		{
			(string share, bool weak) = view.Resistance(resistance.Element);
			resistance.Show(share, weak);
		}
		Fill<EffectReadout, HeroEffect>(Effects, EffectScene, view.Effects(), (readout, effect) => readout.Show(effect, IconOf(effect.Effect)));
		EffectsDivider.Visible = Effects.GetChildCount() > 0;
	}

	private LineIcon IconOf(LastingEffect effect)
	{
		if (effect?.Look?.Icon is { } look) return new(look, effect.Look.Harmful ? GamePalette.HarmText : GamePalette.UiGold);
		LineIcon icon = StatIcons.Of((effect as StatChange)?.Modifiers?.FirstOrDefault()?.Stat);
		return icon.Texture == null ? new(OtherEffectIcon, Colors.White) : icon;
	}

	/// <summary>What the run has recorded so far; a hero outside a run, as in a harness, has done nothing.</summary>
	private void ShowRun()
	{
		RunStatistics run = Player.InventoryController.Level?.Run?.CaptureStatistics();
		RunSummary summary = run?.Floors.Count > 0 ? RunSummary.Of(run) : new RunSummary();
		Fill<SheetRow, StatisticLine>(CombatRows, RowScene, summary.Combat, ShowLine);
		Fill<SheetRow, StatisticLine>(JourneyRows, RowScene, summary.Journey.Prepend(new("Time played", RunSummary.Clock(run?.TotalSeconds() ?? 0))), ShowLine);
	}

	private void ShowLine(SheetRow row, StatisticLine line)
	{
		row.CustomMinimumSize = new Vector2(0, _rowHeight * 0.84f);
		row.Show(line);
	}

	private static void Fill<TRow, TLine>(Container rows, PackedScene scene, IEnumerable<TLine> lines, Action<TRow, TLine> show) where TRow : Control
	{
		foreach (Node old in rows.GetChildren())
		{
			rows.RemoveChild(old);
			old.QueueFree();
		}
		foreach (TLine line in lines)
		{
			var row = scene.Instantiate<TRow>();
			rows.AddChild(row);
			show(row, line);
		}
	}

	/// <summary>Sizes the page between a phone's (800 pixels high) and a desktop's (1080).</summary>
	private void Arrange()
	{
		if (Size.X <= 0 || Size.Y <= 0) return;
		float room = Mathf.Clamp(Mathf.Min((Size.Y - 800) / 280, (Size.X - 1700) / 220), 0, 1);
		float margin = Mathf.Lerp(78, 88, room), top = Mathf.Lerp(150, 204, room), width = Mathf.Min(Size.X, 2100);
		float left = (Size.X - width) / 2;

		// The hero stands in the arch's foot, which takes up the lowest fifth of it.
		float who = Mathf.Lerp(206, 268, room), bottom = Size.Y - Mathf.Lerp(36, 104, room);
		float archHeight = bottom - who - top + Mathf.Lerp(10, 26, room), archWidth = archHeight * 1000 / 1092;
		float center = left + width * 0.2587f;
		Place(Arch, center - archWidth / 2, top - Mathf.Lerp(8, 22, room), archWidth, archHeight);
		Place(Hero, center - archHeight / 2, Arch.Position.Y + archHeight * 0.07f, archHeight, archHeight * 0.86f);
		Place(Who, center - 280, bottom - who, 560, who);
		Who.AddThemeConstantOverride("separation", Mathf.RoundToInt(Mathf.Lerp(3, 9, room)));

		float corner = Mathf.Lerp(120, 170, room);
		Place(Corners[0], 0, 118, corner, corner);
		Place(Corners[1], Size.X - corner, 118, corner, corner);

		float sheetLeft = left + width * 0.52f, sheetWidth = left + width - margin - Mathf.Lerp(10, 80, room) - sheetLeft;
		float buttons = Mathf.Lerp(72, 80, room), sheetTop = top + buttons + Mathf.Lerp(12, 30, room);
		Place(PageButtons, sheetLeft, top + Mathf.Lerp(0, 6, room), sheetWidth, buttons);
		Place(Sheet, sheetLeft, sheetTop, sheetWidth, Size.Y - sheetTop - Mathf.Lerp(24, 92, room));
		int inset = Mathf.RoundToInt(Mathf.Lerp(24, 34, room));
		SheetMargin.AddThemeConstantOverride("margin_top", inset);
		SheetMargin.AddThemeConstantOverride("margin_bottom", inset);

		_rowHeight = Mathf.Lerp(54, 66, room);
		foreach (SheetRow row in new[] { Strength, Dexterity, Vitality, Intelligence, Damage, Crit, Armor, Movement })
			row.CustomMinimumSize = new Vector2(0, _rowHeight);
		foreach (Control divider in Dividers) divider.CustomMinimumSize = divider.CustomMinimumSize with { Y = Mathf.Lerp(52, 78, room) };
		foreach (ResistanceReadout resistance in Resistances) resistance.Stack(room > 0.4f);
	}

	private static void Place(Control control, float x, float y, float width, float height)
	{
		control.Position = new Vector2(x, y);
		control.Size = new Vector2(width, height);
	}
}