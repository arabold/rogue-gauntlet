using Godot;
using System;
using System.Linq;

public enum RunMenuPage
{
	Inventory,
	Notes,
	Bestiary,
	System,
	Buy,
	Sell,
}

/// <summary>
/// Pauses play for Inventory, Notes, Bestiary and System or a keeper's Buy and Sell pages. Tabs supply the prompts the menu turns
/// into shortcuts, the tab's own buttons and the popup's choices.
/// </summary>
public partial class RunMenu : Control
{
	[ExportGroup("Tabs")]
	[Export] public InventoryTab InventoryTab { get; set; }
	[Export] public RunMenuTab NotesTab { get; set; }
	[Export] public BestiaryTab BestiaryTab { get; set; }
	[Export] public RunMenuTab SystemTab { get; set; }
	[Export] public ShortcutButton CloseButton { get; set; }
	[Export] public TradeTab BuyTab { get; set; }
	[Export] public TradeTab SellTab { get; set; }
	/// <summary>The header's tab strip: one tab per <see cref="RunMenuPage"/>, in its order.</summary>
	[Export] public TabBar TabStrip { get; set; }

	[ExportGroup("Readouts")]
	[Export] public Label GoldLabel { get; set; }
	/// <summary>One line in the footer showing what a scroll asks for, or why something did not happen.</summary>
	[Export] public Label Banner { get; set; }
	[Export(PropertyHint.Range, "0.5,5,0.1,suffix:s")] public float NoticeSeconds { get; set; } = 1.5f;
	[Export] public KeyBinding PreviousKey { get; set; }
	[Export] public KeyBinding NextKey { get; set; }
	/// <summary>Lists the choices a tab asks the player to pick from, such as the quick slots on a controller.</summary>
	[Export] public PopupMenu ActionMenu { get; set; }

	private static readonly StringName InventoryAction = "inventory", PauseAction = "pause", CancelAction = "ui_cancel",
		AcceptAction = "ui_accept", PreviousTabAction = "menu_previous_tab", NextTabAction = "menu_next_tab";
	private static readonly RunMenuPage[] RunPages = [RunMenuPage.Inventory, RunMenuPage.Notes, RunMenuPage.Bestiary, RunMenuPage.System],
		TradePages = [RunMenuPage.Buy, RunMenuPage.Sell];

	private RunMenuTab[] _tabs;
	private int _current = -1;
	/// <summary>The tabs the open menu shows and turns through: the run's own, or a trade's.</summary>
	private RunMenuPage[] _pages = RunPages;
	private Player _player;
	private MenuPrompt[] _prompts = [];
	private Action _unsubscribeStats = () => { };
	private Tween _noticeTween;
	private string _heldNotice = "";

