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

	/// <summary>Samples along one side of the window texture; at half a metre each it reaches 16 m around the hero.</summary>
	private const int WindowSize = 64;
	private const float WallHeight = 4f;
	private const float HeroHeight = 1.6f;
	/// <summary>How many samples a cut spreads into open ground, taking a wall's torches and a door's lintel with it.</summary>
	private const int Spread = 2;
	private static readonly float SampleSize = (float)Room.TileSize / DungeonDiscovery.SamplesPerTile;
	private static readonly StringName TextureGlobal = "wall_cutaway", WindowGlobal = "wall_cutaway_window";
	private static readonly StringName PlayerGroup = "player";

	private MapData _map;
	private WallMask _walls;
	private Node3D _hero;
	private Vector2 _origin;
	private float[] _target, _amount;
	private bool[] _solid;
	private readonly byte[] _pixels = new byte[2 * WindowSize * WindowSize];
	private Image _image;
	private ImageTexture _texture;
	private Vector2I _window;
	/// <summary>The part of the window that lies on the floor's sample grid.</summary>
	private Rect2I _view;
	private Vector2 _lastHero = Vector2.Inf, _lastAway;
	private bool _dirty, _solidDirty, _easing;
	/// <summary>Flames on walls, which go out of view with the torch that carries them. Their light stays.</summary>
	private LightFixture[] _wallFixtures;

	public override void _Ready() => SetProcess(!Engine.IsEditorHint() && _walls != null);

	public void Initialize(MapData map, WallMask walls)
	{
		_map = map;
		_walls = walls;
		_origin = map.WorldBounds.Position;
		_target = new float[walls.Width * walls.Height];
		_amount = new float[walls.Width * walls.Height];
		_solid = new bool[walls.Width * walls.Height];
		_solidDirty = true;
		_image = Image.CreateFromData(WindowSize, WindowSize, false, Image.Format.Rg8, _pixels);
		_texture = ImageTexture.CreateFromImage(_image);
		RenderingServer.GlobalShaderParameterSet(TextureGlobal, _texture);
		_dirty = true;
		SetProcess(true);
	}

	public void Clear()
	{
		_walls = null;
		_hero = null;
		_wallFixtures = null;
		_lastHero = Vector2.Inf;
		RenderingServer.GlobalShaderParameterSet(WindowGlobal, Vector4.Zero);
		SetProcess(false);
	}

	/// <summary>Works the cut out again after a door opened or closed.</summary>
	public void Refresh() => _dirty = _solidDirty = true;

	public override void _ExitTree()
	{
		if (!Engine.IsEditorHint()) RenderingServer.GlobalShaderParameterSet(WindowGlobal, Vector4.Zero);
	}

	public override void _Process(double delta)
	{
		if (!GameDebug.WallCutawayEnabled) return;
		if (!IsInstanceValid(_hero)) _hero = GetTree().GetFirstNodeInGroup(PlayerGroup) as Node3D;
		if (_hero == null || !_hero.IsInsideTree() || GetViewport().GetCamera3D() is not { } camera) return;

		Vector3 toCamera = camera.GlobalBasis.Z;
		Vector2 away = -toCamera.Xz();
		// Metres of ground hidden per metre of wall height, straight away from the camera.
		away /= Mathf.Max(toCamera.Y, 0.2f);
		Vector2 hero = _hero.GetGlobalTransformInterpolated().Origin.Xz();
		if (_dirty || hero.DistanceSquaredTo(_lastHero) > 0.01f || away.DistanceSquaredTo(_lastAway) > 0.0001f)
		{
			if (_solidDirty) ReadSolids();
			_dirty = _solidDirty = false;
			_lastHero = hero;
			_lastAway = away;
			_window = (Vector2I)((hero - _origin) / SampleSize).Floor() - Vector2I.One * (WindowSize / 2);
			_view = new Rect2I(_window, Vector2I.One * WindowSize).Intersection(new Rect2I(0, 0, _walls.Width, _walls.Height));
			Aim(hero, away);
			_easing = true;
		}
		if (_easing) Ease((float)delta / FadeSeconds);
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
			_target[index] = _solid[index] ? CutAt(Center(x, y), hero, head, direction, hidden) : 0f;
		}
		// Open ground beside a cut wall follows it, so what hangs on the wall and spans a doorway goes with it.
		for (int y = _view.Position.Y; y < _view.End.Y; y++)
		for (int x = _view.Position.X; x < _view.End.X; x++)
		{
			float cut = _target[y * _walls.Width + x];
			if (cut == 0f || !_solid[y * _walls.Width + x]) continue;
			for (int ny = Math.Max(y - Spread, _view.Position.Y); ny <= Math.Min(y + Spread, _view.End.Y - 1); ny++)
			for (int nx = Math.Max(x - Spread, _view.Position.X); nx <= Math.Min(x + Spread, _view.End.X - 1); nx++)
			{
				int near = ny * _walls.Width + nx;
				if (!_solid[near]) _target[near] = Math.Max(_target[near], cut);
			}
		}
	}

	private float CutAt(Vector2 at, Vector2 hero, Vector2 head, Vector2 direction, float hidden)
	{
		Vector2 to = at + direction * hidden;
		if (Math.Min(DistanceToSegment(hero, at, to), DistanceToSegment(head, at, to)) >= OuterRadius) return 0f;
		float step = SampleSize / 2f, distance = step;
		while (distance < hidden && IsSolid(at + direction * distance)) distance += step;
		if (distance >= hidden) return 0f;
		Vector2 from = at + direction * (distance + 0.1f);
		float near = Math.Min(DistanceToSegment(hero, from, to), DistanceToSegment(head, from, to));
		if (near >= OuterRadius || !CanSee(hero, from)) return 0f;
		return Mathf.SmoothStep(OuterRadius, InnerRadius, near);
	}

	private bool CanSee(Vector2 hero, Vector2 point)
	{
		int steps = Mathf.CeilToInt(hero.DistanceTo(point) / (SampleSize / 2f));
		for (int i = 1; i < steps; i++)
			if (_walls.IsWall(hero.Lerp(point, (float)i / steps))) return false;
		return true;
	}

	/// <summary>Moves every sample toward its target and uploads the window; stops once all have arrived.</summary>
	private void Ease(float step)
	{
		bool moving = false;
		Array.Clear(_pixels);
		for (int y = _view.Position.Y; y < _view.End.Y; y++)
		for (int x = _view.Position.X; x < _view.End.X; x++)
		{
			int index = y * _walls.Width + x;
			float amount = _amount[index] = Mathf.MoveToward(_amount[index], _target[index], step);
			moving |= amount != _target[index];
			int pixel = 2 * ((y - _window.Y) * WindowSize + x - _window.X);
			_pixels[pixel] = (byte)Mathf.RoundToInt(amount * 255f);
			_pixels[pixel + 1] = _walls.IsWallSample(x, y) ? (byte)255 : (byte)0;
		}
		_easing = moving;
		_wallFixtures ??= GetParent().GetParent().FindChildren("*", "", true, false).OfType<LightFixture>()
			.Where(fixture => fixture.Flame != null && fixture.GlobalPosition.Y > 1f).ToArray();
		foreach (LightFixture fixture in _wallFixtures)
		{
			if (!IsInstanceValid(fixture)) continue;
			var at = (Vector2I)((fixture.GlobalPosition.Xz() - _origin) / SampleSize).Floor();
			if (at.X < 0 || at.Y < 0 || at.X >= _walls.Width || at.Y >= _walls.Height) continue;
// Particles in world space ignore their node's scale, and visibility belongs to the exploration gate.
			uint layers = _amount[at.Y * _walls.Width + at.X] > 0.3f ? 0u : 1u;
			foreach (var flame in fixture.Flame.FindChildren("*", "", true, false).Append(fixture.Flame).OfType<VisualInstance3D>())
				flame.Layers = layers;
		}
		_image.SetData(WindowSize, WindowSize, false, Image.Format.Rg8, _pixels);
		_texture.Update(_image);
		Vector2 corner = _origin + (Vector2)_window * SampleSize;
		float size = 1f / (WindowSize * SampleSize);
		RenderingServer.GlobalShaderParameterSet(WindowGlobal, new Vector4(corner.X, corner.Y, size, size));
	}

	private Vector2 Center(int x, int y) => _origin + new Vector2(x + 0.5f, y + 0.5f) * SampleSize;

	/// <summary>Wall, closed door or the void between rooms, whose black roof hides as much as a wall does.</summary>
	private bool IsSolid(Vector2 at)
	{
		var sample = (Vector2I)((at - _origin) / SampleSize).Floor();
		return sample.X < 0 || sample.Y < 0 || sample.X >= _walls.Width || sample.Y >= _walls.Height
			|| _solid[sample.Y * _walls.Width + sample.X];
	}

	private void ReadSolids()
	{
		for (int y = 0; y < _walls.Height; y++)
		for (int x = 0; x < _walls.Width; x++)
			_solid[y * _walls.Width + x] = _walls.Data[y * _walls.Width + x] != 0
				|| !_map.IsExplorable(x / DungeonDiscovery.SamplesPerTile, y / DungeonDiscovery.SamplesPerTile);
	}

	private static float DistanceToSegment(Vector2 point, Vector2 from, Vector2 to) =>
		point.DistanceTo(Geometry2D.GetClosestPointToSegment(point, from, to));
}
