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
	[Export] public HandActionPanel ClassMove { get; set; }
	[Export] public ActionContainer[] QuickItems { get; set; } = [];
	/// <summary>The interact button's glyph for each offer, so the button shows what it will do.</summary>
	[Export] public InteractionGlyphProfile InteractionGlyphs { get; set; }

	private const float UtilitySize = 96, QuickSize = 84;
	/// <summary>
	/// The action buttons' sizes, the distance from the attack's centre to the buttons around it, and how far each touch
	/// target reaches past its rim. The ring leaves more than two reaches between neighbours, so a thumb that misses a
	/// button by a little still presses it and never its neighbour.
	/// </summary>
	private const float AttackSize = 154, ActionSize = 98, ActionRing = 170, TouchReach = 12;

	private Control _touchLayout;
	private VirtualJoystick _joystick;
	private RoundSlot _dodgeButton;
	private Control _interactButton;
	private TextureRect _interactGlyph;
	private string _interactOperation;
	/// <summary>A display preference shared across floor reloads, independent of the run save.</summary>
	private static bool _quickItemsExpanded;
	private TouchScreenButton _badgeTouch;
	private bool _touchFocused = true;

	private void ConfigureTouchLayout()
	{
		if (!PreviewTouchLayout && !UiScale.TouchEnabled) return;
		if (DesktopActions == null || Vitals == null || RunReadouts == null || MainHand == null || ClassMove == null) return;

		_touchLayout = new Control { Name = "TouchLayout", MouseFilter = MouseFilterEnum.Ignore };
		AddChild(_touchLayout);
		_touchLayout.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		_touchLayout.Hide();

		var touchReadouts = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.End };
		_touchLayout.AddChild(touchReadouts);
		foreach (Control readout in RunReadouts.GetChildren().OfType<Control>().ToArray())
		{
			readout.Reparent(touchReadouts, false);
			readout.SizeFlagsVertical = SizeFlags.ShrinkCenter;
		}

		if (TouchMap != null)
		{
			var (map, _) = AddIconPanel(touchReadouts, "Map", "map", UtilitySize);
			AddTouchTarget(map, activated: TouchMap.ToggleFromHud);
		}

		var quickItems = new VBoxContainer { Name = "QuickItems", MouseFilter = MouseFilterEnum.Ignore };
		_touchLayout.AddChild(quickItems);
		var (pouch, _) = AddIconPanel(touchReadouts, "QuickItemPouch", "pouch", UtilitySize);
		AddTouchTarget(pouch, activated: () => SetExpanded(!_quickItemsExpanded));
		foreach (ActionContainer slot in QuickItems)
		{
			slot.Reparent(quickItems, false);
			slot.CustomMinimumSize = Vector2.One * QuickSize;
			slot.UseTouchPresentation();
			AddTouchTarget(slot, slot.ActionBinding);
		}
		SetExpanded(_quickItemsExpanded);

		void SetExpanded(bool expanded)
		{
			_quickItemsExpanded = quickItems.Visible = expanded;
			pouch.ThemeTypeVariation = expanded ? "FilledSlotPanel" : "SlotPanel";
			pouch.SelfModulate = expanded ? GamePalette.UiGold : Colors.White;
		}

		MainHand.Reparent(_touchLayout, false);
		MainHand.CustomMinimumSize = Vector2.One * AttackSize;
		ClassMove.Reparent(_touchLayout, false);
		ClassMove.CustomMinimumSize = Vector2.One * ActionSize;

		// The technique button shows the main hand's technique glyph, which the hand's panel keeps current.
		var (secondary, techniqueGlyph) = AddIconPanel(_touchLayout, "SecondaryAction", "technique", ActionSize, round: true);
		MainHand.UseTouchPresentation((RoundSlot)secondary, techniqueGlyph);
		ClassMove.UseTouchPresentation();
		var (dodge, _) = AddIconPanel(_touchLayout, "Dodge", "dodge", ActionSize, round: true);
		_dodgeButton = (RoundSlot)dodge;
		(_interactButton, _interactGlyph) = AddIconPanel(_touchLayout, "Interact", "door", ActionSize, round: true);
		AddTouchTarget(MainHand, MainHand.FirstActionKey.ActionBinding, reach: TouchReach);
		AddTouchTarget(ClassMove, ClassMove.FirstActionKey.ActionBinding, reach: TouchReach);
		AddTouchTarget(secondary, MainHand.SecondActionKey.ActionBinding, reach: TouchReach);
		AddTouchTarget(dodge, "dodge", reach: TouchReach);
		AddTouchTarget(_interactButton, "interact", reach: TouchReach);
		DesktopActions.Hide();

		_joystick = new VirtualJoystick
		{
			Name = "MovementStick",
			Size = new Vector2(248, 248),
			JoystickSize = 208,
			TipSize = 74,
			DeadzoneRatio = 0.12f,
			ActionLeft = InputComponent.TouchMoveLeft,
			ActionRight = InputComponent.TouchMoveRight,
			ActionUp = InputComponent.TouchMoveUp,
			ActionDown = InputComponent.TouchMoveDown,
			FocusMode = FocusModeEnum.None,
		};
		_touchLayout.AddChild(_joystick);

		PanelContainer pause = null;
		if (TouchRunMenu != null)
		{
			LevelBadge.CustomMinimumSize = new Vector2(96, 100);
			_badgeTouch = AddTouchTarget(LevelBadge, activated: () => TouchRunMenu.OpenFromHud(_player));
			pause = new RoundSlot
			{
				Name = "Pause", ThemeTypeVariation = "RoundSlotPanel",
				CustomMinimumSize = new Vector2(72, 72), MouseFilter = MouseFilterEnum.Ignore,
			};
			_touchLayout.AddChild(pause);
			pause.Draw += () =>
			{
				Vector2 center = pause.Size * 0.5f;
				for (int side = -1; side <= 1; side += 2)
					pause.DrawRect(new Rect2(center + new Vector2(side * 8 - 4, -14), new Vector2(8, 28)), GamePalette.UiGold);
			};
			AddTouchTarget(pause, activated: () => TouchRunMenu.OpenFromHud(_player, RunMenuPage.System));
		}

		Resized += LayoutTouchControls;
		touchReadouts.Resized += LayoutTouchControls;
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
			if (pause != null) pause.Position = Vitals.Position + new Vector2((LevelBadge.Size.X - pause.Size.X) / 2, LevelBadge.Size.Y + 28);
			touchReadouts.Position = upperRight - new Vector2(touchReadouts.Size.X, 0);
			quickItems.Position = upperRight + new Vector2(-(UtilitySize + QuickSize) / 2, UtilitySize + 8);

			// The attack sits in the corner. Its technique, the off hand and dodge ring it a quarter circle from its left
			// to straight above it, an eighth of a turn apart; interact waits further out between the last two. The cluster
			// steps left to leave the pouch column clear with a short safe area.
			Vector2 corner = safe.End - new Vector2(48, 32);
			Vector2 attack = corner - new Vector2(113, AttackSize / 2);
			float columnBottom = quickItems.Position.Y + quickItems.GetCombinedMinimumSize().Y;
			if (columnBottom + 8 > attack.Y - ActionRing - ActionSize / 2) attack.X -= UtilitySize;
			MainHand.Position = attack - Vector2.One * AttackSize / 2;
			Around(secondary, 180, ActionRing);
			Around(ClassMove, 225, ActionRing);
			Around(dodge, 270, ActionRing);
			Around(_interactButton, 247.5f, ActionRing + ActionSize + 2 * TouchReach);
			_joystick.Position = new Vector2(safe.Position.X + 40, corner.Y - _joystick.Size.Y);

			// Centres a button at `degrees` (clockwise from the attack's right, as the screen's y points down) and `distance`.
			void Around(Control button, float degrees, float distance) =>
				button.Position = attack + Vector2.Right.Rotated(Mathf.DegToRad(degrees)) * distance - Vector2.One * ActionSize / 2;
		}
	}

	/// <summary>Refreshes touch eligibility across loading, focus changes and player lifecycle transitions.</summary>
	public override void _Process(double delta)
	{
		bool active = _touchFocused && !_isPaused && !GetTree().Paused && IsVisibleInTree()
			&& IsInstanceValid(_player) && !_player.IsDead && LoadingScreen.Instance?.IsCovering != true;
		if (!active)
		{
			SuspendTouchInput();
			return;
		}
		if (!_touchLayout.Visible)
		{
			_touchLayout.Show();
			_badgeTouch?.Show();
		}
		_dodgeButton.Dimmed = _player.DodgeComponent?.IsPrevented == true;
		var interactions = _player.InteractionController;
		// A running interaction keeps the glyph it started with; the glyph changes only with the operation.
		if (interactions?.HasActionableOffer == true && interactions.FocusedOffer.OperationId != _interactOperation)
		{
			_interactOperation = interactions.FocusedOffer.OperationId;
			_interactGlyph.Texture = InteractionGlyphs?.For(interactions.FocusedOffer);
		}
		_interactButton.Visible = interactions?.HasActionableOffer == true || (IsInstanceValid(_interaction) && _interaction.IsActive);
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
		_badgeTouch?.Hide();
		_touchLayout.Hide();
		// The native stick resets its finger and action strengths on resize.
		Vector2 size = _joystick.Size;
		_joystick.Size = size + Vector2.One;
		_joystick.Size = size;
	}


	private static Texture2D LoadTouchIcon(string icon) => GD.Load<Texture2D>($"res://assets/ui-kit/icon_{icon}.png");

	private static (PanelContainer Panel, TextureRect Glyph) AddIconPanel(Control parent, string name, string icon, float size, bool round = false)
	{
		PanelContainer panel = round ? new RoundSlot() : new PanelContainer();
		panel.Name = name;
		panel.CustomMinimumSize = new Vector2(size, size);
		panel.MouseFilter = MouseFilterEnum.Ignore;
		panel.ThemeTypeVariation = round ? "RoundSlotPanel" : "SlotPanel";
		parent.AddChild(panel);
		var glyph = new TextureRect
		{
			Texture = LoadTouchIcon(icon), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
			StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore,
		};
		if (icon is "dodge" or "technique")
		{
			// Center the artwork within the rim, keeping the full panel for cooldown and input.
			var inset = new Control { MouseFilter = MouseFilterEnum.Ignore };
			panel.AddChild(inset);
			inset.AddChild(glyph);
			Vector2 center = icon == "dodge" ? new(.52f, .5f) : new(.48f, .475f);
			glyph.AnchorLeft = center.X - .4f;
			glyph.AnchorRight = center.X + .4f;
			glyph.AnchorTop = center.Y - .4f;
			glyph.AnchorBottom = center.Y + .4f;
		}
		else panel.AddChild(glyph);
		return (panel, glyph);
	}

	/// <summary>
	/// Makes <paramref name="owner"/> a touch target for <paramref name="action"/> or <paramref name="activated"/>. A round
	/// one reaches <paramref name="reach"/> past its rim, so a press just beside the button still counts.
	/// </summary>
	private static TouchScreenButton AddTouchTarget(Control owner, string action = "", System.Action activated = null, float reach = 0)
	{
		Shape2D shape = owner is RoundSlot ? new CircleShape2D() : new RectangleShape2D();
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
			Vector2 size = owner is LevelShield shield ? shield.HitSize : owner.Size;
			target.Position = size * 0.5f;
			if (shape is CircleShape2D circle) circle.Radius = Mathf.Min(size.X, size.Y) * 0.5f + reach;
			if (shape is RectangleShape2D rectangle) rectangle.Size = size;
		}
	}
}