	public bool IsOpen => _current >= 0;
	public RunMenuPage? Page => IsOpen ? (RunMenuPage)_current : null;

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;
		Visible = false;
		_tabs = [InventoryTab, NotesTab, BestiaryTab, SystemTab, BuyTab, SellTab];
		ShowPages(RunPages);
		TabStrip.TabClicked += index => ShowTab((int)index);
		if (UiScale.TouchEnabled)
		{
			ActionMenu.ThemeTypeVariation = "TouchActionMenu";
			Resized += FitItemPages;
			FitItemPages();
		}
		for (int i = 0; i < _tabs.Length; i++)
		{
			int index = i;
			_tabs[i].Visible = false;
			_tabs[i].PromptsChanged += () => { if (index == _current) { RefreshPrompts(); } };
			_tabs[i].Notified += Notify;
			_tabs[i].CloseRequested += Close;
			_tabs[i].ChoiceRequested += OfferChoice;
			_tabs[i].IconChanged += () => TabStrip.SetTabIcon(index, _tabs[index].TabIcon);
		}
		ApplyInputDevice();
		CloseButton.Pressed += CancelOrClose;
		ActionMenu.IndexPressed += index => _tabs[_current].Invoke(ActionMenu.GetItemMetadata((int)index).AsStringName());
		this.SubscribeUntilExit(SignalBus.Instance, bus => bus.TradeOffered += OnTradeOffered, bus => bus.TradeOffered -= OnTradeOffered);
	}

	/// <summary>Keep all item pages on the same grid between the header and the notification banner.</summary>
	private void FitItemPages()
	{
		float available = Size.Y - 184 - 52;
		float fit = Mathf.Min(1f, Mathf.Min((Size.X - 160) / 1552f, available / 700f));
		if (fit <= 0) return;
		foreach (var tab in _tabs.OfType<ItemGridTab>())
		{
			tab.SetAnchorsPreset(LayoutPreset.TopLeft);
			tab.GrowHorizontal = tab.GrowVertical = GrowDirection.End;
			tab.Scale = Vector2.One * fit;
			tab.Position = new Vector2(-104 * fit, 184 - 208 * fit);
			tab.Size = new Vector2(Size.X / fit + 208, available / fit + 208 + 76);
		}
	}

	private bool _restoreQuitOnBack;

	public override void _EnterTree()
	{
		_restoreQuitOnBack = GetTree().QuitOnGoBack;
		GetTree().QuitOnGoBack = false;
	}

	/// <summary>The Android system gesture is distinct from the menu's on-screen Back button.</summary>
	public override void _Notification(int what)
	{
		if (what != NotificationWMGoBackRequest || !IsNodeReady() || LoadingScreen.Instance?.IsCovering == true) return;
		if (ActionMenu.Visible)
		{
			ActionMenu.Hide();
			return;
		}
		if (IsOpen && _tabs[_current].Cancel()) return;
		if (Page == RunMenuPage.System)
		{
			if (GameSession.Instance?.SaveAndExit() != true) Notify("Save failed. Please try again.", false);
		}
		else if (IsOpen) CancelOrClose();
		else if (!TryOpen(RunMenuPage.System) && GameSession.Instance?.IsRunOver == true) GetTree().Quit();
	}

	public override void _ExitTree()
	{
		GetTree().QuitOnGoBack = _restoreQuitOnBack;
		// Whatever runs after this scene must not inherit the menu's pause.
		if (IsOpen)
		{
			GetTree().Paused = false;
		}
	}

	/// <summary>
	/// Follows the input device, even while paused, and takes the accept key for the open tab's prompt. The tabs see the
	/// input first and leave both alone, so the hints switch device before the key acts.
	/// </summary>
	public override void _Input(InputEvent input)
	{
		KeyBinding.TrackInput(input);
		if (PreviousKey.UseGamepad != KeyBinding.GamepadActive) ApplyInputDevice();
		// The focused niche would turn the key into a click, and a click only selects.
		if (IsOpen && !ActionMenu.Visible && (input is InputEventKey or InputEventJoypadButton) && input.IsActionPressed(AcceptAction)
			&& _prompts.Any(prompt => prompt.Actions.Contains(AcceptAction)))
		{
			GetViewport().SetInputAsHandled();
			_tabs[_current].Invoke(AcceptAction);
		}
	}

	/// <summary>Shows the hints of the active input device: the menu's own, the tabs', and the open tab's prompts.</summary>
	private void ApplyInputDevice()
	{
		PreviousKey.Visible = NextKey.Visible = KeyBinding.HintsShown;
		PreviousKey.UseGamepad = NextKey.UseGamepad = KeyBinding.GamepadActive;
		CloseButton.ShowShortcut(KeyBinding.BackAction);
		foreach (RunMenuTab tab in _tabs) tab.OnInputDeviceChanged();
		if (IsOpen) RefreshPrompts();
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is InputEventKey { Echo: true })
		{
			return;
		}

		if (!IsOpen)
		{
			RunMenuPage? page = @event.IsActionPressed(InventoryAction) ? RunMenuPage.Inventory
				: @event.IsActionPressed(PauseAction) ? RunMenuPage.System : null;
			if (page is { } requested && TryOpen(requested)) GetViewport().SetInputAsHandled();
			return;
		}

		// Opening and closing both answer the press: the popup closes on the cancel key's press too, so its release
		// must not close the menu behind it.
		if (@event.IsActionPressed(InventoryAction) || @event.IsActionPressed(PauseAction) || @event.IsActionPressed(CancelAction))
		{
			CancelOrClose();
		}
		else if (@event.IsActionPressed(PreviousTabAction))
		{
			TurnTab(-1);
		}
		else if (@event.IsActionPressed(NextTabAction))
		{
			TurnTab(1);
		}
		else if (_prompts.SelectMany(prompt => prompt.Actions).FirstOrDefault(action => @event.IsActionPressed(action)) is { } action)
		{
			_tabs[_current].Invoke(action);
		}
		else
		{
			return;
		}
		GetViewport().SetInputAsHandled();
	}

	/// <summary>Keyboard and system Back use the same active hero and pause rules.</summary>
	private bool TryOpen(RunMenuPage page)
	{
		if (GetTree().GetFirstNodeInGroup("player") is not Player player || !CanOpenFor(player)) return false;
		Open(player, page);
		return true;
	}

	/// <summary>The shield opens Inventory and the touch pause button opens System.</summary>
	public void OpenFromHud(Player player, RunMenuPage page = RunMenuPage.Inventory)
	{
		if (!IsOpen && IsInstanceValid(player) && CanOpenFor(player)) Open(player, page);
	}

	/// <summary>Pauses the game and shows <paramref name="page"/> for <paramref name="player"/>; already open, it turns to that tab.</summary>
	public void Open(Player player, RunMenuPage page)
	{
		if (!IsOpen)
		{
			_player = player;
			Visible = true;
			GetTree().Paused = true;
			SignalBus.EmitGamePaused(true);
			_unsubscribeStats = this.SubscribeUntilExit(player.Stats, stats => stats.Changed += RefreshGold, stats => stats.Changed -= RefreshGold);
			RefreshGold();
		}
		ShowPages(Array.IndexOf(TradePages, page) >= 0 ? TradePages : RunPages);
		ShowTab((int)page);
	}

	/// <summary>Shows the tabs of <paramref name="pages"/>, the run's own or a trade's, and hides the others.</summary>
	private void ShowPages(RunMenuPage[] pages)
	{
		_pages = pages;
		for (int i = 0; i < TabStrip.TabCount; i++)
		{
			bool shown = Array.IndexOf(pages, (RunMenuPage)i) >= 0;
			TabStrip.SetTabHidden(i, !shown);
			if (shown) TabStrip.SetTabIcon(i, _tabs[i].TabIcon);
		}
	}

	/// <summary>Pauses the game on <paramref name="shop"/>'s Buy tab for <paramref name="player"/>, with Sell beside it.</summary>
	public void OpenTrade(ShopComponent shop, Player player)
	{
		BuyTab.Shop = SellTab.Shop = shop;
		Open(player, RunMenuPage.Buy);
	}

	/// <summary>Not while something else holds the game (the death screen) or the depth card is up for a floor change.</summary>
	private bool CanOpenFor(Player player) =>
		!GetTree().Paused && LoadingScreen.Instance?.IsCovering != true && !player.IsDead;

	/// <summary>A keeper offered its shelf: trade, or tell the hero why the menu cannot open now.</summary>
	private void OnTradeOffered(ShopComponent shop, Player player)
	{
		if (!IsOpen && CanOpenFor(player))
		{
			OpenTrade(shop, player);
			return;
		}
		SignalBus.EmitPlayerStatusMessage($"The {shop.Profile.DisplayName.ToLowerInvariant()} cannot trade right now.", LogSeverity.Warning);
	}

	public void Close()
	{
		if (!IsOpen)
		{
			return;
		}

		LeaveTab();
		_unsubscribeStats();
		_unsubscribeStats = () => { };
		_player = null;
		BuyTab.Shop = SellTab.Shop = null;
		GetViewport().GuiReleaseFocus();
		Visible = false;
		GetTree().Paused = false;
		SignalBus.EmitGamePaused(false);
	}

	private void ShowTab(int index)
	{
		LeaveTab();
		_current = index;
		ZIndex = _tabs[index].MenuZIndex;
		TabStrip.CurrentTab = index;
		_tabs[index].Visible = true;
		_tabs[index].Open(_player);
		_tabs[index].FocusDefault();
		RefreshPrompts();
	}

	private void TurnTab(int step)
	{
		int at = Array.IndexOf(_pages, (RunMenuPage)_current);
		ShowTab((int)_pages[(at + step + _pages.Length) % _pages.Length]);
	}

	private void LeaveTab()
	{
		if (!IsOpen)
		{
			return;
		}

		ActionMenu.Hide();
		_tabs[_current].Close();
		_tabs[_current].Visible = false;
		_current = -1;
		Notify("", false);
	}

	private void CancelOrClose()
	{
		if (!_tabs[_current].Cancel())
		{
			Close();
		}
	}

	private void RefreshGold() => GoldLabel.Text = _player.Stats.Gold.ToString();

	private void RefreshPrompts()
	{
		RunMenuTab tab = _tabs[_current];
		_prompts = [.. tab.Prompts];
		tab.ShowPrompts(_prompts);
	}

	/// <summary>Lists <paramref name="actions"/> in the popup beside <paramref name="anchor"/>, numbered after <paramref name="label"/>.</summary>
	private void OfferChoice(Control anchor, string label, StringName[] actions)
	{
		ActionMenu.Clear();
		for (int i = 0; i < actions.Length; i++)
		{
			ActionMenu.AddItem($"{label} {i + 1}");
			ActionMenu.SetItemMetadata(i, actions[i]);
		}
		ActionMenu.ResetSize();
		ActionMenu.Popup(new Rect2I((Vector2I)anchor.GetGlobalRect().GetCenter(), Vector2I.Zero));
		ActionMenu.SetFocusedItem(0);
	}

	/// <summary>Shows a line in the banner. A held line stays until an empty one clears it; any other gives way to it again.</summary>
	private void Notify(string message, bool held)
	{
		_noticeTween?.Kill();
		if (held || message.Length == 0)
		{
			_heldNotice = message;
		}

		ShowBanner(message);
		if (held || message.Length == 0)
		{
			return;
		}

		_noticeTween = CreateTween();
		_noticeTween.TweenInterval(NoticeSeconds);
		_noticeTween.TweenCallback(Callable.From(() => ShowBanner(_heldNotice)));
	}

	private void ShowBanner(string message)
	{
		Banner.Text = message;
		Banner.Visible = message.Length > 0;
	}
}