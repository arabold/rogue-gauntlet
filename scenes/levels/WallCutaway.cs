using Godot;
using System;
using System.Linq;

/// <summary>
/// Cuts down the walls that hide the hero. For every half-metre sample of wall or void near the hero it works out which
/// ground that sample hides from the camera, and cuts it when the hero is close to that ground and can see it: so a wall
/// comes down as the hero steps behind it, and the wall at their back, the next room's and everything in front of them
/// stay whole. The result eases in and out and reaches the surface shaders as the <c>wall_cutaway</c> window texture
/// around the hero (<c>wall_cutaway.gdshaderinc</c>). Nothing but the picture changes: collision, sight, light and
/// shadows keep the whole wall.
/// </summary>
[Tool, GlobalClass]
public partial class WallCutaway : Node
{
	/// <summary>Hidden ground this near the hero, in metres, is uncovered fully.</summary>
	[Export(PropertyHint.Range, "0,8,0.1")] public float InnerRadius { get; set; } = 2f;
	/// <summary>Hidden ground farther from the hero than this stays covered.</summary>
	[Export(PropertyHint.Range, "0,8,0.1")] public float OuterRadius { get; set; } = 4.5f;
	/// <summary>Seconds a wall takes to sink or rise.</summary>
	[Export(PropertyHint.Range, "0.05,2,0.05")] public float FadeSeconds { get; set; } = 0.35f;

	/// <summary>Samples along one side of the window texture: 10 m around the hero, which covers everything a cut can
	/// reach (<see cref="OuterRadius"/> and the ground a wall hides) and walls still rising behind them.</summary>
	private const int WindowSize = 40;
	private const float WallHeight = 4f;
	private const float HeroHeight = 1.6f;
	/// <summary>How many samples a cut spreads into open ground, taking a wall's torches and a door's lintel with it.</summary>
	private const int Spread = 2;
	/// <summary>Fixtures above this height hang on a wall.</summary>
	private const float MountHeight = 1f;
	private static readonly StringName TextureGlobal = "wall_cutaway", WindowGlobal = "wall_cutaway_window";

	private WallMask _walls;
	private PlayerLookup _hero;
	/// <summary>Samples of the void between rooms, whose black roof hides as much as a wall does.</summary>
	private bool[] _void;
	private float[] _target, _amount;
	private readonly byte[] _pixels = new byte[2 * WindowSize * WindowSize];
	private Image _image;
	private ImageTexture _texture;
	private Vector2I _window;
	/// <summary>The window the shaders draw with, or null while they draw every wall whole.</summary>
	private Vector2I? _published;
	/// <summary>The part of the window that lies on the floor's sample grid.</summary>
	private Rect2I _view;
	private Vector2 _lastHero, _lastAway;
	private bool _dirty, _easing;
	/// <summary>Fixtures on walls and the sample each hangs at; their flames go out of view with the wall.</summary>
	private (LightFixture Fixture, int Index)[] _fixtures = [];
	private Func<Vector2I, Vector2I, bool> _canCross;

	public override void _Ready() => SetProcess(!Engine.IsEditorHint() && _walls != null);

	public void Initialize(GeneratedFloor floor, WallMask walls)
	{
		if (Engine.IsEditorHint()) return;
		_walls = walls;
		_target = new float[walls.Data.Length];
		_amount = new float[walls.Data.Length];
		_void = new bool[walls.Data.Length];
		_view = default;
		for (int i = 0; i < _void.Length; i++)
			_void[i] = !floor.Map.IsExplorable(i % walls.Width / DungeonDiscovery.SamplesPerTile, i / walls.Width / DungeonDiscovery.SamplesPerTile);
		_fixtures = [.. floor.LightFixtures.Where(fixture => fixture.GlobalPosition.Y > MountHeight)
			.Select(fixture => (fixture, walls.TryIndex(walls.SampleAt(fixture.GlobalPosition.Xz()), out int index) ? index : -1))
			.Where(mounted => mounted.Item2 >= 0)];
		_canCross = (_, to) => !walls.IsWall(to);
		_image = Image.CreateFromData(WindowSize, WindowSize, false, Image.Format.Rg8, _pixels);
		_texture = ImageTexture.CreateFromImage(_image);
		RenderingServer.GlobalShaderParameterSet(TextureGlobal, _texture);
		_dirty = true;
		SetProcess(true);
	}

