using Godot;
using System.Linq;

public partial class Hud
{
	/// <summary>Forces the touch arrangement for desktop previews and simulated touch tests.</summary>
	[Export] public bool PreviewTouchLayout { get; set; }
	[Export] public RunMenu TouchRunMenu { get; set; }
	[Export] public FloorMapOverlay TouchMap { get; set; }
	[Export] public Control Vitals { get; set; }
	[Export] public Container RunReadouts { get; set; }
	[Export] public Container DesktopActions { get; set; }
	[Export] public HandActionPanel MainHand { get; set; }
	[Export] public HandActionPanel OffHand { get; set; }
	[Export] public ActionContainer[] QuickItems { get; set; } = [];

	private const float UtilitySize = 96;

	private Control _touchLayout;
	private VirtualJoystick _joystick;
	private HBoxContainer _touchReadouts;
	private VBoxContainer _quickItems;
	private Control _interactButton;
	private Control _badgeMenuCue;
	private TouchScreenButton _badgeTouch;
	private Player _touchPlayer;
	private bool _touchFocused = true;

	private void ConfigureTouchLayout()
	{
		if (!PreviewTouchLayout && !UiScale.TouchEnabled) return;
		if (DesktopActions == null || Vitals == null || RunReadouts == null || MainHand == null || OffHand == null) return;

		_touchLayout = new Control { Name = "TouchLayout", MouseFilter = MouseFilterEnum.Ignore };
		AddChild(_touchLayout);
		_touchLayout.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		_touchLayout.Hide();

		_touchReadouts = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.End };
		_touchLayout.AddChild(_touchReadouts);
		foreach (Control readout in RunReadouts.GetChildren().OfType<Control>().ToArray())
		{
			readout.Reparent(_touchReadouts, false);
			readout.SizeFlagsVertical = SizeFlags.ShrinkCenter;
		}

		if (TouchMap != null)
		{
			var map = AddIconPanel(_touchReadouts, "Map", "map", UtilitySize);
			AddTouchTarget(map, activated: () =>
			{
				CloseQuickItems();
				TouchMap.ToggleFromHud();
			});
		}

		_quickItems = new VBoxContainer { Name = "QuickItems", MouseFilter = MouseFilterEnum.Ignore };
		_touchLayout.AddChild(_quickItems);
		var pouch = AddIconPanel(_touchReadouts, "QuickItemPouch", "pouch", UtilitySize);
		AddTouchTarget(pouch, activated: () => _quickItems.Visible = !_quickItems.Visible);
		foreach (ActionContainer slot in QuickItems)
		{
			slot.Reparent(_quickItems, false);
			slot.CustomMinimumSize = new Vector2(UtilitySize, 84);
			slot.UseTouchPresentation();
			var target = AddTouchTarget(slot, slot.ActionBinding);
			bool choseItem = false;
			target.Pressed += () => choseItem = slot.CanChoose;
			target.Released += () =>
			{
				if (choseItem) Callable.From(CloseQuickItems).CallDeferred();
				choseItem = false;
			};
		}
		CloseQuickItems();

		MainHand.Reparent(_touchLayout, false);
		MainHand.ThemeTypeVariation = "RoundSlotPanel";
		MainHand.CustomMinimumSize = new Vector2(154, 154);
		OffHand.Reparent(_touchLayout, false);
		OffHand.ThemeTypeVariation = "RoundSlotPanel";
		OffHand.CustomMinimumSize = new Vector2(98, 98);

		var secondary = AddIconPanel(_touchLayout, "SecondaryAction", "secondary", 98, round: true);
		MainHand.UseTouchPresentation(secondary);
		OffHand.UseTouchPresentation();
		var dodge = AddIconPanel(_touchLayout, "Dodge", "dodge", 98, round: true);
		_interactButton = AddIconPanel(_touchLayout, "Interact", "hand", 98, round: true);
		AddTouchTarget(MainHand, "primary_action", round: true);
		AddTouchTarget(OffHand, "offhand_action", round: true);
		AddTouchTarget(secondary, "secondary_action", round: true);
		AddTouchTarget(dodge, "dodge", round: true);
		AddTouchTarget(_interactButton, "interact", round: true);
		DesktopActions.Hide();

		_joystick = new VirtualJoystick
		{
			Name = "MovementStick",
			Size = new Vector2(248, 248),
			JoystickSize = 208,
			TipSize = 74,
			DeadzoneRatio = 0.12f,
			ActionLeft = "touch_move_left",
			ActionRight = "touch_move_right",
			ActionUp = "touch_move_up",
			ActionDown = "touch_move_down",
			FocusMode = FocusModeEnum.None,
		};
		_touchLayout.AddChild(_joystick);

		if (TouchRunMenu != null && LevelLabel.GetParent() is Control badge)
		{
			badge.CustomMinimumSize = new Vector2(UtilitySize, UtilitySize);
			var menuCue = new TextureRect
			{
				Texture = LoadTouchIcon("menu"), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
				StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore,
				CustomMinimumSize = new Vector2(18, 16),
				SizeFlagsVertical = SizeFlags.ShrinkEnd, SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
			};
			badge.AddChild(menuCue);
			_badgeMenuCue = menuCue;
			_badgeTouch = AddTouchTarget(badge, activated: () => TouchRunMenu.OpenFromHud(_touchPlayer));
		}

