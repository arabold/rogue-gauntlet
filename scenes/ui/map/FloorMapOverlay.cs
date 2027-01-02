using Godot;

/// <summary>Shows the floor map during live gameplay, held by desktop input or toggled by touch.</summary>
public partial class FloorMapOverlay : Control
{
	[Export] public Level Level { get; set; }
	[Export] public FloorMap Map { get; set; }
	/// <summary>Stands in the map's place while the hero is forgetful (<see cref="FloorDiscovery.HeroIsForgetful"/>).</summary>
	[Export] public Control Forgotten { get; set; }

	private static readonly StringName MapAction = "map_overlay";
	private static readonly StringName PlayerGroup = "player";
	private Player _player;
	private bool _touchOpened;

	public override void _Ready()
	{
		HideOverlay();
		if (Level != null && Map != null && Forgotten != null) return;
		GD.PushError($"{Name}: assign Level, Map and Forgotten.");
		SetProcessInput(false);
	}

	public override void _Input(InputEvent input)
	{
		if (Visible)
		{
			if (!input.IsAction(MapAction)) return;
			if (!_touchOpened && input.IsActionReleased(MapAction)) HideOverlay();
			GetViewport().SetInputAsHandled();
			return;
		}

		// Not an exact match: the map must open while a modifier such as walk's Shift is held.
		if (input.IsActionPressed(MapAction) && TryShowOverlay(touch: false))
			GetViewport().SetInputAsHandled();
	}

	/// <summary>Toggles the same live floor map used by the desktop binding.</summary>
	public void ToggleFromHud()
	{
		if (Visible) HideOverlay();
		else TryShowOverlay(touch: true);
	}

	private bool TryShowOverlay(bool touch)
	{
		if (Map == null || Forgotten == null || GetTree().GetFirstNodeInGroup(PlayerGroup) is not Player player || !CanShowFor(player))
			return false;
		_touchOpened = touch;
		_player = player;
		PresentMap(0, refreshMarkers: true);
		Show();
		SetProcess(true);
		return true;
	}

	public override void _Process(double delta)
	{
		if (CanShowFor(_player)) PresentMap(delta);
		else HideOverlay();
	}

	/// <summary>Projects the map's world X and Z axes onto the active camera's screen axes.</summary>
	private void PresentMap(double delta, bool refreshMarkers = false)
	{
		bool forgotten = Level.Discovery.HeroIsForgetful;
		refreshMarkers |= Forgotten.Visible;
		Forgotten.Visible = forgotten;
		Map.Visible = !forgotten;
		if (forgotten) return;
		Transform2D view = Transform2D.Identity;
		if (GetViewport().GetCamera3D() is { } camera)
		{
			Basis basis = camera.GetCameraTransform().Basis;
			view = new Transform2D(new Vector2(basis.X.X, -basis.Y.X), new Vector2(basis.X.Z, -basis.Y.Z), Vector2.Zero);
		}
		Map.Present(Level, _player.GlobalPosition, view, delta, refreshMarkers);
	}

	public override void _Notification(int what)
	{
		if (what == NotificationPaused || what == NotificationWMWindowFocusOut || what == NotificationApplicationPaused) HideOverlay();
	}

	private bool CanShowFor(Player player) =>
		!GetTree().Paused && LoadingScreen.Instance?.IsCovering != true
		&& IsInstanceValid(Level) && Level.Floor != null && Level.Discovery?.RevealedTiles != null
		&& IsInstanceValid(player) && Level.IsAncestorOf(player) && !player.IsDead;

	private void HideOverlay()
	{
		Hide();
		SetProcess(false);
		_player = null;
	}
}