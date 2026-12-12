using Godot;
using System;
using System.Linq;

public enum RunMenuPage
{
	Gear,
	Pack,
	Notes,
	System,
	Buy,
	Sell,
}

/// <summary>
/// The one menu of a run: Gear, Pack, Notes and System as tabs under the header band, over the paused and darkened game. The
/// inventory key opens Gear and the pause key System; a dead hero cannot open it, the death screen takes over. The
/// open tab says what it offers for the selection. The menu draws that as the key row, whose keys act at once, and
/// as a popup on a chosen slot, which the accept key and a click both open: choosing an item always shows what can
/// be done with it before anything happens. A keeper's trade opens the same menu on its Buy and Sell tabs instead,
/// with the run's own tabs hidden, so trading pauses the game and acts on items the way the pack does.
/// </summary>
public partial class RunMenu : Control
{
	[ExportGroup("Tabs")]
	[Export] public RunMenuTab GearTab { get; set; }
	[Export] public RunMenuTab PackTab { get; set; }
	[Export] public RunMenuTab NotesTab { get; set; }
	[Export] public RunMenuTab SystemTab { get; set; }
	[Export] public Button CloseButton { get; set; }
	[Export] public TradeTab BuyTab { get; set; }
	[Export] public TradeTab SellTab { get; set; }
	/// <summary>The header's tab strip: one tab per <see cref="RunMenuPage"/>, in its order.</summary>
	[Export] public TabBar TabStrip { get; set; }

	[ExportGroup("Readouts")]
	[Export] public Label GoldLabel { get; set; }
	/// <summary>One line under the header band: what a scroll asks for, or why something did not happen.</summary>
	[Export] public Label Banner { get; set; }
	[Export(PropertyHint.Range, "0.5,5,0.1,suffix:s")] public float NoticeSeconds { get; set; } = 1.5f;
	[Export] public KeyBinding PreviousKey { get; set; }
	[Export] public KeyBinding NextKey { get; set; }
	[Export] public HBoxContainer PromptRow { get; set; }
	[Export] public PackedScene PromptScene { get; set; }
	/// <summary>Lists what the open tab offers for a clicked slot.</summary>
	[Export] public PopupMenu ActionMenu { get; set; }