		Resized += LayoutTouchControls;
		_touchReadouts.Resized += LayoutTouchControls;
		Callable.From(LayoutTouchControls).CallDeferred();

		void LayoutTouchControls()
		{
			if (!IsInsideTree()) return;
			Rect2 safe = new(Vector2.Zero, Size);
			if (OS.HasFeature("mobile"))
			{
				Rect2 area = GetScreenTransform().AffineInverse() * (Rect2)DisplayServer.GetDisplaySafeArea();
				if (area.HasArea() && area.Intersects(safe)) safe = safe.Intersection(area);
			}

			Vector2 upperRight = new(safe.End.X - 32, safe.Position.Y + 16);
			Vitals.Position = safe.Position + new Vector2(32, 32);
			_touchReadouts.Position = upperRight - new Vector2(_touchReadouts.Size.X, 0);
			_quickItems.Position = upperRight + new Vector2(-UtilitySize, UtilitySize + 8);

			// Leave the pouch column clear even with a short safe area.
			Vector2 corner = safe.End - new Vector2(48, 32);
			float columnBottom = _quickItems.Position.Y + _quickItems.GetCombinedMinimumSize().Y;
			if (columnBottom + 8 > corner.Y - 258) corner.X -= UtilitySize;
			MainHand.Position = corner - new Vector2(190, 154);
			OffHand.Position = corner - new Vector2(288, 252);
			secondary.Position = corner - new Vector2(300, 120);
			dodge.Position = corner - new Vector2(108, 258);
			_interactButton.Position = corner - new Vector2(202, 360);
			_joystick.Position = new Vector2(safe.Position.X + 40, corner.Y - _joystick.Size.Y);
		}
	}

	/// <summary>Refreshes touch eligibility across loading, focus changes and player lifecycle transitions.</summary>
	public override void _Process(double delta)
	{
		if (_touchLayout == null) return;
		bool active = _touchFocused && !_isPaused && !GetTree().Paused && IsVisibleInTree()
			&& IsInstanceValid(_touchPlayer) && !_touchPlayer.IsDead && LoadingScreen.Instance?.IsCovering != true;
		if (!active)
		{
			SuspendTouchInput();
			return;
		}
		_touchLayout.Show();
		if (_badgeMenuCue != null) _badgeMenuCue.Show();
		_badgeTouch?.Show();
		_interactButton.Visible = _touchPlayer.InteractionController?.HasActionableOffer == true
			|| (IsInstanceValid(_interaction) && _interaction.IsActive);
	}

	public override void _Notification(int what)
	{
		switch ((long)what)
		{
			case NotificationApplicationPaused:
			case NotificationWMWindowFocusOut:
				_touchFocused = false;
				SuspendTouchInput();
				break;
			case NotificationApplicationResumed:
			case NotificationWMWindowFocusIn:
				_touchFocused = true;
				break;
			case NotificationPaused:
			case NotificationExitTree:
				SuspendTouchInput();
				break;
		}
	}

	private void SuspendTouchInput()
	{
		if (!IsInstanceValid(_touchLayout) || !_touchLayout.Visible) return;
		CloseQuickItems();
		_badgeMenuCue?.Hide();
		_badgeTouch?.Hide();
		_touchLayout.Hide();
		// The native stick resets its finger and action strengths on resize.
		Vector2 size = _joystick.Size;
		_joystick.Size = size + Vector2.One;
		_joystick.Size = size;
	}

	private void CloseQuickItems() => _quickItems?.Hide();

	private static Texture2D LoadTouchIcon(string icon) => GD.Load<Texture2D>($"res://assets/ui-kit/icon_{icon}.png");

	private static PanelContainer AddIconPanel(Control parent, string name, string icon, float size, bool round = false)
	{
		var panel = new PanelContainer
		{
			Name = name, CustomMinimumSize = new Vector2(size, size), MouseFilter = MouseFilterEnum.Ignore,
			ThemeTypeVariation = round ? "RoundSlotPanel" : "SlotPanel",
		};
		parent.AddChild(panel);
		panel.AddChild(new TextureRect
		{
			Texture = LoadTouchIcon(icon), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
			StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore,
		});
		return panel;
	}

	private static TouchScreenButton AddTouchTarget(Control owner, string action = "", bool round = false, System.Action activated = null)
	{
		Shape2D shape = round ? new CircleShape2D() : new RectangleShape2D();
		var target = new TouchScreenButton { Action = action, Shape = shape, ShapeVisible = false, ShapeCentered = true };
		owner.AddChild(target);
		// TouchScreenButton emits its action but leaves the original press available to
		// unhandled input. Keep that finger out of the camera gesture.
		target.Pressed += () => target.GetViewport().SetInputAsHandled();
		owner.Resized += ResizeShape;
		ResizeShape();
		if (activated != null)
			target.Pressed += () => Callable.From(() =>
			{
				if (IsInstanceValid(target) && target.IsVisibleInTree() && target.CanProcess()) activated();
			}).CallDeferred();
		return target;

		void ResizeShape()
		{
			target.Position = owner.Size * 0.5f;
			if (shape is CircleShape2D circle) circle.Radius = Mathf.Min(owner.Size.X, owner.Size.Y) * 0.5f;
			if (shape is RectangleShape2D rectangle) rectangle.Size = owner.Size;
		}
	}
}