	public void Clear()
	{
		Withdraw();
		_walls = null;
		_hero = default;
		_fixtures = [];
		SetProcess(false);
	}

	/// <summary>Works the cut out again after a door opened or closed.</summary>
	public void Refresh() => _dirty = true;

	public override void _ExitTree() => Withdraw();

	/// <summary>Stands every wall up again at once, until the next step publishes a cut.</summary>
	private void Withdraw()
	{
		if (_published == null) return;
		_published = null;
		RenderingServer.GlobalShaderParameterSet(WindowGlobal, Vector4.Zero);
		Array.Clear(_amount);
		ShowFlames();
		_dirty = true;
	}

	public override void _Process(double delta)
	{
		if (!GameDebug.WallCutawayEnabled)
		{
			Withdraw();
			return;
		}
		if (_hero.Find(this, delta) is not { } player || GetViewport().GetCamera3D() is not { } camera) return;

		Vector3 toCamera = camera.GlobalBasis.Z;
		// Metres of ground hidden per metre of wall height, straight away from the camera.
		Vector2 away = -toCamera.Xz() / Mathf.Max(toCamera.Y, 0.2f);
		Vector2 hero = player.GetGlobalTransformInterpolated().Origin.Xz();
		// Half a sample of movement is the least that shows; the easing hides the steps.
		if (_dirty || hero.DistanceSquaredTo(_lastHero) > WallMask.SampleSize * WallMask.SampleSize / 4f
			|| away.DistanceSquaredTo(_lastAway) > 0.0001f)
		{
			_dirty = false;
			_lastHero = hero;
			_lastAway = away;
			MoveWindow(_walls.SampleAt(hero) - Vector2I.One * (WindowSize / 2));
			Aim(hero, away);
			_easing = true;
		}
		if (_easing) Ease((float)delta / FadeSeconds);
	}

	private void MoveWindow(Vector2I window)
	{
		Rect2I left = _view;
		_window = window;
		_view = new Rect2I(window, Vector2I.One * WindowSize).Intersection(new Rect2I(0, 0, _walls.Width, _walls.Height));
		// A wall outside the window is drawn whole, so it stands again at once.
		for (int y = left.Position.Y; y < left.End.Y; y++)
		for (int x = left.Position.X; x < left.End.X; x++)
			if (!_view.HasPoint(new Vector2I(x, y))) _amount[y * _walls.Width + x] = 0f;
	}

	/// <summary>Sets how far every sample of the window should be cut.</summary>
	private void Aim(Vector2 hero, Vector2 away)
	{
		float hidden = away.Length() * WallHeight;
		Vector2 direction = away.Normalized();
		Vector2 head = hero + away * HeroHeight;
		for (int y = _view.Position.Y; y < _view.End.Y; y++)
		for (int x = _view.Position.X; x < _view.End.X; x++)
		{
			int index = y * _walls.Width + x;
			_target[index] = IsSolid(index) ? CutAt(_walls.CenterOf(x, y), hero, head, direction, hidden) : 0f;
		}
		// Open ground beside a cut wall follows it, so what hangs on the wall and spans a doorway goes with it.
		for (int y = _view.Position.Y; y < _view.End.Y; y++)
		for (int x = _view.Position.X; x < _view.End.X; x++)
		{
			int index = y * _walls.Width + x;
			float cut = _target[index];
			if (cut == 0f || !IsSolid(index)) continue;
			for (int ny = Math.Max(y - Spread, _view.Position.Y); ny <= Math.Min(y + Spread, _view.End.Y - 1); ny++)
			for (int nx = Math.Max(x - Spread, _view.Position.X); nx <= Math.Min(x + Spread, _view.End.X - 1); nx++)
			{
				int near = ny * _walls.Width + nx;
				if (!IsSolid(near)) _target[near] = Math.Max(_target[near], cut);
			}
		}
	}

