using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The front end, laid over the menu's stage. The title continues the latest run in one press or starts a new one.
/// A new run begins with its hero, picked on the stage, and takes the first free slot; only when all are taken does
/// it then ask which run to replace. Runs shows the four slots as cards: a run in progress continues, a fallen one
/// shows its record, a free one starts a run there.
/// </summary>
public partial class MainMenu : Control
{
	[Export] public MenuStage Stage { get; set; }
	[Export] public CharacterCatalog Catalog { get; set; }

	[Export] public ColorRect Shade { get; set; }
	/// <summary>The row of lesser actions under the main one; hidden with nothing in it.</summary>
	[Export] public Control Actions { get; set; }
	[Export] public Control TitleScreen { get; set; }
	/// <summary>The continue button and its caption; hidden without a run in progress.</summary>
	[Export] public Button ContinueButton { get; set; }
	[Export] public Label ContinueCaption { get; set; }
	/// <summary>Starts a new run as the main action, in Continue's place while there is no run to continue.</summary>
	[Export] public Button StartButton { get; set; }
	/// <summary>Starts a new run as a lesser action beside a run in progress.</summary>
	[Export] public Button NewRunButton { get; set; }
	[Export] public Button RunsButton { get; set; }
	[Export] public Button BestiaryButton { get; set; }
	[Export] public Button AudioSettingsButton { get; set; }
	[Export] public Button QuitButton { get; set; }

	[Export] public MenuPage BestiaryScreen { get; set; }
	[Export] public BestiaryTab Journal { get; set; }

	[Export] public MenuPage AudioScreen { get; set; }
	[Export] public AudioSettingsPanel AudioSettings { get; set; }

	[Export] public MenuPage RunsScreen { get; set; }
	/// <summary>Holds one <see cref="RunCard"/> per save slot, in slot order.</summary>
	[Export] public Container CardRow { get; set; }

	[Export] public CharacterPanel HeroScreen { get; set; }
	[Export] public DeathScreen DeathScreen { get; set; }
	[Export] public ConfirmDialog ReplaceDialog { get; set; }

	private static readonly StringName Accept = "ui_accept", Cancel = "ui_cancel";
	private Tween _fade;
	private bool _restoreQuitOnBack;
	private RunCard _lastCard;
	private RunCard[] _cards = [];
	/// <summary>The run Continue resumes: the most recently saved one in progress.</summary>
	private SaveSlotMetadata _latest;
	/// <summary>The slot the new run goes to; null until one is chosen, which with every slot taken follows the hero.</summary>
	private int? _pendingSlotId;
	/// <summary>The hero of a new run that still needs a slot: Runs is open to choose which run it replaces.</summary>
	private CharacterClass _pendingClass;
	/// <summary>Where backing out of the hero picker returns to.</summary>
	private Action _leaveHeroScreen;

	public override void _EnterTree()
	{
		_restoreQuitOnBack = GetTree().QuitOnGoBack;
		GetTree().QuitOnGoBack = false;
	}

	public override void _ExitTree() => GetTree().QuitOnGoBack = _restoreQuitOnBack;

	/// <summary>Android Back follows the same page stack as cancel, including the confirmation over Runs.</summary>
	public override void _Notification(int what)
	{
		if (what != NotificationWMGoBackRequest || !IsNodeReady() || LoadingScreen.Instance?.IsCovering == true) return;
		if (Stage.Descending) Stage.FinishDescent();
		else if (ReplaceDialog.Visible) ReplaceDialog.CancelButton.EmitSignal(BaseButton.SignalName.Pressed);
		else if (DeathScreen.Visible) DeathScreen.DismissButton.EmitSignal(BaseButton.SignalName.Pressed);
		else if (HeroScreen.Visible) _leaveHeroScreen();
		else if (RunsScreen.Visible) LeaveRuns();
		else if (BestiaryScreen.Visible) LeaveBestiary();
		else if (AudioScreen.Visible) LeaveAudio();
		else if (TitleScreen.Visible && _restoreQuitOnBack) GetTree().Quit();
	}

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;
		GetTree().Paused = false;
		SignalBus.EmitMainMenuEntered();
		_cards = CardRow.GetChildren().OfType<RunCard>().ToArray();