	private static readonly StringName InventoryAction = "inventory", PauseAction = "pause", CancelAction = "ui_cancel",
		AcceptAction = "ui_accept",
		PreviousTabAction = "menu_previous_tab", NextTabAction = "menu_next_tab";
	private static readonly RunMenuPage[] RunPages = [RunMenuPage.Gear, RunMenuPage.Pack, RunMenuPage.Notes, RunMenuPage.System],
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
		_tabs = [GearTab, PackTab, NotesTab, SystemTab, BuyTab, SellTab];
		ShowPages(RunPages);
		TabStrip.TabClicked += index => ShowTab((int)index);
		if (UiScale.TouchEnabled)
		{
			ActionMenu.ThemeTypeVariation = "TouchActionMenu";
			PromptRow.OffsetTop = -72;
			PromptRow.OffsetBottom = -24;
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
			_tabs[i].ActionsRequested += anchor => { if (index == _current) { OfferActions(anchor); } };
		}
		UpdateShortcuts();
		if (CloseButton != null) CloseButton.Pressed += CancelOrClose;
		ActionMenu.IndexPressed += index => _tabs[_current].Invoke(ActionMenu.GetItemMetadata((int)index).AsStringName());
		this.SubscribeUntilExit(SignalBus.Instance, bus => bus.TradeOffered += OnTradeOffered, bus => bus.TradeOffered -= OnTradeOffered);
	}

	/// <summary>Keep the fixed inventory grids between the tab bar and prompts. Reclaim the
	/// desktop page margins before shrinking the grid, leaving the popup at full touch scale.
	/// The pages start below the header band's scallops, so their headings stay readable.</summary>
	private void FitItemPages()
	{
		const float header = 128, footer = 84;
		if (Size.X <= 0 || Size.Y <= header + footer) return;
		float scale = Mathf.Min(1f, Mathf.Min(Size.X / 1720f, (Size.Y - header - footer) / 768f));
		Fit(GearTab);
		Fit(PackTab);
		Fit(BuyTab);
		Fit(SellTab);

		void Fit(RunMenuTab tab)
		{
			// Placed by its top-left corner, the page must grow right and down. The scenes' full-rect preset grows
			// both ways, and since Godot 4.8 setting Size honours that: the page grew from its centre, off the screen.
			tab.SetAnchorsPreset(LayoutPreset.TopLeft);
			tab.GrowHorizontal = tab.GrowVertical = GrowDirection.End;
			tab.Scale = Vector2.One * scale;
			tab.Position = new Vector2(0, header - 176 * scale);
			tab.Size = new Vector2(Size.X, Size.Y - header - footer) / scale + new Vector2(0, 312);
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

	// Observe input before the focused grid or a tab consumes the event, even while paused.
	public override void _Input(InputEvent input)
	{
		KeyBinding.TrackInput(input);
		if (PreviousKey.UseGamepad == KeyBinding.GamepadActive) return;
		UpdateShortcuts();
		if (IsOpen) RefreshPrompts();
	}

	private void UpdateShortcuts()
	{
		bool show = KeyBinding.GamepadActive || !UiScale.TouchEnabled;
		PreviousKey.Visible = NextKey.Visible = PromptRow.Visible = show;
		PreviousKey.UseGamepad = NextKey.UseGamepad = KeyBinding.GamepadActive;
		if (PackTab is not PackTab pack) return;
		foreach (var slot in pack.QuickRow.GetChildren().OfType<ActionContainer>())
		{
			slot.Shortcut.Visible = show;
			slot.Shortcut.UseGamepad = KeyBinding.GamepadActive;
		}
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is InputEventKey { Echo: true })
		{
			return;
		}

		if (!IsOpen)
		{
			RunMenuPage? page = @event.IsActionPressed(InventoryAction) ? RunMenuPage.Gear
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
		else if (ShortcutPrompts().SelectMany(prompt => prompt.Actions).FirstOrDefault(action => @event.IsActionPressed(action)) is { } action)
		{
			Do(action);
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

	/// <summary>The shield opens Gear and the touch pause button opens System.</summary>
	public void OpenFromHud(Player player, RunMenuPage page = RunMenuPage.Gear)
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
		for (int i = 0; i < TabStrip.TabCount; i++) TabStrip.SetTabHidden(i, Array.IndexOf(pages, (RunMenuPage)i) < 0);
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

	// The D-pad navigates the grid. Keep quick-slot assignment in the popup so a
	// direction at the edge of the grid cannot accidentally reassign an item.
	private System.Collections.Generic.IEnumerable<MenuPrompt> ShortcutPrompts() =>
		_prompts.Where(prompt => !KeyBinding.GamepadActive || prompt.Actions.Length == 1);

	private void RefreshPrompts()
	{
		RunMenuTab tab = _tabs[_current];
		_prompts = [.. tab.Prompts];
		if (!PromptRow.Visible) return;

		// The accept key opens the list of what can be done, so the row names that rather than the list's first entry.
		var row = ShortcutPrompts()
			.Select(prompt => tab.AsksWhatToDo && prompt.Actions is [var only] && only == AcceptAction ? new MenuPrompt("Select", AcceptAction) : prompt)
			.Append(new MenuPrompt(tab.CancelLabel, KeyBinding.GamepadActive ? CancelAction : PauseAction));
		// The row changes with every slot the pointer crosses, so its hints stay and are relabelled.
		int shown = 0;
		foreach (MenuPrompt prompt in row)
		{
			MenuPromptView hint;
			if (shown < PromptRow.GetChildCount())
			{
				hint = PromptRow.GetChild<MenuPromptView>(shown);
			}
			else
			{
				hint = PromptScene.Instantiate<MenuPromptView>();
				PromptRow.AddChild(hint);
			}
			hint.Display(prompt, KeyBinding.GamepadActive);
			hint.Visible = true;
			shown++;
		}
		for (; shown < PromptRow.GetChildCount(); shown++)
		{
			PromptRow.GetChild<Control>(shown).Visible = false;
		}
	}

	/// <summary>Pops up what the open tab offers for its selection, on the clicked slot. A range lists each of its slots.</summary>
	private void OfferActions(Control anchor)
	{
		ActionMenu.Clear();
		foreach (MenuPrompt prompt in _prompts)
		{
			for (int i = 0; i < prompt.Actions.Length; i++)
			{
				ActionMenu.AddItem(prompt.Actions.Length > 1 ? $"{prompt.Label} {i + 1}" : prompt.Label);
				ActionMenu.SetItemMetadata(ActionMenu.ItemCount - 1, prompt.Actions[i]);
			}
		}

		if (ActionMenu.ItemCount > 0)
		{
			ActionMenu.ResetSize();
			// From the slot's middle, so the item stays in view beside the list; the window keeps it on screen.
			ActionMenu.Popup(new Rect2I((Vector2I)anchor.GetGlobalRect().GetCenter(), Vector2I.Zero));
			// The first entry is what the item is mostly chosen for; the keys start on it.
			ActionMenu.SetFocusedItem(0);
		}
	}

	/// <summary>Accept chooses the selection. Other shortcuts act on the item directly.</summary>
	private void Do(StringName action)
	{
		if (action == AcceptAction)
		{
			_tabs[_current].Activate();
		}
		else
		{
			_tabs[_current].Invoke(action);
		}
	}

	/// <summary>Shows a line in the banner. A held line stays until an empty one clears it; any other gives way to it again.</summary>
	private void Notify(string message, bool held)
	{
		_noticeTween?.Kill();
		if (held || message.Length == 0)
		{
			_heldNotice = message;
		}

		Banner.Text = message;
		Banner.Visible = message.Length > 0;
		if (held || message.Length == 0)
		{
			return;
		}

		_noticeTween = CreateTween();
		_noticeTween.TweenInterval(NoticeSeconds);
		_noticeTween.TweenCallback(Callable.From(() =>
		{
			Banner.Text = _heldNotice;
			Banner.Visible = _heldNotice.Length > 0;
		}));
	}
}