using Godot;

/// <summary>
/// The hero picker shown when starting a run: a carousel over the character catalog with the class's name, tagline,
/// skill and stats. The hero itself stands on the menu's stage; <see cref="ClassShown"/> tells the menu which one. Emits
/// <see cref="ClassConfirmed"/> with the chosen class, or <see cref="Canceled"/> to go back.
/// </summary>
public partial class CharacterPanel : Control
{
	[Signal] public delegate void ClassShownEventHandler(CharacterClass characterClass);
	[Signal] public delegate void ClassConfirmedEventHandler(CharacterClass characterClass);
	[Signal] public delegate void CanceledEventHandler();

	[Export] public CharacterCatalog Catalog { get; set; }
	[Export] public Label NameLabel { get; set; }
	[Export] public Label TaglineLabel { get; set; }
	[Export] public Label SkillName { get; set; }
	[Export] public Label SkillText { get; set; }
	[Export] public SheetRow Strength { get; set; }
	[Export] public SheetRow Dexterity { get; set; }
	[Export] public SheetRow Vitality { get; set; }
	[Export] public SheetRow Intelligence { get; set; }
	[Export] public VitalReadout Health { get; set; }
	[Export] public VitalReadout Mana { get; set; }
	[Export] public Button PreviousButton { get; set; }
	[Export] public Button NextButton { get; set; }
	[Export] public BackButton BackButton { get; set; }
	[Export] public Button StartButton { get; set; }

	private static readonly StringName Cancel = "ui_cancel", Left = "ui_left", Right = "ui_right";
	private int _selectedIndex;
	private AxisLatch _latch;

	public override void _Ready()
	{
		PreviousButton.Pressed += () => SelectIndex(_selectedIndex - 1);
		NextButton.Pressed += () => SelectIndex(_selectedIndex + 1);
		BackButton.Pressed += EmitSignalCanceled;
		StartButton.Pressed += () => EmitSignalClassConfirmed(Catalog.Classes[_selectedIndex]);
	}

	/// <summary>Shows the picker on the class it last showed.</summary>
	public void Open(bool chooseSlot)
	{
		_latch = default;
		StartButton.Text = chooseSlot ? "Choose Slot" : "Start Run";
		Visible = true;
		SelectIndex(_selectedIndex);
		StartButton.CallDeferred(Control.MethodName.GrabFocus);
	}

	public void Close() => Visible = false;

	public override void _Input(InputEvent @event)
	{
		if (!Visible || _latch.Swallows(@event)) return;

		if (@event.IsActionReleased(Cancel))
		{
			EmitSignalCanceled();
		}
		else if (@event.IsActionPressed(Left))
		{
			_latch.Hold(@event);
			SelectIndex(_selectedIndex - 1);
		}
		else if (@event.IsActionPressed(Right))
		{
			_latch.Hold(@event);
			SelectIndex(_selectedIndex + 1);
		}
		else
		{
			return;
		}
		GetViewport().SetInputAsHandled();
	}

	/// <summary>Wraps the index into the catalog and shows that class.</summary>
	private void SelectIndex(int index)
	{
		int count = Catalog?.Classes.Count ?? 0;
		if (count == 0)
		{
			GD.PushError($"{Name}: the catalog has no classes to show.");
			return;
		}

		_selectedIndex = ((index % count) + count) % count;
		CharacterClass characterClass = Catalog.Classes[_selectedIndex];
		NameLabel.Text = characterClass.DisplayName;
		TaglineLabel.Text = characterClass.Tagline;
		// The move's name and what it does read as one sentence: "War Cry scares monsters and sends you into a rage."
		SkillName.Text = characterClass.Action?.DisplayName;
		SkillText.Text = characterClass.Action?.Description.LowerFirst() ?? "";
		foreach ((SheetRow row, float points) in new[] { (Strength, characterClass.BaseStrength), (Dexterity, characterClass.BaseDexterity),
			(Vitality, characterClass.BaseVitality), (Intelligence, characterClass.BaseIntelligence) })
			row.Show(PlayerStats.WholeAttribute(points).ToString());

		// Run the class through the real stat derivation so the shown health and mana match what the hero spawns with.
		var stats = new PlayerStats();
		characterClass.ApplyToStats(stats);
		Health.ShowFull(stats.MaxHealth);
		Mana.ShowFull(stats.MaxMana);
		EmitSignalClassShown(characterClass);
	}
}