		Stage.DescentFinished += EnterRun;
		ContinueButton.Pressed += () => Depart(_latest.SlotId, null);
		StartButton.Pressed += StartNewRun;
		NewRunButton.Pressed += StartNewRun;
		RunsButton.Pressed += ShowRuns;
		BestiaryButton.Pressed += () =>
		{
			Show(BestiaryScreen);
			Journal.Open(null);
			Journal.FocusDefault();
		};
		BestiaryScreen.Left += LeaveBestiary;
		AudioSettingsButton.Pressed += () =>
		{
			Show(AudioScreen);
			AudioSettings.Open();
		};
		AudioScreen.Left += LeaveAudio;
		QuitButton.Visible = !UiScale.TouchEnabled;
		QuitButton.Pressed += () => GetTree().Quit();
		RunsScreen.Left += LeaveRuns;
		foreach (RunCard card in _cards)
		{
			card.Pressed += () => SelectRun(card);
		}

		HeroScreen.ClassShown += Stage.ShowHero;
		HeroScreen.ClassConfirmed += ConfirmHero;
		HeroScreen.Canceled += () => _leaveHeroScreen();
		ReplaceDialog.Confirmed += () => Depart(_pendingSlotId.Value, _pendingClass);
		ReplaceDialog.Canceled += () =>
		{
			CardRow.ProcessMode = ProcessModeEnum.Inherit;
			_lastCard.GrabFocus();
		};
		DeathScreen.Dismissed += () =>
		{
			DeathScreen.Close();
			ShowRuns();
		};