	/// <summary>How far to cut the sample at <paramref name="at"/>, which hides the ground from there to
	/// <paramref name="hidden"/> metres along <paramref name="direction"/>.</summary>
	private float CutAt(Vector2 at, Vector2 hero, Vector2 head, Vector2 direction, float hidden)
	{
		if (NearestSquared(0f) >= OuterRadius * OuterRadius) return 0f;
		float step = WallMask.SampleSize / 2f, distance = step;
		while (distance < hidden && IsSolid(at + direction * distance)) distance += step;
		if (distance >= hidden) return 0f;
		distance += 0.1f;
		float near = NearestSquared(distance);
		if (near >= OuterRadius * OuterRadius || !CanSee(hero, at + direction * distance)) return 0f;
		return Mathf.SmoothStep(OuterRadius, InnerRadius, MathF.Sqrt(near));

		// Squared distance from the hidden ground, starting `from` metres behind the sample, to the hero's feet or head.
		float NearestSquared(float from) => Math.Min(DistanceSquared(hero - at, from), DistanceSquared(head - at, from));
		float DistanceSquared(Vector2 point, float from) =>
			point.DistanceSquaredTo(direction * Math.Clamp(point.Dot(direction), from, Math.Max(from, hidden)));
	}

	private bool CanSee(Vector2 hero, Vector2 point) => DungeonDiscovery.HasSight(
		(hero - _walls.Origin) / WallMask.SampleSize, (point - _walls.Origin) / WallMask.SampleSize, _canCross);

	/// <summary>Moves every sample toward its target and uploads the window if that changed it; stops once all have
	/// arrived.</summary>
	private void Ease(float step)
	{
		bool moving = false, changed = _published != _window;
		Array.Clear(_pixels);
		for (int y = _view.Position.Y; y < _view.End.Y; y++)
		for (int x = _view.Position.X; x < _view.End.X; x++)
		{
			int index = y * _walls.Width + x;
			float before = _amount[index], amount = _amount[index] = Mathf.MoveToward(before, _target[index], step);
			changed |= amount != before;
			moving |= amount != _target[index];
			int pixel = 2 * ((y - _window.Y) * WindowSize + x - _window.X);
			_pixels[pixel] = (byte)(amount * 255f + 0.5f);
			_pixels[pixel + 1] = _walls.IsWallSample(x, y) ? (byte)255 : (byte)0;
		}
		_easing = moving;
		if (!changed) return;
		ShowFlames();
		_image.SetData(WindowSize, WindowSize, false, Image.Format.Rg8, _pixels);
		_texture.Update(_image);
		if (_published == _window) return;
		_published = _window;
		Vector2 corner = _walls.Origin + (Vector2)_window * WallMask.SampleSize;
		float size = 1f / (WindowSize * WallMask.SampleSize);
		RenderingServer.GlobalShaderParameterSet(WindowGlobal, new Vector4(corner.X, corner.Y, size, size));
	}

	/// <summary>Hides the flames on cut walls and shows the others.</summary>
	private void ShowFlames()
	{
		foreach (var (fixture, index) in _fixtures)
			if (IsInstanceValid(fixture)) fixture.FlameHidden = _amount[index] > 0.3f;
	}

	/// <summary>Wall, closed door or void: what hides the ground behind it.</summary>
	private bool IsSolid(int index) => _void[index] || _walls.Data[index] != 0;

	private bool IsSolid(Vector2 at) => !_walls.TryIndex(_walls.SampleAt(at), out int index) || IsSolid(index);
}