		ShowTitle();
	}

	private void LeaveBestiary()
	{
		Journal.Close();
		Show(TitleScreen);
		BestiaryButton.GrabFocus();
	}

	private void LeaveAudio()
	{
		AudioSettings.Close();
		Show(TitleScreen);
		AudioSettingsButton.GrabFocus();
	}

	private void ShowTitle(Button returnTo = null)
	{
		_pendingClass = null;
		IReadOnlyList<SaveSlotMetadata> slots = SaveService.ListSlots();
		_latest = slots.Where(slot => slot.CanLoad && slot.Outcome == RunOutcome.InProgress)
			.MaxBy(slot => slot.SavedAt ?? DateTime.MinValue);
		ContinueButton.Visible = _latest != null;
		ContinueCaption.Text = _latest == null ? "" : $"{ClassOf(_latest)?.DisplayName ?? "Hero"} · Depth {_latest.DungeonDepth}";
		StartButton.Visible = _latest == null;
		NewRunButton.Visible = _latest != null;
		RunsButton.Visible = slots.Any(slot => slot.HasSave);
		Actions.Visible = RunsButton.Visible;
		Stage.ShowHero(ClassOf(_latest) ?? Catalog.DefaultClass);

		Show(TitleScreen);
		Button play = _latest != null ? ContinueButton : StartButton;
		BestiaryButton.FocusNeighborBottom = BestiaryButton.GetPathTo(play);
		BestiaryButton.FocusNeighborLeft = BestiaryButton.GetPathTo(play);
		AudioSettingsButton.FocusNeighborBottom = AudioSettingsButton.GetPathTo(QuitButton.Visible ? QuitButton : play);
		RunsButton.FocusNeighborTop = RunsButton.GetPathTo(play);
		RunsButton.FocusNeighborRight = RunsButton.GetPathTo(QuitButton.Visible ? QuitButton : AudioSettingsButton);
		(returnTo?.Visible == true ? returnTo : play).CallDeferred(Control.MethodName.GrabFocus);
	}

	/// <summary>A new run starts with its hero and takes the first free slot; with none free the slot is asked for afterwards.</summary>
	private void StartNewRun() =>
		ChooseHero(SaveService.ListSlots().FirstOrDefault(slot => !slot.HoldsRun)?.SlotId, ReturnFromPicker);

	private void ReturnFromPicker() => ShowTitle(NewRunButton);

	/// <summary>The hero is picked. With a slot to go to the run starts; otherwise the player says which run it replaces.</summary>
	private void ConfirmHero(CharacterClass characterClass)
	{
		if (_pendingSlotId is { } slotId)
		{
			Depart(slotId, characterClass);
			return;
		}

		_pendingClass = characterClass;
		ShowRuns();
	}

	/// <summary>Back from Runs: to the hero waiting for its slot, or to the title.</summary>
	private void LeaveRuns()
	{
		if (_pendingClass != null)
		{
			_pendingClass = null;
			ChooseHero(null, ReturnFromPicker);
		}
		else
		{
			ShowTitle(RunsButton);
		}
	}

	private void ShowRuns()
	{
		RunsScreen.Title = _pendingClass != null ? "Replace a Run" : "Runs";
		IReadOnlyList<SaveSlotMetadata> slots = SaveService.ListSlots();
		for (int index = 0; index < _cards.Length && index < slots.Count; index++)
		{
			_cards[index].Show(slots[index], ClassOf(slots[index]));
		}

		Show(RunsScreen);
		(_lastCard ?? _cards.FirstOrDefault())?.CallDeferred(Control.MethodName.GrabFocus);
	}

	private void SelectRun(RunCard card)
	{
		_lastCard = card;
		SaveSlotMetadata slot = card.Slot;
		if (_pendingClass != null && !card.HoldsRun)
		{
			Depart(slot.SlotId, _pendingClass);
		}
		else if (_pendingClass != null)
		{
			// The slot's file is only replaced by the new run's first save, so nothing is lost before this is confirmed.
			_pendingSlotId = slot.SlotId;
			CardRow.ProcessMode = ProcessModeEnum.Disabled;
			ReplaceDialog.Ask("Replace run?", $"{card.NameLabel.Text} · Depth {slot.DungeonDepth}", "Replace");
		}
		else if (!card.HoldsRun)
		{
			ChooseHero(slot.SlotId, ShowRuns);
		}
		else if (slot.Outcome != RunOutcome.InProgress)
		{
			// An ended run (fallen or victorious) cannot be continued; its card shows how it ended.
			Show(null);
			DeathScreen.Open(slot, ClassOf(slot)?.DisplayName);
		}
		else
		{
			Stage.ShowHero(ClassOf(slot));
			Depart(slot.SlotId, null);
		}
	}

	/// <summary>Opens the hero picker for a run going to <paramref name="slotId"/>, or to a slot still to be chosen.</summary>
	private void ChooseHero(int? slotId, Action leave)
	{
		_pendingSlotId = slotId;
		_leaveHeroScreen = leave;
		Show(HeroScreen);
		HeroScreen.Open(slotId == null);
	}

	/// <summary>Shows <paramref name="screen"/> alone; null hides every screen for one that manages itself.</summary>
	private void Show(Control screen)
	{
		HeroScreen.Close();
		Stage.FramePicker(screen == HeroScreen);
		TitleScreen.Visible = screen == TitleScreen;
		BestiaryScreen.Visible = screen == BestiaryScreen;
		AudioScreen.Visible = screen == AudioScreen;
		if (TitleScreen.Visible) BestiaryButton.Icon = Journal.TabIcon;
		RunsScreen.Visible = screen == RunsScreen;
	}

	/// <summary>Commit the choice once, at the end of the move. A null class resumes the selected slot.</summary>
	private void Depart(int slotId, CharacterClass newHero)
	{
		_pendingClass = newHero;
		_pendingSlotId = slotId;
		Show(null);
		_fade?.Kill();
		_fade = CreateTween();
		_fade.TweenProperty(Shade.Material, "shader_parameter/title_shade", 0f, 0.45);
		Stage.BeginDescent();
	}

	public override void _Input(InputEvent @event)
	{
		if (!Stage.Descending) return;
		if (@event.IsActionPressed(Accept) || @event.IsActionPressed(Cancel)
			|| @event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } or InputEventScreenTouch { Pressed: true })
		{
			GetViewport().SetInputAsHandled();
			Stage.FinishDescent();
		}
	}

	private void EnterRun()
	{
		if (_pendingClass != null)
		{
			GameSession.Instance.StartNewGame(_pendingSlotId.Value, _pendingClass.Id);
		}
		else if (!GameSession.Instance.LoadGame(_pendingSlotId.Value))
		{
			_fade?.Kill();
			((ShaderMaterial)Shade.Material).SetShaderParameter("title_shade", 1f);
			Stage.ResetStage();
			ShowTitle();
		}
	}

	private CharacterClass ClassOf(SaveSlotMetadata slot) => slot == null ? null : Catalog?.FindById(slot.CharacterClassId);
}